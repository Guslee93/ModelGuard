using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Models;
using ModelGuard.Services;
using ModelGuard2.Dashboard;

namespace ModelGuard2.Services;

/// <summary>
/// Shows a check's findings in ModelGuard's own 3D view: a section box around them, critical red and warning amber,
/// the rest of the model transparent grey. The one change ModelGuard makes without a preview: it only touches the
/// "ModelGuard" view and its two selection sets, never an element or the user's own views, and each isolate is one
/// undo step ("ModelGuard: isolate"). How it colours comes from spike S2 (docs/M2-SPIKES.md, decisions 1–7).
/// </summary>
public static class IsolationView
{
    /// <summary>Reserved: the first non-template 3D view with this exact name is the ModelGuard view.</summary>
    public const string ViewName = "ModelGuard";
    private const string CriticalSet = "ModelGuard critical";
    private const string WarningSet = "ModelGuard warning";
    private const int Transparency = 60;

    private static readonly Color Red = new(0xE5, 0x48, 0x4D);
    private static readonly Color Amber = new(0xF5, 0x9E, 0x0B);
    private static readonly Color Grey = new(0xA0, 0xA0, 0xA0);

    /// <summary>Hidden once when the view is made, so it isn't buried in scope boxes and datums (S2 finding F8).</summary>
    private static readonly BuiltInCategory[] Clutter =
    {
        BuiltInCategory.OST_VolumeOfInterest, BuiltInCategory.OST_Levels, BuiltInCategory.OST_Grids,
        BuiltInCategory.OST_CLines, BuiltInCategory.OST_Sections, BuiltInCategory.OST_Elev, BuiltInCategory.OST_RvtLinks
    };

    /// <summary>The view's id per document key: finding it by collector costs 2–3 s on a large model (F5).</summary>
    private static readonly Dictionary<string, ElementId> ViewIds = new();

    /// <summary>The solid fill and ModelGuard's two sets per document key (null: not made yet), so an isolate runs no
    /// document-wide collector once they are known. Set when <see cref="SetsInUseElsewhere"/> has checked them.</summary>
    private static readonly Dictionary<string, (ElementId Solid, ElementId? Critical, ElementId? Warning)> SetIds = new();

    /// <summary>True once the ModelGuard view is known in this session; the first isolate in a model may create it.</summary>
    public static bool IsKnown(string docKey) => ViewIds.ContainsKey(docKey);

    /// <summary>Colours and frames the issues' elements in the ModelGuard view and opens it.</summary>
    /// <param name="label">What is isolated, for the status line, e.g. "CL-02 TFM format".</param>
    /// <param name="targets">Receives the isolated elements (Critical first) with their UniqueIds, for "click again" to step
    /// through without ever following a reused ID.</param>
    /// <returns>The status text for the page.</returns>
    public static string Isolate(UIApplication app, string scannedDocKey, IReadOnlyList<ModelIssue> issues,
        Func<string, Severity> severityOf, string label, List<(long Id, string UniqueId)> targets) =>
        Measure(app, scannedDocKey, issues, severityOf, label, targets).Status;

    /// <summary>What one isolate did and how long it took. Targets is 0 when it was refused or found nothing.</summary>
    /// <param name="OwnWorkSeconds">ModelGuard's part, up to the commit (PERF-03's target is under 1 s). The commit is left
    /// out: that is Revit regenerating the view, 1–280 s on ClientModel (M2 gate).</param>
    /// <param name="TotalSeconds">Up to the view being shown and zoomed, commit included; the self-test adds Revit's redraw.</param>
    public sealed record Outcome(string Status, int Targets, int Skipped, bool Selected, double OwnWorkSeconds, double TotalSeconds);

