using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Rooms must be placed, enclosed, unique and named, so room and area information can be harvested (BEP 14).
/// Reads the facts from Revit; <see cref="RoomCheck"/> decides what is wrong.
/// </summary>
public class RoomRule : IValidationRule
{
    private const string NotFixable = "Edit the room in Revit (place it, close its boundary, or set its number and name).";

    private readonly RoomRuleSettings _settings;

    public RoomRule(RoomRuleSettings settings) => _settings = settings;

    public string Name => "Rooms";
    public bool IsEnabled => _settings.Enabled;

    public RuleResult Validate(Document doc, ScanScope scope)
    {
        var result = new RuleResult();
        // Revit flags redundant rooms (two rooms in one enclosed area) as a warning, not as a room property.
        var redundant = doc.GetWarnings()
            .Where(w => w.GetFailureDefinitionId().Guid == BuiltInFailures.RoomFailures.RoomsInSameRegionRooms.Guid)
            .SelectMany(w => w.GetFailingElements()).Select(id => id.Value).ToHashSet();

        var rooms = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType()
            .OfType<Room>().Where(scope.Includes).ToList();
        var facts = rooms.Select(r => new RoomFacts(r.Id.Value, r.Number ?? "",
            r.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? "", r.Level?.Name ?? "", r.Location != null,
            UnitUtils.ConvertFromInternalUnits(r.Area, UnitTypeId.SquareMeters), redundant.Contains(r.Id.Value))).ToList();
        IReadOnlyList<RoomProblem> problems = RoomCheck.Check(facts);
        var byRoom = rooms.ToDictionary(r => r.Id.Value);

        result.ElementsChecked = rooms.Count;
        var failing = problems.Select(p => p.ElementId).ToHashSet();
        foreach (RoomFacts room in facts)
            result.Checked.Add(new CheckedElement(room.ElementId, "Rooms", !failing.Contains(room.ElementId), room.Number.Trim()));

        foreach (RoomProblem problem in problems)
        {
            Room room = byRoom[problem.ElementId];
            string number = (room.Number ?? "").Trim();
            result.Issues.Add(new ModelIssue
            {
                RuleName = Name,
                CheckId = CheckIds.ForRoom(problem.Kind),
                Category = room.Category?.Name ?? "Rooms",
                ElementId = problem.ElementId,
                ElementUniqueId = room.UniqueId,
                ElementName = number.Length > 0 ? $"Room {number} {room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString()}".TrimEnd() : "Room (no number)",
                ParameterName = "",
                ParameterExists = true,
                IsModelCheck = true,
                CurrentValue = RoomCheck.Label(problem.Kind),
                FixBlockedReason = NotFixable,
                // A duplicate number selects every room that shares it.
                RelatedElementIds = problem.Kind == RoomProblemKind.DuplicateNumber
                    ? facts.Where(f => f.ElementId != problem.ElementId && f.Number.Trim().Length > 0 &&
                                       string.Equals(f.Number.Trim(), number, StringComparison.OrdinalIgnoreCase))
                        .Select(f => f.ElementId).ToList()
                    : Array.Empty<long>(),
                Description = problem.Description,
                SuggestedAction = problem.SuggestedAction
            });
        }

        int unplaced = facts.Count(f => !f.Placed);
        result.Covers.AddRange(CheckIds.RoomChecks);
        result.Note = $"{rooms.Count} room(s) checked." + (unplaced > 0 ? $" {unplaced} not placed." : "");
        return result;
    }
}
