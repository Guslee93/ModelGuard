using System.IO;
using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Checks the project's property requirements table (BEP 14.6: the BIM-egenskapsmatrise, with exact property names).
/// One rule per "Rule" group in the table, e.g. "Acoustic rating". Nothing is checked that the table doesn't list.
/// </summary>
public class PropertyRequirementRule : IValidationRule
{
    private readonly IReadOnlyList<RequirementRow> _rows;
    private readonly IReadOnlyList<string> _emptyValues;

    private PropertyRequirementRule(string name, IReadOnlyList<RequirementRow> rows, IReadOnlyList<string> emptyValues)
    {
        Name = name;
        _rows = rows;
        _emptyValues = emptyValues;
    }

    public string Name { get; }
    public bool IsEnabled => true;

    /// <summary>
    /// The rules in the requirements file, plus a setup issue if the file can't be read or has errors (valid rows still run).
    /// </summary>
    public static (List<PropertyRequirementRule> Rules, ModelIssue? SetupIssue) Load(string path, RequirementsSettings settings)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            string reason = ex is FileNotFoundException or DirectoryNotFoundException ? "file not found" : ex.Message;
            return (new(), SetupIssue(path, $"The requirements file could not be read ({reason}), so no property requirements were checked."));
        }

        RequirementTableResult table = RequirementTable.Parse(text);
        // The table parser only checks the OST_ prefix; a typo such as OST_Wall must not pass silently as "all clear".
        var errors = table.Errors.ToList();
        var rows = new List<RequirementRow>();
        foreach (RequirementRow row in table.Rows)
        {
            if (Enum.TryParse(row.Category, out BuiltInCategory _))
                rows.Add(row);
            else
                errors.Add($"Line {row.Line}: '{row.Category}' is not a Revit category.");
        }
        table = new RequirementTableResult(rows, errors.OrderBy(LineOf).ToList());
        var rules = table.Rows.GroupBy(r => r.Rule, StringComparer.OrdinalIgnoreCase)
            .Select(g => new PropertyRequirementRule(g.First().Rule, g.ToList(), settings.EmptyValues)).ToList();
        ModelIssue? setup = table.Errors.Count == 0 ? null : SetupIssue(path,
            $"The requirements file has {table.Errors.Count} problem(s); those rows were skipped: " +
            string.Join(" ", table.Errors.Take(5)) + (table.Errors.Count > 5 ? $" … and {table.Errors.Count - 5} more." : ""));
        if (setup == null && rules.Count == 0)
            setup = SetupIssue(path, "The requirements file has no requirement rows, so nothing was checked.");
        return (rules, setup);
    }

    private static int LineOf(string error) =>
        error.StartsWith("Line ", StringComparison.Ordinal) && int.TryParse(error[5..].Split(':')[0], out int line) ? line : 0;

    private static ModelIssue SetupIssue(string path, string description) => new()
    {
        RuleName = "Property requirements",
        CheckId = CheckIds.Setup,
        Category = "Settings",
        ElementName = Path.GetFileName(path),
        ParameterName = "",
        ParameterExists = false,
        CurrentValue = "(not checked)",
        ElementCount = 1,
        FixBlockedReason = "Correct the requirements file, then scan again.",
        Description = description,
        SuggestedAction = $"Open {path} and correct the lines listed, or change Requirements.File in ModelGuard settings."
    };

    public RuleResult Validate(Document doc, ScanScope scope)
    {
        var result = new RuleResult();
        var unknownCategories = new List<string>();
        foreach (RequirementRow row in _rows)
        {
            if (!Enum.TryParse(row.Category, out BuiltInCategory category))
            {
                unknownCategories.Add(row.Category);
                continue;
            }

            var rowIssues = new List<ModelIssue>();
            // Kept apart from rowIssues, so folding a missing property into one category row can't hide them.
            var conditionIssues = new List<ModelIssue>();
            int checkedHere = 0;
            string categoryLabel = row.Category[4..];
            foreach (Element element in new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType())
            {
                if (!scope.Includes(element) || !RequirementCheck.MatchesTypeName(row, RequiredParameterRule.ElementLabel(doc, element)))
                    continue;
                Applies applies = ConditionHolds(doc, element, row.Condition);
                if (applies == Applies.No)
                    continue;

                result.ElementsChecked++;
                checkedHere++;
                categoryLabel = element.Category?.Name ?? categoryLabel;
                ParameterLookup lookup = ParameterReader.Find(doc, element, row.Property);
                string value = lookup.Exists && !lookup.IsAmbiguous && lookup.HasValue ? RequiredParameterRule.RawValue(lookup.Parameter!) : "";
                string? nearMiss = lookup.Exists ? null : RequirementCheck.NearMiss(row.Property, ParameterNames(doc, element));
                string? problem =
                    !lookup.Exists
                        ? nearMiss != null
                            ? $"Parameter '{row.Property}' not found, but '{nearMiss}' is. The BEP (14.6) requires the exact name '{row.Property}'."
                            : $"Parameter '{row.Property}' not found on this element or its type."
                        : lookup.IsAmbiguous
                            ? $"There are {lookup.MatchCount} parameters named '{row.Property}' on this " +
                              $"{(lookup.IsTypeParameter ? "type" : "element")}, so ModelGuard cannot tell which one holds the value."
                            : !RequirementCheck.IsSet(value, _emptyValues)
                                ? row.Required ? $"{row.Property} is empty." : null
                                : RequirementCheck.ValueProblem(row, value);
                // Duplicate condition parameters: whether the requirement applies can't be told. The element is checked to be
                // safe, and the duplicate is reported on its own, whatever the property's result.
                if (applies == Applies.Unclear)
                    conditionIssues.Add(ConditionIssue(doc, element, row, categoryLabel));

                result.Checked.Add(new CheckedElement(element.Id.Value, element.Category?.Name ?? categoryLabel,
                    problem == null && applies != Applies.Unclear, value));
                if (problem == null)
                    continue;

                string source = row.Source.Length > 0 ? $" (requirement: {row.Source})" : "";
                rowIssues.Add(new ModelIssue
                {
                    RuleName = Name,
                    CheckId = CheckIds.ForParameter(ParameterRuleKind.Requirement,
                        !lookup.Exists ? ParameterOutcome.NotFound
                        : lookup.IsAmbiguous ? ParameterOutcome.Ambiguous
                        : ParameterOutcome.ValueProblem),
                    Category = element.Category?.Name ?? categoryLabel,
                    ElementId = element.Id.Value,
                    ElementUniqueId = element.UniqueId,
                    ElementName = RequiredParameterRule.ElementLabel(doc, element),
                    ParameterName = row.Property,
                    ParameterExists = lookup.Exists,
                    IsTypeParameter = lookup.IsTypeParameter,
                    StorageType = ParameterReader.StorageLabel(lookup.Parameter),
                    AllowedValues = row.AllowedValues.Count > 0 ? row.AllowedValues : null,
                    ValuePattern = row.Pattern,
                    AllowedValuesIgnoreCase = true,
                    EmptyValues = row.Required ? _emptyValues : Array.Empty<string>(),
                    NearMissName = nearMiss,
                    CurrentValue = lookup.DisplayValue,
                    Description = problem + source,
                    SuggestedAction = !lookup.Exists
                        ? nearMiss != null
                            ? $"Rename the parameter '{nearMiss}' to '{row.Property}' (or use the shared parameter with that exact name)."
                            : $"Add the '{row.Property}' parameter to this category, or correct the requirements file."
                        : lookup.IsAmbiguous
                            ? $"Rename or remove the duplicate '{row.Property}' parameter in Revit, then scan again."
                            : SuggestedAction(row)
                });
            }

            IReadOnlyList<ModelIssue> folded = ModelIssue.FoldMissing(rowIssues, checkedHere, Name, categoryLabel, row.Property);
            // Folding into one "missing on the category" row must not lose the rename hint (lydkrav instead of Lydkrav).
            var wrongNames = rowIssues.Where(i => i.NearMissName != null).GroupBy(i => i.NearMissName!, StringComparer.Ordinal)
                .Select(g => (Name: g.Key, Count: g.Count())).OrderByDescending(g => g.Count).ThenBy(g => g.Name, StringComparer.Ordinal).ToList();
            if (folded.Count == 1 && folded[0].IsCategoryIssue && wrongNames.Count > 0)
                folded = new[] { NearMissCategory(folded[0], row.Property, wrongNames) };
            result.Issues.AddRange(folded);
            result.Issues.AddRange(conditionIssues);
        }

        result.Covers.AddRange(CheckIds.Covered(ParameterRuleKind.Requirement, hasCodeList: false, hasTarget: false));
        result.Note = $"{result.ElementsChecked} element check(s) from {_rows.Count} requirement row(s)." +
                      (unknownCategories.Count > 0 ? $" Unknown categories ignored: {string.Join(", ", unknownCategories.Distinct())}." : "");
        return result;
    }

    private ModelIssue ConditionIssue(Document doc, Element element, RequirementRow row, string categoryLabel)
    {
        string where = row.Condition.Kind == ConditionKind.HostHasValue ? "host" : "element";
        return new ModelIssue
        {
            RuleName = Name,
            // A duplicated parameter is a setup fault, like an ambiguous property.
            CheckId = CheckIds.Setup,
            Category = element.Category?.Name ?? categoryLabel,
            ElementId = element.Id.Value,
            ElementUniqueId = element.UniqueId,
            ElementName = RequiredParameterRule.ElementLabel(doc, element),
            ParameterName = row.Condition.Parameter,
            ParameterExists = true,
            // The duplicate may sit on the host or a type, not on this element: nothing here to fix, so scope "Model".
            IsModelCheck = true,
            CurrentValue = "(appears more than once)",
            FixBlockedReason = $"Rename or remove the duplicate '{row.Condition.Parameter}' parameter in Revit, then scan again.",
            Description = $"'{row.Condition.Parameter}' appears more than once on the {where}, so ModelGuard can't tell whether " +
                          $"{row.Property} is required here. The element was checked for {row.Property} to be safe.",
            SuggestedAction = $"Rename or remove the duplicate '{row.Condition.Parameter}' parameter on the {where} in Revit, then scan again."
        };
    }

    /// <summary>One row for the category that keeps every near-miss name found, with how many elements have it.</summary>
    private static ModelIssue NearMissCategory(ModelIssue folded, string property, IReadOnlyList<(string Name, int Count)> wrongNames)
    {
        string found = string.Join(", ", wrongNames.Select(w => $"'{w.Name}' on {w.Count}"));
        string names = string.Join(" and ", wrongNames.Select(w => $"'{w.Name}'"));
        return new ModelIssue
        {
            RuleName = folded.RuleName,
            CheckId = folded.CheckId,
            Category = folded.Category,
            ElementName = folded.ElementName,
            ParameterName = property,
            ParameterExists = false,
            CurrentValue = $"(found {names})",
            ElementCount = folded.ElementCount,
            NearMissName = wrongNames[0].Name,
            Description = $"'{property}' is not on any of the {folded.ElementCount} {folded.Category} element(s) checked, but almost the same " +
                          $"name is ({found}). The BEP (14.6) requires the exact name '{property}'.",
            SuggestedAction = $"Rename {names} to '{property}' (or use the shared parameter with that exact name), then scan again."
        };
    }

    private static string SuggestedAction(RequirementRow row) =>
        $"Enter the {row.Property} value the project requires for this element." +
        (row.AllowedValues.Count > 0 ? $" Allowed: {string.Join(", ", row.AllowedValues)}." : "") +
        (row.Pattern != null ? $" Format: {row.Pattern}." : "") +
        " ModelGuard does not choose the value.";

    private enum Applies { No, Yes, Unclear }

    private Applies ConditionHolds(Document doc, Element element, RequirementCondition condition) => condition.Kind switch
    {
        ConditionKind.HasValue => IsSet(doc, element, condition.Parameter),
        ConditionKind.HostHasValue => element is FamilyInstance { Host: { } host } ? IsSet(doc, host, condition.Parameter) : Applies.No,
        _ => Applies.Yes
    };

    /// <summary>Unclear when the parameter appears twice: whichever Revit returns first must not decide, so the element is checked.</summary>
    private Applies IsSet(Document doc, Element element, string parameter)
    {
        ParameterLookup lookup = ParameterReader.Find(doc, element, parameter);
        if (lookup.IsAmbiguous)
            return Applies.Unclear;
        return lookup.Exists && lookup.HasValue && RequirementCheck.IsSet(RequiredParameterRule.RawValue(lookup.Parameter!), _emptyValues)
            ? Applies.Yes : Applies.No;
    }

    private static IEnumerable<string> ParameterNames(Document doc, Element element)
    {
        foreach (Parameter p in element.Parameters)
            yield return p.Definition.Name;
        if (doc.GetElement(element.GetTypeId()) is Element type)
            foreach (Parameter p in type.Parameters)
                yield return p.Definition.Name;
    }
}