    /// <inheritdoc cref="Isolate"/>
    public static Outcome Measure(UIApplication app, string scannedDocKey, IReadOnlyList<ModelIssue> issues,
        Func<string, Severity> severityOf, string label, List<(long Id, string UniqueId)> targets)
    {
        targets.Clear();
        if (ActiveScannedDocument(app, scannedDocKey, out string? refusal) is not { } uiDoc)
            return new Outcome(refusal!, 0, 0, false, 0, 0);
        Document doc = uiDoc.Document;
        var timer = Stopwatch.StartNew();

        // The same identity check as select: an issue whose element is gone or whose ID now belongs to another element
        // is skipped. Related elements carry no UniqueId, so only their existence is checked.
        int skipped = 0;
        var current = new List<ModelIssue>();
        foreach (ModelIssue issue in issues.Where(i => !i.IsCategoryIssue))
        {
            if (doc.GetElement(new ElementId(issue.ElementId)) is { } e && e.UniqueId == issue.ElementUniqueId)
                current.Add(issue);
            else
                skipped++;
        }
        var planned = new List<IsolationTarget>();
        foreach ((long id, Severity severity) in IsolationPlanner.Elements(current, severityOf))
        {
            if (doc.GetElement(new ElementId(id)) is not { } element)
            {
                skipped++;
                continue;
            }
            BoundingBoxXYZ? b = element.get_BoundingBox(null);
            planned.Add(new IsolationTarget(id, severity,
                b == null ? null : new Box(b.Min.X, b.Min.Y, b.Min.Z, b.Max.X, b.Max.Y, b.Max.Z)));
        }
        if (planned.Count == 0)
            return new Outcome($"Nothing to isolate for {label}: no element of it is in the model any more." + SkippedText(skipped),
                0, skipped, false, timer.Elapsed.TotalSeconds, timer.Elapsed.TotalSeconds);
        IsolationPlan plan = IsolationPlanner.Plan(planned, skipped);
        List<ElementId> ids = plan.Targets.Select(t => new ElementId(t.ElementId)).ToList();

        View3D? existing = FindView(doc, scannedDocKey);
        string? owner = null;
        if (existing != null && doc.IsWorkshared)
            WorksharingUtils.GetCheckoutStatus(doc, existing.Id, out owner);
        (IsolationMode mode, string? ownerMessage) = IsolationPlanner.ForOwnership(owner, app.Application.Username);
        if (mode == IsolationMode.SelectOnly)
        {
            // Still a result: the elements are selected (or listed for "click again"), only the colouring is left out.
            string selected = SelectAndShow(uiDoc, ids, plan.SelectElements, $"{ids.Count} element(s) of {label}");
            targets.AddRange(TargetsWithIds(doc, plan));
            return new Outcome(ownerMessage + " " + selected + SkippedText(plan.Skipped),
                ids.Count, plan.Skipped, plan.SelectElements, timer.Elapsed.TotalSeconds, timer.Elapsed.TotalSeconds);
        }
        if (SetsInUseElsewhere(doc, scannedDocKey, existing?.Id) is { } inUse)
            return new Outcome(inUse, 0, plan.Skipped, false, timer.Elapsed.TotalSeconds, timer.Elapsed.TotalSeconds);

        View3D view;
        double ownWork;
        using (var t = new Transaction(doc, "ModelGuard: isolate"))
        {
            t.Start();
            view = existing ?? CreateView(doc);
            // Shaded, not hidden line: in hidden line the 60 % transparency doesn't show, so walls hide the red doors
            // behind them (M2 gate). Also set on views made before this changed.
            if (view.DisplayStyle != DisplayStyle.ShadingWithEdges)
                view.DisplayStyle = DisplayStyle.ShadingWithEdges;
            ViewIds[scannedDocKey] = view.Id;
            SetSets(doc, view,
                plan.Targets.Where(x => x.Severity == Severity.Critical).Select(x => new ElementId(x.ElementId)).ToList(),
                plan.Targets.Where(x => x.Severity != Severity.Critical).Select(x => new ElementId(x.ElementId)).ToList());
            GreyTheRest(doc, view);
            if (plan.SectionBox is { } box)
            {
                view.IsSectionBoxActive = true;
                view.SetSectionBox(new BoundingBoxXYZ
                {
                    Min = new XYZ(box.MinX, box.MinY, box.MinZ),
                    Max = new XYZ(box.MaxX, box.MaxY, box.MaxZ)
                });
            }
            ownWork = timer.Elapsed.TotalSeconds;
            t.Commit();
        }

        uiDoc.ActiveView = view;
        // Select without ShowElements: that may open another view (rooms: a floor plan, M2 gate) and leave the ModelGuard
        // view behind. The section box already frames the findings, so zooming to fit shows them.
        if (plan.SelectElements)
            uiDoc.Selection.SetElementIds(ids);
        uiDoc.GetOpenUIViews().FirstOrDefault(v => v.ViewId == view.Id)?.ZoomToFit();
        string shown = plan.SelectElements ? ""
            : " Too many to select: pick one to zoom to it, or click the row again to step through them.";
        targets.AddRange(TargetsWithIds(doc, plan));
        double total = timer.Elapsed.TotalSeconds;
        return new Outcome($"Isolated {ids.Count} element(s) of {label} in the ModelGuard view ({ownWork:0.0} s, " +
                           $"{total:0.0} s with Revit's regenerate and redraw).{shown}" + SkippedText(plan.Skipped),
            ids.Count, plan.Skipped, plan.SelectElements, ownWork, total);
    }

