using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard2.Dashboard;

namespace ModelGuard2.Services;

/// <summary>Finds the level of each issue's element, for the "By floor" chart. Read-only.</summary>
public static class FloorLookup
{
    /// <summary>Element id -> level, for issues about one element that is on a level. Others are left out.</summary>
    public static Dictionary<long, FloorInfo> ForIssues(Document doc, IEnumerable<ModelIssue> issues)
    {
        var floors = new Dictionary<long, FloorInfo>();
        var levels = new Dictionary<ElementId, FloorInfo?>();
        foreach (ModelIssue issue in issues)
        {
            if (issue.IsCategoryIssue || floors.ContainsKey(issue.ElementId))
                continue;
            Element? element = doc.GetElement(new ElementId(issue.ElementId));
            // The numeric ID can be reused after a delete; the unique ID says whether it is still the same element.
            if (element == null || element.UniqueId != issue.ElementUniqueId)
                continue;
            ElementId levelId = LevelOf(element);
            if (levelId == ElementId.InvalidElementId)
                continue;
            if (!levels.TryGetValue(levelId, out FloorInfo? floor))
                levels[levelId] = floor = doc.GetElement(levelId) is Level level ? new FloorInfo(level.Name, level.Elevation) : null;
            if (floor != null)
                floors[issue.ElementId] = floor;
        }
        return floors;
    }

    /// <summary>
    /// Element.LevelId covers walls, floors, roofs and most families. Some hosted families (doors, windows) leave it
    /// empty and keep the level in a parameter or on their host.
    /// </summary>
    private static ElementId LevelOf(Element element)
    {
        if (element.LevelId != ElementId.InvalidElementId)
            return element.LevelId;
        foreach (BuiltInParameter bip in new[] { BuiltInParameter.FAMILY_LEVEL_PARAM, BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM,
                     BuiltInParameter.SCHEDULE_LEVEL_PARAM })
        {
            if (element.get_Parameter(bip)?.AsElementId() is { } id && id != ElementId.InvalidElementId)
                return id;
        }
        return element is FamilyInstance { Host: { } host } ? host.LevelId : ElementId.InvalidElementId;
    }
}
