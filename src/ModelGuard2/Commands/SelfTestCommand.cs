using System.Diagnostics;
using System.IO;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Models;
using ModelGuard.Services;
using ModelGuard2.Dashboard;
using ModelGuard2.Services;
using ModelGuard2.UI;

namespace ModelGuard2.Commands;

/// <summary>
/// Gate testing in one click (M2 Task 7): scans through the pane, isolates a few checks, clears, and writes what it
/// measured and read back to Documents\ModelGuard\selftest\&lt;model&gt;-&lt;date&gt;.json, so a Revit test is one log
/// read. Only on the ribbon when %APPDATA%\ModelGuard\selftest.on exists, which also lists the checks to isolate.
/// Never saves; the isolates are ordinary undo steps.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class SelfTestCommand : IExternalCommand
{
    /// <summary>Its existence shows the Self-test button; its text lists the check IDs to isolate.</summary>
    internal static string SwitchFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModelGuard", "selftest.on");

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        UIApplication app = commandData.Application;
        if (app.ActiveUIDocument is not { } uiDoc || App.PaneHost is not { } host)
        {
            TaskDialog.Show("ModelGuard self-test", "Open a Revit project first.");
            return Result.Cancelled;
        }
        Document doc = uiDoc.Document;
        View startView = uiDoc.ActiveView;
        DateTimeOffset at = DateTimeOffset.Now;

        DashboardPane.Show(app);
        var timer = Stopwatch.StartNew();
        bool scanned = host.RunScan(app);
        double scanSeconds = timer.Elapsed.TotalSeconds;
        if (!scanned || host.LatestScan is not { } scan)
        {
            TaskDialog.Show("ModelGuard self-test", "The scan failed; see the pane's status line.");
            return Result.Failed;
        }

        // The user's own views: the default 3D view and the view that was active, read before and after.
        List<View> watched = new FilteredElementCollector(doc).OfClass(typeof(View3D)).Cast<View3D>()
            .Where(v => !v.IsTemplate && v.Name.StartsWith("{3D", StringComparison.Ordinal)).Cast<View>().Take(1).ToList();
        if (startView.Name != IsolationView.ViewName && watched.All(v => v.Id != startView.Id))
            watched.Add(startView);
        Dictionary<ElementId, string> before = watched.ToDictionary(v => v.Id, Fingerprint);

        string? switchText = File.Exists(SwitchFile) ? File.ReadAllText(SwitchFile) : null;
        var isolates = new List<SelfTestIsolate>();
        foreach (string checkId in SelfTestReport.ChecksFrom(switchText))
            isolates.Add(IsolateOne(app, host, scan, checkId));

        // Two batch measurements, both of which roll their changes back, so the model is left as it was.
        SelfTestFixBatch fixBatch = MeasureFixBatch(doc, scan, host);
        SelfTestBatchTiming fixBatchTiming = MeasureBatchTiming(doc, scan, host);

        IsolationView.Clear(app);
        IReadOnlyList<string> left = IsolationView.Leftovers(doc);
        var changes = new List<string>();
        foreach (View view in watched)
        {
            string after = doc.GetElement(view.Id) is View still ? Fingerprint(still) : "(view deleted)";
            if (after != before[view.Id])
                changes.Add($"{view.Name}: {after} (was {before[view.Id]})");
        }
        try { uiDoc.ActiveView = startView; }
        catch (Autodesk.Revit.Exceptions.ApplicationException) { }    // the user's view can't be reopened; nothing changed in it

        Dictionary<string, int> perCheck = scan.Issues.GroupBy(i => i.CheckId).ToDictionary(g => g.Key, g => g.Count());
        var report = new SelfTestReport(doc.Title, at, scanSeconds, host.LatestScore, scan.Issues.Count, perCheck, isolates, changes, left,
            fixBatch, fixBatchTiming);
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ModelGuard", "selftest");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, SelfTestReport.FileName(doc.Title, at));
        File.WriteAllText(path, report.ToJson());

        var text = new StringBuilder();
        foreach (SelfTestLine line in report.Lines())
            text.AppendLine($"{(line.Pass ? "PASS" : "FAIL")}  {line.Name}: {line.Detail}");
        new TaskDialog("ModelGuard self-test")
        {
            MainInstruction = report.Passed ? "All checks passed" : "Some checks failed",
            MainContent = text.ToString(),
            FooterText = path
        }.Show();
        return Result.Succeeded;
    }

    private static SelfTestIsolate IsolateOne(UIApplication app, DashboardHost host, ScanResult scan, string checkId)
    {
        List<ModelIssue> issues = scan.Issues.Where(i => i.CheckId == checkId && !i.IsCategoryIssue).ToList();
        if (issues.Count == 0)
            return new SelfTestIsolate(checkId, 0, 0, false, 0, 0, Array.Empty<string>(), null);
        try
        {
            var timer = Stopwatch.StartNew();
            IsolationView.Outcome outcome = IsolationView.Measure(app, host.ScannedDocKey, issues, host.SeverityOf, checkId, new List<(long Id, string UniqueId)>());
            app.ActiveUIDocument.RefreshActiveView();     // the total includes Revit drawing the result
            double total = timer.Elapsed.TotalSeconds;
            return new SelfTestIsolate(checkId, outcome.Targets, outcome.Skipped, outcome.Selected, outcome.OwnWorkSeconds, total,
                IsolationView.Describe(app.ActiveUIDocument.Document), outcome.Targets == 0 ? outcome.Status : null);
        }
        catch (Exception ex)
        {
            return new SelfTestIsolate(checkId, 0, 0, false, 0, 0, Array.Empty<string>(), ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>
    /// The first batch measurement (plan decision D11): a real batch of 48 rows, of which two are unticked and one is
    /// made stale before the preview, approved through the real gate and then rolled back. The planted row must be
    /// skipped and left alone; the other rows must be written, read back, and then put back.
    /// </summary>
    private static SelfTestFixBatch MeasureFixBatch(Document doc, ScanResult scan, DashboardHost host)
    {
        const string checkId = "CL-02";
        const int wanted = 48;
        var timer = Stopwatch.StartNew();
        try
        {
            List<ModelIssue> issues = scan.Issues.Where(i => i.CheckId == checkId).ToList();
            IReadOnlyList<FixCandidate> candidates = FixCandidates.Read(doc, issues);
            IFixProvider? provider = FixProviders.For(checkId);
            if (provider == null)
                return Failed(checkId, wanted, timer, "ModelGuard has no fix provider for CL-02.");

            BatchPlan plan = provider.Plan(candidates, FixSettingsFor(host));
            IReadOnlyList<ProposedChange> taken = plan.Ticked.Take(wanted).ToList();
            if (taken.Count < wanted)
                return Failed(checkId, taken.Count, timer,
                    $"only {taken.Count} ticked CL-02 rows to work with ({wanted} needed).");

            // Two rows are unticked, so the measurement can show that an unticked row is never written.
            ProposedChange untickedA = taken[3];
            ProposedChange untickedB = taken[40];
            // One row is made stale: its previewed old value no longer matches the model, so the executor must
            // skip it and leave the element alone.
            ProposedChange stale = taken[10];
            string realOldValue = stale.OldValue;

            List<ProposedChange> planted = taken.Select((row, index) => index switch
            {
                3 or 40 => row with { Selected = false },
                10 => row with { OldValue = "(self-test stale)" },
                _ => row
            }).ToList();
            BatchPlan stalePlan = plan with { Changes = planted };
            IReadOnlyList<ProposedChange> submitted = stalePlan.Ticked;

            var gate = new ApprovalGate();
            string token = gate.Open(stalePlan, candidates, provider, host.ScannedDocKey, host.LatestScanId);
            var request = new PreviewRequest("apply", token,
                submitted.Select(row => new RowChoice(row.Row, row.NewValue)).ToList(), false);
            Approval approval = gate.Approve(token, host.ScannedDocKey, host.LatestScanId, request);
            if (!approval.Ok || approval.Approved == null)
                return Failed(checkId, wanted, timer, approval.Problem);

            int readBackOk = 0, untickedUnchanged = 0;
            bool staleUnchanged = false;
            BatchResult result = BatchExecutor.Execute(doc, approval.Approved, d =>
            {
                // Inside the group, after the last row: read every value back.
                foreach (ProposedChange row in approval.Approved.Plan.Changes)
                {
                    if (TryRead(d, row, out string now) && now == row.NewValue)
                        readBackOk++;
                }
                foreach (ProposedChange row in new[] { untickedA, untickedB })
                {
                    if (TryRead(d, row, out string now) && now == row.OldValue)
                        untickedUnchanged++;
                }
                // The planted row must still hold its real value: it was skipped, so nothing was written to it.
                staleUnchanged = TryRead(d, stale, out string staleNow) && staleNow == realOldValue;
            });
            double seconds = timer.Elapsed.TotalSeconds;

            // The planted row's own outcome, by row number: another row being skipped must not count for it.
            BatchRowResult? staleResult = result.Rows.FirstOrDefault(r => r.Row == stale.Row);

            // After the rollback the applied rows must hold their old values again.
            int restoredOk = 0;
            foreach (ProposedChange row in approval.Approved.Plan.Changes)
            {
                if (staleResult != null && row.Row == stale.Row)
                    continue;
                if (TryRead(doc, row, out string now) && now == row.OldValue)
                    restoredOk++;
            }

            return new(checkId, wanted, submitted.Count, 1, result.Applied,
                result.Rows.Count(r => r.Outcome == RowOutcome.Skipped),
                result.Rows.Count(r => r.Outcome == RowOutcome.Error),
                readBackOk, untickedUnchanged, 2, restoredOk,
                staleResult?.Outcome.ToString() ?? "", staleUnchanged, result.RolledBack, seconds, null);
        }
        catch (Exception ex)
        {
            return Failed(checkId, wanted, timer, ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>
    /// The second batch measurement: every ticked CL-02 row, approved through the gate and then rolled back. It
    /// measures what a full batch costs, because one Transaction per row is the plan's cost (review focus 3).
    /// </summary>
    private static SelfTestBatchTiming MeasureBatchTiming(Document doc, ScanResult scan, DashboardHost host)
    {
        const string checkId = "CL-02";
        var timer = Stopwatch.StartNew();
        try
        {
            List<ModelIssue> issues = scan.Issues.Where(i => i.CheckId == checkId).ToList();
            IReadOnlyList<FixCandidate> candidates = FixCandidates.Read(doc, issues);
            IFixProvider? provider = FixProviders.For(checkId);
            if (provider == null)
                return new(checkId, 0, 0, 0, 0, false, timer.Elapsed.TotalSeconds, "ModelGuard has no fix provider for CL-02.");

            BatchPlan plan = provider.Plan(candidates, FixSettingsFor(host));
            IReadOnlyList<ProposedChange> ticked = plan.Ticked;
            if (ticked.Count == 0)
                return new(checkId, 0, 0, 0, 0, false, timer.Elapsed.TotalSeconds, "there are no ticked CL-02 rows.");

            var gate = new ApprovalGate();
            string token = gate.Open(plan, candidates, provider, host.ScannedDocKey, host.LatestScanId);
            var request = new PreviewRequest("apply", token,
                ticked.Select(row => new RowChoice(row.Row, row.NewValue)).ToList(), false);
            Approval approval = gate.Approve(token, host.ScannedDocKey, host.LatestScanId, request);
            if (!approval.Ok || approval.Approved == null)
                return new(checkId, ticked.Count, 0, 0, 0, false, timer.Elapsed.TotalSeconds, approval.Problem);

            BatchResult result = BatchExecutor.Execute(doc, approval.Approved, _ => { });
            return new(checkId, ticked.Count, result.Applied,
                result.Rows.Count(r => r.Outcome == RowOutcome.Skipped),
                result.Rows.Count(r => r.Outcome == RowOutcome.Error),
                result.RolledBack, timer.Elapsed.TotalSeconds, null);
        }
        catch (Exception ex)
        {
            return new(checkId, 0, 0, 0, 0, false, timer.Elapsed.TotalSeconds, ex.GetType().Name + ": " + ex.Message);
        }
    }

    /// <summary>A failed fix-batch measurement: nothing was measured, and the reason says why.</summary>
    private static SelfTestFixBatch Failed(string checkId, int planned, Stopwatch timer, string problem) =>
        new(checkId, planned, 0, 0, 0, 0, 0, 0, 0, 0, 0, "", false, false, timer.Elapsed.TotalSeconds, problem);

    /// <summary>The settings the last scan used: a fix proposes values with these, never with freshly loaded ones.</summary>
    private static FixSettings FixSettingsFor(DashboardHost host)
    {
        ValidationSettings settings = host.LastSettings ?? new ValidationSettings();
        return new(settings.Mmi.Enabled ? settings.Mmi.TargetLevel : "", settings.DoorFireRating);
    }

    /// <summary>Reads the value a row's target holds right now, as the page would show it.</summary>
    private static bool TryRead(Document doc, ProposedChange row, out string value)
    {
        value = "";
        Element? target = doc.GetElement(new ElementId(row.TargetId));
        Parameter? p = target?.Parameters.Cast<Parameter>().FirstOrDefault(x => x.Id.Value == row.ParameterId);
        if (p == null)
            return false;
        value = ParameterReader.Display(p);
        return true;
    }

    /// <summary>What isolation could change in a view: its section box, filters and category graphics.</summary>
    private static string Fingerprint(View view)
    {
        var parts = new List<string>();
        if (view is View3D v3)
            parts.Add(v3.IsSectionBoxActive ? $"section box {Point(v3.GetSectionBox().Min)}–{Point(v3.GetSectionBox().Max)}" : "no section box");
        parts.Add("filters " + string.Join(",", view.GetFilters().Select(f => $"{f.Value}{(view.GetFilterVisibility(f) ? "" : " hidden")}{Graphics(view.GetFilterOverrides(f))}")));
        int overridden = 0;
        var hash = new StringBuilder();
        foreach (Category category in view.Document.Settings.Categories)
        {
            if (category.CategoryType != CategoryType.Model || !view.CanCategoryBeHidden(category.Id))
                continue;
            string g = Graphics(view.GetCategoryOverrides(category.Id));
            if (g.Length == 0)
                continue;
            overridden++;
            hash.Append(category.Id.Value).Append(g);
        }
        parts.Add($"{overridden} categories overridden ({hash.ToString().GetHashCode():X8})");
        return string.Join("; ", parts);
    }

    private static string Graphics(OverrideGraphicSettings o)
    {
        var s = new StringBuilder();
        if (o.Transparency != 0) s.Append(" t").Append(o.Transparency);
        if (o.Halftone) s.Append(" half");
        if (o.ProjectionLineColor.IsValid) s.Append(" line").Append(Rgb(o.ProjectionLineColor));
        if (o.SurfaceForegroundPatternColor.IsValid) s.Append(" fill").Append(Rgb(o.SurfaceForegroundPatternColor));
        return s.ToString();
    }

    private static string Rgb(Color c) => $"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}";

    private static string Point(XYZ p) => FormattableString.Invariant($"({p.X:0.##},{p.Y:0.##},{p.Z:0.##})");
}