    /// <summary>The ModelGuard view's filters as the self-test reads them back, e.g. "ModelGuard critical: 12 element(s), #E5484D".</summary>
    public static IReadOnlyList<string> Describe(Document doc)
    {
        if (FindView(doc, ElementSelector.DocumentKey(doc)) is not { } view)
            return new[] { "no ModelGuard view" };
        var lines = new List<string>();
        foreach (ElementId id in view.GetFilters())
        {
            if (doc.GetElement(id) is not SelectionFilterElement set || !set.Name.StartsWith(ViewName, StringComparison.Ordinal))
                continue;
            Color c = view.GetFilterOverrides(id).SurfaceForegroundPatternColor;
            lines.Add($"{set.Name}: {set.GetElementIds().Count} element(s), " +
                      (c.IsValid ? $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}" : "no colour") +
                      (view.GetFilterVisibility(id) ? "" : ", hidden"));
        }
        if (view.IsSectionBoxActive)
            lines.Add("section box on");
        return lines;
    }

    /// <summary>What of ModelGuard's is still in the ModelGuard view; empty after a full Clear.</summary>
    public static IReadOnlyList<string> Leftovers(Document doc)
    {
        if (FindView(doc, ElementSelector.DocumentKey(doc)) is not { } view)
            return Array.Empty<string>();
        var left = new List<string>();
        foreach (ElementId id in view.GetFilters())
            if (doc.GetElement(id) is SelectionFilterElement set && set.Name.StartsWith(ViewName, StringComparison.Ordinal) && set.GetElementIds().Count > 0)
                left.Add($"{set.Name} still holds {set.GetElementIds().Count} element(s)");
        if (view.IsSectionBoxActive)
            left.Add("section box still on");
        int overridden = doc.Settings.Categories.Cast<Category>().Count(c => c.CategoryType == CategoryType.Model
            && view.CanCategoryBeHidden(c.Id) && view.GetCategoryOverrides(c.Id).Transparency != 0);
        if (overridden > 0)
            left.Add($"{overridden} categories still transparent");
        return left;
    }

    /// <summary>Selects one element and zooms to it ("click again" steps through an isolated check).</summary>
    /// <param name="uniqueId">The element's UniqueId when it was isolated: a reused ID counts as gone.</param>
    public static string ZoomTo(UIApplication app, string scannedDocKey, long elementId, string uniqueId)
    {
        if (ActiveScannedDocument(app, scannedDocKey, out string? refusal) is not { } uiDoc)
            return refusal!;
        var id = new ElementId(elementId);
        if (uiDoc.Document.GetElement(id) is not { } element || element.UniqueId != uniqueId)
            return $"Element {elementId} no longer exists. Click Scan again to refresh.";
        return SelectAndShow(uiDoc, new List<ElementId> { id }, true, "") is { Length: > 0 } problem
            ? problem
            : $"Selected {element.Name} ({elementId}).";
    }

