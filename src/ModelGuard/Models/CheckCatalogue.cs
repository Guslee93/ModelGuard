namespace ModelGuard.Models;

/// <summary>The impact of a check finding.</summary>
public enum Severity { Info, Warning, Critical }
/// <summary>The available level of help for a finding.</summary>
public enum FixLevel { Report, Guided, Suggested, Auto }
/// <summary>Whether a check applies to an element or the model.</summary>
public enum CheckLevel { Element, Model }
/// <summary>A check and its reporting metadata.</summary>
public sealed record CheckDefinition(string Id, string Name, string Group, Severity Severity, FixLevel FixLevel, CheckLevel Level);

/// <summary>The ordered catalogue of supported checks.</summary>
public static class CheckCatalogue
{
    /// <summary>All checks in catalogue order.</summary>
    public static IReadOnlyList<CheckDefinition> All { get; } = Array.AsReadOnly(new CheckDefinition[]
    {
        new("CL-01", "TFM missing", "Classification and coding", Severity.Critical, FixLevel.Suggested, CheckLevel.Element),
        new("CL-02", "TFM format", "Classification and coding", Severity.Critical, FixLevel.Auto, CheckLevel.Element),
        new("CL-03", "TFM type and instance disagree", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("CL-04", "Duplicate TFM component number", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("CL-05", "NS 3451 code missing or not in the code table", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("CL-07", "Mark duplicated", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("CL-08", "Required parameter empty", "Classification and coding", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("CL-10", "TFM not on the approved code list", "Classification and coding", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
        new("CL-11", "TFM system number needs a project decision", "Classification and coding", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
        new("MM-01", "MMI missing or not valid", "MMI", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("MM-02", "MMI below target", "MMI", Severity.Info, FixLevel.Guided, CheckLevel.Element),
        new("FR-01", "Door fire rating missing", "Fire", Severity.Critical, FixLevel.Auto, CheckLevel.Element),
        new("FR-02", "Door rating below host wall", "Fire", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
        new("RM-01", "Room number missing or duplicated", "Rooms and areas", Severity.Critical, FixLevel.Suggested, CheckLevel.Element),
        new("RM-03", "Room name missing", "Rooms and areas", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("RM-04", "Rooms unplaced, not enclosed or redundant", "Rooms and areas", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("MH-01", "Revit warnings", "Model health", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
        new("MH-02", "Identical instances in the same place", "Model health", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("MH-03", "Phantom infill walls", "Model health", Severity.Warning, FixLevel.Suggested, CheckLevel.Element),
        new("MH-04", "In-place families", "Model health", Severity.Info, FixLevel.Guided, CheckLevel.Element),
        new("MH-05", "Imported CAD", "Model health", Severity.Warning, FixLevel.Guided, CheckLevel.Element),
        new("MH-06", "Unused families and types", "Model health", Severity.Info, FixLevel.Suggested, CheckLevel.Element),
        new("MH-07", "Unnamed reference planes", "Model health", Severity.Info, FixLevel.Guided, CheckLevel.Element),
        new("CS-01", "Grids, levels or links not pinned", "Coordination and setup", Severity.Warning, FixLevel.Auto, CheckLevel.Element),
        new("CS-02", "Elements far from the internal origin", "Coordination and setup", Severity.Critical, FixLevel.Guided, CheckLevel.Element),
        new("CS-03", "Revit links not on their own workset", "Coordination and setup", Severity.Info, FixLevel.Suggested, CheckLevel.Element),
        new("SET-01", "Setup problem", "Setup", Severity.Critical, FixLevel.Guided, CheckLevel.Model),
        new("DL-01", "File name", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
        new("DL-02", "Units", "Delivery", Severity.Critical, FixLevel.Report, CheckLevel.Model),
        new("DL-03", "Coordinates", "Delivery", Severity.Critical, FixLevel.Report, CheckLevel.Model),
        new("DL-04", "Links and imports", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
        new("DL-05", "Sheet numbers", "Delivery", Severity.Warning, FixLevel.Report, CheckLevel.Model),
    });

    /// <summary>Finds an exact, case-sensitive ID, or returns null when unknown.</summary>
    public static CheckDefinition? Find(string id) => All.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.Ordinal));
}
