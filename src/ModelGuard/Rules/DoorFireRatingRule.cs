using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Finds doors that require a fire rating (per the configured scope) but have none.
/// Default scope: doors hosted in a fire-rated wall. Values such as "NR" count as not rated (settings: NotRatedValues).
/// </summary>
public class DoorFireRatingRule : IValidationRule
{
    private readonly DoorFireRatingSettings _settings;

    public DoorFireRatingRule(DoorFireRatingSettings settings) => _settings = settings;

    public string Name => "Door fire rating";
    public bool IsEnabled => _settings.Enabled;

    public RuleResult Validate(Document doc, ScanScope scope)
    {
        var result = new RuleResult();
        var issues = new List<ModelIssue>();
        // FR-02 (a door rated lower than its wall): kept apart from FR-01's issues, which are folded below.
        var belowWallIssues = new List<ModelIssue>();
        int totalDoors = 0, excludedDoors = 0, belowWall = 0, notCompared = 0;

        var doors = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_Doors)
            .WhereElementIsNotElementType()
            .OfType<FamilyInstance>();

        foreach (FamilyInstance door in doors)
        {
            if (!scope.Includes(door))
                continue;
            if (_settings.IsExcludedFamily(door.Symbol.FamilyName))
            {
                excludedDoors++;
                continue;
            }
            totalDoors++;
            if (!RequiresFireRating(doc, door, out string reason, out string? wallRating))
                continue;

            result.ElementsChecked++;
            ParameterLookup lookup = ParameterReader.Find(doc, door, _settings.ParameterName);
            bool rated = !lookup.IsAmbiguous && lookup.HasValue && _settings.IsRated(lookup.DisplayValue);
            result.Checked.Add(new CheckedElement(door.Id.Value, "Doors", rated, lookup.HasValue ? lookup.DisplayValue : "", wallRating));
            if (rated)
            {
                // FR-02: the door has a rating, but it may be lower than the wall's. Only in the wall scope, and only
                // when the wall's rating is known: a door is never judged against a wall ModelGuard could not read.
                if (_settings.Scope == FireRatingScope.HostWallFireRated && !string.IsNullOrEmpty(wallRating))
                {
                    DoorVersusWall comparison = FireRatingComparison.Compare(lookup.DisplayValue, wallRating);
                    if (comparison == DoorVersusWall.DoorBelowWall)
                    {
                        // Both values were read, or the comparison would not have said "below the wall".
                        FireClass doorClass = FireClass.Parse(lookup.DisplayValue)!;
                        FireClass wallClass = FireClass.Parse(wallRating)!;
                        belowWall++;
                        belowWallIssues.Add(new ModelIssue
                        {
                            RuleName = Name,
                            CheckId = CheckIds.DoorBelowWall,
                            Category = "Doors",
                            ElementId = door.Id.Value,
                            ElementUniqueId = door.UniqueId,
                            ElementName = $"{door.Symbol.FamilyName}: {door.Name}",
                            ParameterName = _settings.ParameterName,
                            ParameterExists = lookup.Exists,
                            IsTypeParameter = lookup.IsTypeParameter,
                            StorageType = ParameterReader.StorageLabel(lookup.Parameter),
                            CurrentValue = lookup.DisplayValue,
                            Description = FireRatingComparison.Explain(doorClass, wallClass),
                            // FR-02 is Guided: the answer is usually another door type, and a typed value would not be
                            // checked against the wall. So the fix panel shows this reason instead of a Fix button.
                            FixBlockedReason = $"A door below its wall is fixed in Revit: use a door type rated at least {wallClass.ProjectFormat}, or confirm the rating with the fire consultant.",
                            SuggestedAction = "Check the required door rating with the fire consultant. If the door must match the wall, change the door type (or its Fire Rating) in Revit."
                        });
                    }
                    else if (comparison == DoorVersusWall.NotComparable)
                    {
                        // A rating ModelGuard cannot read is not a finding: FR-01 already covers a missing rating.
                        notCompared++;
                    }
                }
                continue;
            }

            issues.Add(new ModelIssue
            {
                RuleName = Name,
                // A missing or duplicated parameter is a setup fault; an empty or "not rated" value is the door's own.
                CheckId = !lookup.Exists || lookup.IsAmbiguous ? CheckIds.Setup : CheckIds.DoorFireRating,
                Category = "Doors",
                ElementId = door.Id.Value,
                ElementUniqueId = door.UniqueId,
                ElementName = $"{door.Symbol.FamilyName}: {door.Name}",
                ParameterName = _settings.ParameterName,
                ParameterExists = lookup.Exists,
                IsTypeParameter = lookup.IsTypeParameter,
                StorageType = ParameterReader.StorageLabel(lookup.Parameter),
                CurrentValue = lookup.DisplayValue,
                Description = !lookup.Exists
                    ? $"Parameter '{_settings.ParameterName}' not found on door or its type. Required because {reason}."
                    : lookup.IsAmbiguous
                        ? $"There are {lookup.MatchCount} parameters named '{_settings.ParameterName}' on this " +
                          $"{(lookup.IsTypeParameter ? "door type" : "door")}, so ModelGuard cannot tell which one holds the rating. Required because {reason}."
                    : lookup.HasValue
                        ? $"Fire rating is '{lookup.DisplayValue}', which means not rated. A rating is required because {reason}."
                        : $"Fire rating is empty. Required because {reason}.",
                SuggestedAction = !lookup.Exists
                    ? "Add the parameter to the door family/project, or correct the parameter name in ModelGuard settings."
                    : lookup.IsAmbiguous
                        ? $"Rename or remove the duplicate '{_settings.ParameterName}' parameter in Revit, then scan again."
                    : lookup.IsTypeParameter
                        ? "Confirm the required rating with the fire consultant, then set it on the door type (affects all doors of this type)."
                        : "Confirm the required rating with the fire consultant, then set it on this door."
            });
        }

