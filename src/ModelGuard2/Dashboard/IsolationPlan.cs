using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>A box in model coordinates, measured in feet.</summary>
public sealed record Box(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ);

/// <summary>An element to show with its severity and optional bounds.</summary>
public sealed record IsolationTarget(long ElementId, Severity Severity, Box? Bounds);

/// <summary>The elements and framing to apply in the view.</summary>
public sealed record IsolationPlan(IReadOnlyList<IsolationTarget> Targets, Box? SectionBox, int Skipped, bool SelectElements);

/// <summary>How to show the elements when view ownership is considered.</summary>
public enum IsolationMode { View, SelectOnly }

/// <summary>
/// Decides what isolating a check shows: which elements in which colour, the section box, and whether to select them.
/// Revit-free, so it is unit-tested; Task 6's IsolationView applies the plan in the ModelGuard 3D view.
/// </summary>
public static class IsolationPlanner
{
    public const double PaddingFeet = 3.28084; // 1 m
    /// <summary>Spike S2: selecting and zooming to thousands of elements takes minutes; above this, colour and frame only.</summary>
    public const int SelectLimit = 50;

    /// <summary>
    /// Each issue's element plus its related elements, without category issues; an element in several issues gets the
    /// highest severity. Sorted Critical first, then by element ID.
    /// </summary>
    public static IReadOnlyList<(long ElementId, Severity Severity)> Elements(
        IReadOnlyList<ModelIssue> issues, Func<string, Severity> severityOf)
    {
        var elements = new Dictionary<long, Severity>();
        foreach (ModelIssue issue in issues)
        {
            if (issue.IsCategoryIssue)
                continue;
            Severity severity = severityOf(issue.CheckId);
            Add(issue.ElementId, severity);
            foreach (long id in issue.RelatedElementIds)
                Add(id, severity);
        }
        return elements.OrderByDescending(e => e.Value).ThenBy(e => e.Key)
            .Select(e => (ElementId: e.Key, Severity: e.Value)).ToArray();

        void Add(long id, Severity severity)
        {
            if (id > 0 && (!elements.TryGetValue(id, out Severity existing) || severity > existing))
                elements[id] = severity;
        }
    }

    /// <summary>Keeps all targets and pads the union of their available bounds.</summary>
    public static IsolationPlan Plan(IReadOnlyList<IsolationTarget> targets, int skipped)
    {
        Box? union = null;
        foreach (IsolationTarget target in targets)
        {
            if (target.Bounds is not Box box)
                continue;
            union = union is null ? box : new Box(
                Math.Min(union.MinX, box.MinX), Math.Min(union.MinY, box.MinY), Math.Min(union.MinZ, box.MinZ),
                Math.Max(union.MaxX, box.MaxX), Math.Max(union.MaxY, box.MaxY), Math.Max(union.MaxZ, box.MaxZ));
        }
        Box? sectionBox = union is null ? null : new Box(
            union.MinX - PaddingFeet, union.MinY - PaddingFeet, union.MinZ - PaddingFeet,
            union.MaxX + PaddingFeet, union.MaxY + PaddingFeet, union.MaxZ + PaddingFeet);
        return new IsolationPlan(targets, sectionBox, skipped, targets.Count <= SelectLimit);
    }

    /// <summary>Advances to the next element, wrapping at the end.</summary>
    public static int Next(int current, int count) => count == 0 ? 0 : (current + 1) % count;

    /// <summary>Uses selection when another user owns the view.</summary>
    public static (IsolationMode Mode, string? Message) ForOwnership(string? viewOwner, string currentUser) =>
        string.IsNullOrWhiteSpace(viewOwner) || string.Equals(viewOwner, currentUser, StringComparison.OrdinalIgnoreCase)
            ? (IsolationMode.View, null)
            : (IsolationMode.SelectOnly, $"The ModelGuard view is borrowed by {viewOwner}. Showing the elements by selection instead.");
}