    /// <summary>
    /// Removes ModelGuard's colours, greying and section box from the ModelGuard view in every open model where the view
    /// still shows them. That is read from the view, not remembered, so a clear the user undid is cleared again.
    /// Called when the pane is hidden; a model closed meanwhile is simply skipped, and nothing throws.
    /// </summary>
    public static void Clear(UIApplication app)
    {
        foreach (Document doc in app.Application.Documents.Cast<Document>().ToList())
        {
            string key = ElementSelector.DocumentKey(doc);
            // Only models whose view this session found or made: looking it up by name in every open model costs seconds.
            if (!ViewIds.ContainsKey(key) || doc.IsReadOnly || doc.IsModifiable)
                continue;
            try
            {
                if (FindView(doc, key) is not { } view || Leftovers(doc).Count == 0
                    || SetsInUseElsewhere(doc, key, view.Id) != null)
                    continue;
                using var t = new Transaction(doc, "ModelGuard: clear isolate");
                t.Start();
                SetSets(doc, view, new List<ElementId>(), new List<ElementId>());
                var none = new OverrideGraphicSettings();
                foreach (Category category in doc.Settings.Categories)
                    if (category.CategoryType == CategoryType.Model && view.CanCategoryBeHidden(category.Id))
                        view.SetCategoryOverrides(category.Id, none);
                view.IsSectionBoxActive = false;
                t.Commit();
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException)
            {
                // Borrowed by someone else, or Revit is busy with the document: leave it; the next isolate resets it.
            }
        }
    }

    private static UIDocument? ActiveScannedDocument(UIApplication app, string scannedDocKey, out string? refusal)
    {
        UIDocument? uiDoc = app.ActiveUIDocument;
        refusal = uiDoc == null ? "No model is open."
            : ElementSelector.DocumentKey(uiDoc.Document) != scannedDocKey
                ? $"The active model ({uiDoc.Document.Title}) is not the one that was scanned. Switch back to it or click Scan again."
                : null;
        return refusal == null ? uiDoc : null;
    }

    /// <returns>"" when it worked, otherwise what went wrong.</returns>
    private static string SelectAndShow(UIDocument uiDoc, List<ElementId> ids, bool select, string what)
    {
        if (!select)
            return $"Too many to select ({what}): pick a smaller group.";
        uiDoc.Selection.SetElementIds(ids);
        try
        {
            uiDoc.ShowElements(ids);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            return "Selected, but no open view can show it.";
        }
        return what.Length == 0 ? "" : $"Selected {what}.";
    }

    private static IEnumerable<(long Id, string UniqueId)> TargetsWithIds(Document doc, IsolationPlan plan) =>
        plan.Targets.Select(x => (x.ElementId, doc.GetElement(new ElementId(x.ElementId))?.UniqueId ?? ""));

    private static string SkippedText(int skipped) =>
        skipped == 0 ? "" : $" {skipped} element(s) no longer exist (scan again to refresh).";

    /// <summary>The cached view if it is still there, else the first non-template 3D view named "ModelGuard".</summary>
    private static View3D? FindView(Document doc, string docKey)
    {
        if (ViewIds.TryGetValue(docKey, out ElementId? id) && doc.GetElement(id) is View3D cached && !cached.IsTemplate && cached.Name == ViewName)
            return cached;
        View3D? view = new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>()
            .FirstOrDefault(v => !v.IsTemplate && v.Name == ViewName);
        if (view != null)
            ViewIds[docKey] = view.Id;
        else
            ViewIds.Remove(docKey);
        return view;
    }

    /// <summary>The ModelGuard view, set up once to be light: datums and links hidden, coarse. Isolate shades it.</summary>
    private static View3D CreateView(Document doc)
    {
        ViewFamilyType type = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .First(v => v.ViewFamily == ViewFamily.ThreeDimensional);
        View3D view = View3D.CreateIsometric(doc, type.Id);
        view.Name = ViewName;
        // A template assigned by the view type would lock the filters and the section box.
        view.ViewTemplateId = ElementId.InvalidElementId;
        view.DetailLevel = ViewDetailLevel.Coarse;
        foreach (BuiltInCategory clutter in Clutter)
        {
            var id = new ElementId(clutter);
            if (Category.GetCategory(doc, id) != null && view.CanCategoryBeHidden(id))
                view.SetCategoryHidden(id, true);
        }
        return view;
    }