        result.Issues.AddRange(ModelIssue.FoldMissing(issues, result.ElementsChecked, Name, "Doors", _settings.ParameterName));
        // FR-02 comes after FR-01's issues, so a door's FR-01 row keeps the place it always had.
        result.Issues.AddRange(belowWallIssues);
        result.Covers.Add(CheckIds.DoorFireRating);
        result.Covers.Add(CheckIds.DoorBelowWall);
        result.Note = _settings.Scope switch
        {
            FireRatingScope.HostWallFireRated => $"{result.ElementsChecked} of {totalDoors} doors are in fire-rated walls.",
            FireRatingScope.TypeNameContains => $"{result.ElementsChecked} of {totalDoors} doors match type names: {string.Join(", ", _settings.TypeNameContains)}.",
            _ => $"All {totalDoors} doors checked."
        } + (excludedDoors > 0 ? $" {excludedDoors} door(s) skipped by family name." : "") +
              (belowWall > 0 ? $" {belowWall} door(s) rated lower than their wall." : "") +
              (notCompared > 0 ? $" {notCompared} door rating(s) could not be compared (not a fire class ModelGuard can read)." : "");
        return result;
    }

    /// <param name="wallRating">The host wall's rating when the scope is by wall ("" if it can't be told), else null.</param>
    private bool RequiresFireRating(Document doc, FamilyInstance door, out string reason, out string? wallRating)
    {
        wallRating = null;
        switch (_settings.Scope)
        {
            case FireRatingScope.AllDoors:
                reason = "the project requires a fire rating on every door";
                return true;

            case FireRatingScope.TypeNameContains:
                string name = $"{door.Symbol.FamilyName} {door.Name}";
                string? match = _settings.TypeNameContains
                    .FirstOrDefault(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));
                reason = $"its type name contains '{match}'";
                return match != null;

            default: // HostWallFireRated
                reason = "";
                wallRating = "";
                if (door.Host is not Wall wall)
                    return false;
                ParameterLookup hostRating = ParameterReader.Find(doc, wall, _settings.HostWallParameterName);
                // With duplicate rating parameters the wall might be rated, so the door is checked rather than skipped.
                if (hostRating.IsAmbiguous)
                {
                    reason = $"its host wall has {hostRating.MatchCount} parameters named '{_settings.HostWallParameterName}', " +
                             "so ModelGuard cannot tell whether the wall is fire-rated";
                    return true;
                }
                if (!hostRating.HasValue || !_settings.IsRated(hostRating.DisplayValue))
                    return false;
                wallRating = hostRating.DisplayValue;
                reason = $"its host wall is fire-rated ({hostRating.DisplayValue})";
                return true;
        }
    }
}
