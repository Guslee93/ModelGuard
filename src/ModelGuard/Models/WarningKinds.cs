namespace ModelGuard.Models;

/// <summary>The groups of Revit warnings ModelGuard reports, each tied to a BEP modelling rule.</summary>
public enum WarningKind { DuplicateInstances, Overlap, RoomBoundary, Join, Inaccurate, Other }

/// <summary>Labels and advice per warning group. Revit-free, so the wording can be tested.</summary>
public static class WarningKinds
{
    public static string Label(WarningKind kind) => kind switch
    {
        WarningKind.DuplicateInstances => "Duplicate elements",
        WarningKind.Overlap => "Overlapping elements",
        WarningKind.RoomBoundary => "Room boundary problem",
        WarningKind.Join => "Join problem",
        WarningKind.Inaccurate => "Slightly off axis",
        _ => "Other warning"
    };

    /// <summary>Why the project cares, with the BEP section.</summary>
    public static string Why(WarningKind kind) => kind switch
    {
        WarningKind.DuplicateInstances => "The IFC model must not contain duplicated geometry (BEP 14.3).",
        WarningKind.Overlap => "Overlaps give wrong quantities and count as internal clashes (BEP 14.3).",
        WarningKind.RoomBoundary => "Room and area information must be usable (BEP 14).",
        WarningKind.Join => "Elements must be joined correctly, e.g. walls cut against walls, floors and roofs (BEP 14.3).",
        WarningKind.Inaccurate => "Elements slightly off axis cause joins and dimensions to fail (BEP 14.3).",
        _ => "Revit reports a problem with these elements."
    };

    public static string Action(WarningKind kind) => kind switch
    {
        WarningKind.DuplicateInstances => "Delete one of the identical elements.",
        WarningKind.Overlap => "Remove or shorten one of the overlapping elements.",
        WarningKind.RoomBoundary => "Remove the overlapping boundary line, or close or split the room boundary.",
        WarningKind.Join => "Join, unjoin or adjust the elements so Revit can keep the join.",
        WarningKind.Inaccurate => "Align the element to the axis or grid (it is a fraction of a degree off).",
        _ => "Open Manage → Review Warnings in Revit for details."
    };
}