    /// <summary>
    /// Puts the ids into ModelGuard's two selection sets and makes sure the view shows them as solid red / amber. The
    /// ids live in the model, so undo keeps the view and the sets consistent (F7).
    /// </summary>
    private static void SetSets(Document doc, View3D view, ICollection<ElementId> critical, ICollection<ElementId> warning)
    {
        string key = ElementSelector.DocumentKey(doc);
        if (!SetIds.ContainsKey(key))
            SetsInUseElsewhere(doc, key, view.Id);    // fills the cache; a set used elsewhere was refused before this
        (ElementId solid, ElementId? criticalId, ElementId? warningId) = SetIds[key];
        foreach ((string name, ICollection<ElementId> ids, Color colour) in new[] { (CriticalSet, critical, Red), (WarningSet, warning, Amber) })
        {
            ElementId? known = name == CriticalSet ? criticalId : warningId;
            SelectionFilterElement set = known != null && doc.GetElement(known) is SelectionFilterElement cached && cached.Name == name
                ? cached
                : SelectionFilterElement.Create(doc, name);
            if (name == CriticalSet) criticalId = set.Id; else warningId = set.Id;
            SetIds[key] = (solid, criticalId, warningId);
            set.SetElementIds(ids);
            if (!view.IsFilterApplied(set.Id))
                view.AddFilter(set.Id);
            view.SetFilterVisibility(set.Id, true);
            view.SetFilterOverrides(set.Id, new OverrideGraphicSettings()
                .SetSurfaceForegroundPatternId(solid).SetSurfaceForegroundPatternColor(colour)
                .SetCutForegroundPatternId(solid).SetCutForegroundPatternColor(colour)
                .SetProjectionLineColor(colour).SetSurfaceTransparency(0));
        }
    }

    /// <summary>
    /// Finds the solid fill and ModelGuard's two sets and refuses (returns why) when a set is applied in any view or
    /// template other than the ModelGuard view: changing its elements would recolour someone's own view (SAFE-07, Codex
    /// M2-R01). Checked once per model and session, then cached; a set undone or deleted since is looked up again.
    /// </summary>
    private static string? SetsInUseElsewhere(Document doc, string docKey, ElementId? modelGuardView)
    {
        if (SetIds.TryGetValue(docKey, out var known)
            && (known.Critical == null || doc.GetElement(known.Critical) is SelectionFilterElement)
            && (known.Warning == null || doc.GetElement(known.Warning) is SelectionFilterElement))
            return null;
        ElementId solid = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>()
            .FirstOrDefault(f => f.GetFillPattern().IsSolidFill)?.Id ?? ElementId.InvalidElementId;
        var sets = new FilteredElementCollector(doc).OfClass(typeof(SelectionFilterElement)).Cast<SelectionFilterElement>()
            .Where(f => f.Name == CriticalSet || f.Name == WarningSet).ToList();
        if (sets.Count > 0)
        {
            var setIds = sets.Select(f => f.Id).ToHashSet();
            foreach (View other in new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>())
            {
                if (other.Id == modelGuardView || !other.AreGraphicsOverridesAllowed())
                    continue;
                ElementId? used;
                try { used = other.GetFilters().FirstOrDefault(setIds.Contains); }
                catch (Autodesk.Revit.Exceptions.InvalidOperationException) { continue; }    // a view without filters
                if (used != null)
                    return $"The view \"{other.Name}\" uses ModelGuard's selection filter \"{doc.GetElement(used).Name}\". " +
                           "ModelGuard won't change a filter another view shows; remove it from that view and click again.";
            }
        }
        SetIds[docKey] = (solid, sets.FirstOrDefault(f => f.Name == CriticalSet)?.Id, sets.FirstOrDefault(f => f.Name == WarningSet)?.Id);
        return null;
    }

    /// <summary>
    /// Every model category transparent with grey lines, so the coloured findings stand out. Never half-tone: an
    /// element can't be taken out of a category's half-tone (F1). Skipped when the view already looks like this.
    /// </summary>
    private static void GreyTheRest(Document doc, View3D view)
    {
        var walls = new ElementId(BuiltInCategory.OST_Walls);
        if (view.GetCategoryOverrides(walls).Transparency == Transparency)
            return;
        var grey = new OverrideGraphicSettings().SetSurfaceTransparency(Transparency).SetProjectionLineColor(Grey);
        foreach (Category category in doc.Settings.Categories)
            if (category.CategoryType == CategoryType.Model && view.CanCategoryBeHidden(category.Id))
                view.SetCategoryOverrides(category.Id, grey);
    }
}
