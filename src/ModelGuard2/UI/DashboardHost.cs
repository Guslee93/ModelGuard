using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ModelGuard.Models;
using ModelGuard.Services;
using ModelGuard.UI;
using ModelGuard2.Dashboard;
using ModelGuard2.Services;

namespace ModelGuard2.UI;

/// <summary>
/// Everything between the dashboard page and Revit: scanning, select, fix, export, settings, and the messages both ways.
/// The dockable pane attaches its page to the host; the page only draws and asks, the host does the work. Like ModelGuard 1.0, it never calls the Revit API from a click: requests go through RevitDispatcher.
/// A page can be attached again at any time (Revit can rebuild the pane's browser, spike S1): the host then resends
/// the latest data and status once that page says it is ready.
/// </summary>
public sealed class DashboardHost
{
    private const int MaxIdsListed = 10;

    private readonly RevitDispatcher _revit;
    private readonly Dispatcher _ui;
    private readonly Func<Window?> _owner;
    private CoreWebView2? _page;
    private string _scannedDocKey = "";
    private ScanResult? _scan;
    private string _scannedTitle = "";
    private string _scannedPath = "";
    private DateTime _scannedAt;
    /// <summary>Counts scans, so a request about an issue from an older list is refused instead of hitting the wrong row.</summary>
    private int _scanId;
    /// <summary>The latest scan as JSON, sent again whenever a (new) page says it is ready.</summary>
    private string? _latestData;
    /// <summary>The last status line, shown again on a page that attaches later.</summary>
    private string? _latestStatus;
    /// <summary>The last "stale" message (banner on or off), shown again on a page that attaches later.</summary>
    private string? _latestStale;
    /// <summary>The scan's severities (the ruleset can make a check critical or a warning), for isolation colours.</summary>
    private Func<string, Severity> _severityOf = _ => Severity.Warning;
    /// <summary>The elements of the last isolate, Critical first, and which one "click again" zoomed to last.</summary>
    private readonly List<(long Id, string UniqueId)> _isolated = new();
    private int _isolatedAt = -1;
    private bool _pageReady;
    /// <summary>The ribbon's Export button was clicked before there was a list to export; export once there is.</summary>
    private bool _exportRequested;
    private SettingsWindow? _settingsWindow;
    /// <summary>Keeps scanning with the last valid settings while a settings file is being edited.</summary>
    private readonly SettingsGuard _settingsGuard = new();
    /// <summary>The plans that are on show. One gate for the whole host, so a token names exactly one plan.</summary>
    private readonly ApprovalGate _approvals = new();
    /// <summary>The last scan's checks as tallies, so a batch can report what the rescan changed.</summary>
    private IReadOnlyList<CheckTally> _lastTallies = Array.Empty<CheckTally>();
    /// <summary>The settings the last scan used. A fix proposes values with these, never with freshly loaded ones.</summary>
    private ValidationSettings? _lastSettings;

    /// <param name="ui">The dispatcher of the thread that owns the page's WebView2.</param>
    /// <param name="owner">Owner for the Save dialog and the settings window; null for the pane (Revit's main window is used).</param>
    public DashboardHost(RevitDispatcher revit, Dispatcher ui, Func<Window?> owner)
    {
        _revit = revit;
        _ui = ui;
        _owner = owner;
    }

    /// <summary>The document key of the last scan ("" before the first).</summary>
    public string ScannedDocKey => _scannedDocKey;

    /// <summary>The last scan, its health score and severities, for the self-test (null before the first scan).</summary>
    internal ScanResult? LatestScan => _scan;
    internal int? LatestScore { get; private set; }
    internal Func<string, Severity> SeverityOf => _severityOf;
    /// <summary>The settings the last scan used, so the self-test proposes values with the same ones.</summary>
    internal ValidationSettings? LastSettings => _lastSettings;
    /// <summary>The number of the last scan, so a plan can be bound to it.</summary>
    internal int LatestScanId => _scanId;

    /// <summary>Raised on the UI thread after a scan has been sent to the page.</summary>
    public event Action? ScanCompleted;

    /// <summary>
    /// Starts WebView2 in the given control with ModelGuard's profile and settings and loads the embedded page.
    /// The page is compiled into the DLL, so there is no loose HTML file to lose or edit by mistake.
    /// </summary>
    public static async Task<CoreWebView2> StartPageAsync(WebView2 browser)
    {
        // WebView2 needs a folder it can write to; by default it would pick one next to Revit.exe in Program Files.
        string dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModelGuard", "WebView2");
        CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, dataFolder);
        await browser.EnsureCoreWebView2Async(env);
        CoreWebView2Settings settings = browser.CoreWebView2.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.IsStatusBarEnabled = false;
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ModelGuard2.dashboard.html")
                              ?? throw new InvalidOperationException("The dashboard page is missing from ModelGuard2.dll.");
        using var reader = new StreamReader(stream);
        browser.CoreWebView2.NavigateToString(reader.ReadToEnd());
        return browser.CoreWebView2;
    }

    /// <summary>Talks to this page from now on. Call on the UI thread, before the page can send "ready".</summary>
    public void Attach(CoreWebView2 page)
    {
        if (_page != null)
            _page.WebMessageReceived -= OnPageMessage;
        _page = page;
        _pageReady = false;
        page.WebMessageReceived += OnPageMessage;
    }

    /// <summary>Stops talking to this page (its control is being disposed).</summary>
    public void Detach(CoreWebView2? page)
    {
        if (page == null || !ReferenceEquals(page, _page))
            return;
        try { page.WebMessageReceived -= OnPageMessage; }
        catch (InvalidOperationException) { }    // already disposed
        _page = null;
        _pageReady = false;
    }

    /// <summary>Scans the active document and sends the result to the page. Call only from a Revit API context.</summary>
    /// <param name="priorStatus">Message to keep visible (e.g. a fix result) whether or not the scan succeeds.</param>
    /// <returns>False if the scan could not run; the page then still shows the previous results.</returns>
    public bool RunScan(UIApplication app, string? priorStatus = null)
    {
        string prefix = priorStatus == null ? "" : priorStatus + "  ";
        UIDocument? uiDoc = app.ActiveUIDocument;
        if (uiDoc == null)
        {
            SendStatus(prefix + "No model is open.", "bad");
            SendBusy(false);
            return false;
        }

        Document doc = uiDoc.Document;
        if (priorStatus == null)
            SendStatus("Scanning the model…", "busy");     // the page shows it once Revit is free, or when it loads
        ScanResult scan;
        GuardedSettings guarded;
        LoadedSettings settings;
        Dictionary<long, FloorInfo> floors;
        var timer = Stopwatch.StartNew();
        try
        {
            guarded = _settingsGuard.Load(BepActions.SettingsModelPath(doc), ValidationSettings.Load);
            settings = guarded.Settings;
            scan = new ModelScanner(settings.Settings, Path.GetDirectoryName(settings.ExpectedProjectPath)).Scan(doc);
            floors = FloorLookup.ForIssues(doc, scan.Issues);
        }
        catch (Exception ex)
        {
            SendStatus(prefix + (priorStatus == null ? "" : "Rescan failed, so the dashboard is out of date. ") + ex.Message, "bad");
            SendBusy(false);
            return false;
        }
        timer.Stop();

        DateTimeOffset now = DateTimeOffset.Now;
        string docKey = ElementSelector.DocumentKey(doc);
        string historyPath = ScanHistory.PathFor(doc.Title, docKey);
        string? mmiTarget = settings.Settings.Mmi.Enabled ? settings.Settings.Mmi.TargetLevel : null;
        RulesetSettings ruleset = settings.Settings.Ruleset;
        DashboardModel model = DashboardData.Build(new DashboardInput(scan, doc.Title, now, timer.Elapsed.TotalSeconds,
            floors, ScanHistory.Load(historyPath), mmiTarget, ruleset));
        List<HistoryEntry> history = ScanHistory.Append(historyPath, DashboardData.HistoryEntryFor(model, now));
        // Build again with this scan in the history, so the trend ends at the numbers shown above it.
        model = DashboardData.Build(new DashboardInput(scan, doc.Title, now, timer.Elapsed.TotalSeconds, floors, history, mmiTarget, ruleset));

        _scannedDocKey = docKey;
        _scan = scan;
        _scannedTitle = doc.Title;
        _scannedPath = doc.PathName;
        _scannedAt = now.LocalDateTime;
        _severityOf = ruleset.SeverityOf;
        LatestScore = model.Score.Score;
        _scanId++;
        // A new scan makes every plan on show stale, so their tokens die (plan decision D2).
        _approvals.CloseAll();
        _lastTallies = model.Checks.Select(row => new CheckTally(row.Id, row.InScope, row.Open)).ToList();
        _lastSettings = settings.Settings;
        _ui.Invoke(ForgetIsolated);     // "click again" must never step through another scan's (or model's) elements
        SendData(DashboardData.ToJson(model));
        SendStale(null);     // the scanned model is the active one
        if (guarded.Problem != null)
            // Stays on screen until the next status: the user must see that the file they edited was not used.
            SendStatus(prefix + "Settings problem: " + guarded.Problem + (guarded.UsingLastValid
                ? " Scanned with the last valid settings until it is fixed."
                : " Scanned with every check at its default until it is fixed."), "bad");
        else
            SendStatus(priorStatus == null
                ? $"Scanned in {timer.Elapsed.TotalSeconds:0.0} s. {settings.Describe()}"
                : prefix + "Model rescanned.", "ok");
        _ui.Invoke(() => ScanCompleted?.Invoke());
        return true;
    }

    /// <summary>
    /// A view of this document became active. The page shows a banner while it isn't the scanned model ("This
    /// dashboard shows X. Scan Y") instead of rescanning by itself: a large model takes about a minute. Select, fix
    /// and isolate are refused on the wrong model by their own document checks either way.
    /// </summary>
    public void ActiveDocumentChanged(Document doc)
    {
        if (_scannedDocKey.Length == 0)
            return;     // nothing scanned yet: the first scan is of whatever is active
        bool other = ElementSelector.DocumentKey(doc) != _scannedDocKey;
        if (other)
            // The scanned model is no longer the active one, so a plan on show is stale: its token dies.
            _approvals.CloseAll();
        SendStale(other ? doc.Title : null);
    }

    /// <summary>The pane was hidden: the ModelGuard view loses its colours with the dashboard (SAFE-07).</summary>
    /// Revit also reports the pane hidden while the user docks or floats it, so this checks again, once Revit runs the
    /// request, that the pane really is closed (M2 gate: docking cleared the isolation).
    public void PaneHidden() => _revit.Run(app =>
    {
        if (app.GetDockablePane(DashboardPane.Id).IsShown())
            return;
        _ui.Invoke(ForgetIsolated);
        IsolationView.Clear(app);
    });

    /// <summary>Drops the "click again" list and tells the page that the next row click isolates afresh.</summary>
    private void ForgetIsolated()
    {
        _isolated.Clear();
        _isolatedAt = -1;
        PostIsolated(false);
    }

    private void PostIsolated(bool ok)
    {
        if (_pageReady)
            Post(JsonSerializer.Serialize(new { type = "isolated", ok }));
    }

    // ---- messages from the page

    private void OnPageMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        PageRequest request;
        try
        {
            request = PageRequest.Parse(e.WebMessageAsJson);
        }
        catch (JsonException)
        {
            return;
        }

        switch (request.Command)
        {
            case "ready":
                _pageReady = true;
                if (_latestData != null)
                    Post(_latestData);
                if (_latestStatus != null)
                    Post(_latestStatus);
                if (_latestStale != null)
                    Post(_latestStale);
                RunRequestedExport();
                break;
            case "scan":
                _revit.Run(app => Guarded(() => RunScan(app)));
                break;
            case "settings":
                OpenSettings();
                break;
            case "export":
                Export(request);
                break;
            case "select":
                if (IssueFor(request) is { } toSelect)
                    Select(toSelect);
                break;
            case "fix":
                if (IssueFor(request) is { } toFix)
                    Fix(toFix, request.Value);
                else
                    SendBusy(false);
                break;
            case "fix-batch":
                // The pane asks for a batch; the page never sends "apply", so there is no case for it here.
                FixBatch(request);
                break;
            case "isolate":
                Isolate(request);
                break;
            case "isolate-next":
                IsolateNext(request);
                break;
        }
    }

    /// <summary>Isolates the issues the page picked (a check's row, or one issue) in the ModelGuard view.</summary>
    private void Isolate(PageRequest request)
    {
        if (_scan == null || request.Scan != _scanId)
        {
            SendStatus("The list changed since you picked that. Pick it again.", "bad");
            return;
        }
        List<ModelIssue> issues = request.Keys.Where(k => k >= 0 && k < _scan.Issues.Count).Distinct().Select(k => _scan.Issues[k]).ToList();
        if (issues.Count == 0)
        {
            SendStatus("Nothing to isolate: no issue in the model was picked.", "");
            return;
        }
        string docKey = _scannedDocKey, label = request.Filter.Length > 0 ? request.Filter : "the picked issues";
        Func<string, Severity> severityOf = _severityOf;
        // Said before Revit starts: the page can't redraw while Revit works, and the first time can take minutes.
        SendStatus(IsolationView.IsKnown(docKey)
            ? $"Isolating {label}…"
            : $"Isolating {label}… The first time in a model creates the ModelGuard view, which can take a few minutes on a large model.", "busy");
        _isolated.Clear();
        _isolatedAt = -1;
        _revit.Run(app => Guarded(() =>
        {
            var targets = new List<(long Id, string UniqueId)>();
            string status = IsolationView.Isolate(app, docKey, issues, severityOf, label, targets);
            _ui.Invoke(() => { _isolated.AddRange(targets); _isolatedAt = -1; PostIsolated(targets.Count > 0); });
            SendStatus(status, targets.Count > 0 ? "ok" : "bad");
        }));
    }

    /// <summary>The same row clicked again: zoom to the next of the isolated elements.</summary>
    private void IsolateNext(PageRequest request)
    {
        if (_scan == null || request.Scan != _scanId || _isolated.Count == 0)
        {
            PostIsolated(false);
            SendStatus("Nothing is isolated from this list. Click a check first.", "");
            return;
        }
        _isolatedAt = IsolationPlanner.Next(_isolatedAt, _isolated.Count);
        (long elementId, string uniqueId) = _isolated[_isolatedAt];
        string docKey = _scannedDocKey, place = $" ({_isolatedAt + 1} of {_isolated.Count})";
        _revit.Run(app => Guarded(() => SendStatus(IsolationView.ZoomTo(app, docKey, elementId, uniqueId) + place, "")));
    }

    /// <summary>The issue a request is about, or null (with a message) if the page was showing an older scan.</summary>
    private ModelIssue? IssueFor(PageRequest request)
    {
        if (_scan == null || request.Scan != _scanId || request.Key < 0 || request.Key >= _scan.Issues.Count)
        {
            SendStatus("The list changed since you picked that issue. Pick it again.", "bad");
            return null;
        }
        return _scan.Issues[request.Key];
    }

    private void Select(ModelIssue issue)
    {
        string docKey = _scannedDocKey;
        _revit.Run(app => SendStatus(ElementSelector.Select(app, issue, docKey), ""));
    }

    private void Fix(ModelIssue issue, string input)
    {
        string docKey = _scannedDocKey;
        _revit.Run(app => Guarded(() =>
        {
            UIDocument? uiDoc = app.ActiveUIDocument;
            if (uiDoc == null || ElementSelector.DocumentKey(uiDoc.Document) != docKey)
            {
                SendStatus("The active model is not the one that was scanned. Switch back to it or click Scan again.", "bad");
                SendBusy(false);
                return;
            }

            Document doc = uiDoc.Document;
            FixPlan plan;
            try
            {
                plan = ParameterFixer.Prepare(doc, issue, input);
            }
            catch (FixException ex)
            {
                SendStatus(ex.Message, "bad");
                SendBusy(false);
                return;
            }

            if (!Confirm(issue, plan))
            {
                SendStatus("Cancelled. Nothing was changed.", "");
                SendBusy(false);
                return;
            }

            FixResult result = ParameterFixer.Apply(doc, plan);
            if (result.Success)
                RunScan(app, result.Message);
            else
            {
                SendStatus(result.Message, "bad");
                SendBusy(false);
            }
        }));
    }

    /// <summary>
    /// Runs work the page is waiting on (it shows busy). An unexpected error is shown on the page and clears busy,
    /// instead of leaving Scan and Fix disabled. A fix already applied stays applied: Ctrl+Z undoes it in Revit.
    /// </summary>
    private void Guarded(Action work)
    {
        try
        {
            work();
        }
        catch (Exception ex)
        {
            SendStatus("Something went wrong: " + ex.Message + " Scan again to see the model's current state.", "bad");
            SendBusy(false);
        }
    }

    /// <summary>
    /// The pane asked to fix a check. Everything happens inside one Revit API call: read the facts, build the plan,
    /// show the preview modally, and — only if the user approved — write the ticked rows as one undo step, rescan
    /// and tell the page what changed (plan decision D1).
    /// </summary>
    private void FixBatch(PageRequest request)
    {
        if (_scan == null || request.Scan != _scanId)
        {
            SendStatus("The list changed since you picked that. Pick it again.", "bad");
            return;
        }

        IFixProvider? provider = FixProviders.For(request.Check);
        List<ModelIssue> issues = request.Keys
            .Where(k => k >= 0 && k < _scan.Issues.Count)
            .Distinct()
            .Select(k => _scan.Issues[k])
            .Where(issue => issue.CheckId == request.Check)
            .ToList();
        if (provider == null || issues.Count == 0)
        {
            SendStatus($"Nothing to fix for {request.Check}.", "");
            return;
        }

        // One snapshot. Everything below uses these and never the fields again, so a scan that runs while the
        // preview is open cannot change what this batch is about.
        int scanId = _scanId;
        string docKey = _scannedDocKey;
        IReadOnlyList<CheckTally> before = _lastTallies;
        int? scoreBefore = LatestScore;
        ValidationSettings? settings = _lastSettings;
        if (settings == null)
        {
            SendStatus($"Nothing to fix for {request.Check}.", "");
            return;
        }

        _revit.Run(app => Guarded(() =>
        {
            // The queued-scan check, first thing in this call (review M3-006): RevitDispatcher runs queued work in
            // order, so a scan the user asked for before this fix may already have run. A token must never be
            // opened for the issues of an older scan.
            if (_scanId != scanId || _scannedDocKey != docKey)
            {
                SendStatus("The list changed since you picked that. Pick it again.", "bad");
                return;
            }

            // The document instance is read once and used for every step below, so the model that was previewed is
            // the model that is written (review M3-002).
            Document? doc = app.ActiveUIDocument?.Document;
            if (doc == null || ElementSelector.DocumentKey(doc) != docKey)
            {
                SendStatus("The active model is not the one that was scanned. Switch back to it or click Scan again.", "bad");
                return;
            }

            // The facts, read from the scanned document, and the plan built from them. The provider that built the
            // plan is the one that validates it later (the note from M3.1).
            IReadOnlyList<FixCandidate> candidates = FixCandidates.Read(doc, issues);
            string mmiTarget = settings.Mmi.Enabled ? settings.Mmi.TargetLevel : "";
            BatchPlan plan = provider.Plan(candidates, new FixSettings(mmiTarget, settings.DoorFireRating));
            if (plan.Changes.Count == 0)
            {
                string first = plan.Skipped.Count > 0 ? $" (first: {plan.Skipped[0].Reason})" : "";
                SendStatus($"Nothing to fix for {request.Check}: {plan.Skipped.Count} finding(s) were skipped{first}.", "bad");
                return;
            }

            // The preview, modally: Revit is blocked while it is open.
            string token = _approvals.Open(plan, candidates, provider, docKey, scanId);
            ApprovedBatch? approved = PreviewWindow.Show(app, _approvals, plan, token, docKey, scanId);
            if (approved == null)
            {
                SendStatus("Cancelled. Nothing was changed.", "");
                return;
            }

            // The document must still be the one that was previewed.
            if (!doc.IsValidObject || app.ActiveUIDocument?.Document is not { } current || !current.Equals(doc))
            {
                SendStatus("The model changed; nothing was written.", "bad");
                return;
            }

            // Write it, then rescan and say what changed.
            BatchResult result = BatchExecutor.Execute(doc, approved);
            ScanDeltaResult delta = new(Array.Empty<CheckDelta>(), scoreBefore, scoreBefore);
            if (result.Applied > 0)
            {
                RunScan(app, result.Banner);
                delta = ScanDelta.Compare(before, _lastTallies, scoreBefore, LatestScore);
            }
            _ui.Invoke(() => Post(BatchMessage.Build(result, delta, DateTimeOffset.Now)));
        }));
    }

    /// <summary>Explicit confirmation, shown in Revit before any change. Defaults to No. Same dialog as 1.0.</summary>
    private static bool Confirm(ModelIssue issue, FixPlan plan)
    {
        string scope = plan.IsTypeParameter
            ? $"TYPE parameter on '{plan.TargetName}'"
            : "instance parameter (this element only)";

        var dialog = new TaskDialog("ModelGuard 2.0")
        {
            MainInstruction = "Apply this change?",
            MainContent =
                $"Element:  {issue.ElementName} [{issue.ElementId}]\n" +
                $"Parameter:  {plan.ParameterName} ({plan.StorageType}, {scope})\n" +
                $"Current value:  {plan.OldValue}\n" +
                $"New value:  {plan.NewValueText}",
            CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No,
            DefaultButton = TaskDialogResult.No,
            FooterText = "Applied in one transaction. Undo with Ctrl+Z."
        };

        if (plan.IsTypeParameter)
        {
            IEnumerable<long> shown = plan.AffectedElementIds.Take(MaxIdsListed);
            string more = plan.AffectedElementIds.Count > MaxIdsListed ? $" and {plan.AffectedElementIds.Count - MaxIdsListed} more" : "";
            dialog.MainContent +=
                $"\n\nThis changes the type, so it affects {plan.AffectedElementIds.Count} element(s) of type '{plan.TargetName}':\n" +
                string.Join(", ", shown) + more;
        }

        return dialog.Show() == TaskDialogResult.Yes;
    }

    /// <summary>Saves the issues the page lists (its rule filter, group and search applied) as CSV. No Revit API call.</summary>
    private void Export(PageRequest request)
    {
        if (_scan == null || request.Scan != _scanId)
        {
            SendStatus("Nothing to export from this list. Scan again first.", "bad");
            return;
        }
        List<ModelIssue> issues = request.Keys.Where(k => k >= 0 && k < _scan.Issues.Count).Select(k => _scan.Issues[k]).ToList();
        if (issues.Count == 0)
        {
            SendStatus("No issues in the list to export.", "");
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export ModelGuard issues",
            Filter = "CSV file (*.csv)|*.csv",
            FileName = IssueCsvExporter.SuggestedFileName(_scannedTitle, _scannedAt),
            AddExtension = true,
            OverwritePrompt = true
        };
        if ((_owner() is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog()) != true)
            return;

        string filter = request.Filter.Length == 0 ? IssueFilter.AllRules : request.Filter;
        var context = new ExportContext(_scannedTitle, _scannedPath, _scannedAt, _scan.ScopeSummary, filter);
        try
        {
            IssueCsvExporter.Write(dialog.FileName, issues, context, IssueCsvExporter.DefaultDelimiter);
            SendStatus($"Exported {issues.Count} issue(s) to {dialog.FileName}", "ok");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SendStatus($"Export failed: {ex.Message}", "bad");
        }
    }

    /// <summary>
    /// The ribbon's Export button. The page knows which issues it lists (rule filter, group, search), so it is asked
    /// to export, exactly as if its own Export CSV button were clicked. Waits for the first scan if there is none yet.
    /// </summary>
    public void RequestExport()
    {
        _exportRequested = true;
        RunRequestedExport();
    }

    private void RunRequestedExport()
    {
        if (!_exportRequested || !_pageReady || _scan == null)
            return;
        _exportRequested = false;
        Post(JsonSerializer.Serialize(new { type = "run", cmd = "export" }));
    }

    /// <summary>ModelGuard 1.0's settings window. Saving there rescans, so the dashboard updates.</summary>
    public void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }

        // The model path (central model for workshared) needs the Revit API, so load in Revit's context.
        _revit.Run(app =>
        {
            LoadedSettings? loaded = null;
            string? error = null, docKey = null;
            try
            {
                if (app.ActiveUIDocument?.Document is { } doc)
                {
                    loaded = ValidationSettings.Load(BepActions.SettingsModelPath(doc));
                    docKey = ElementSelector.DocumentKey(doc);
                }
                else
                    error = "No model is open.";
            }
            catch (Exception ex) { error = ex.Message; }
            IntPtr revitWindow = app.MainWindowHandle;

            _ui.Invoke(() =>
            {
                if (loaded == null)
                {
                    SendStatus(error!, "bad");
                    return;
                }
                _settingsWindow = new SettingsWindow(loaded, docKey!, _revit, message => _revit.Run(a => RunScan(a, message)));
                if (_owner() is { } owner)
                    _settingsWindow.Owner = owner;
                else
                    new WindowInteropHelper(_settingsWindow) { Owner = revitWindow };
                _settingsWindow.Closed += (_, _) => _settingsWindow = null;
                _settingsWindow.Show();
            });
        });
    }

    // ---- messages to the page (WebView2 must be called on its own thread)

    private void SendData(string modelJson)
    {
        string message = $"{{\"type\":\"data\",\"scan\":{_scanId},\"data\":{modelJson}}}";
        _ui.Invoke(() =>
        {
            _latestData = message;
            if (_pageReady)
                Post(message);
            RunRequestedExport();
        });
    }

    private void SendStatus(string text, string kind) => _ui.Invoke(() =>
    {
        string json = JsonSerializer.Serialize(new { type = "status", text, kind });
        _latestStatus = json;
        if (_pageReady)
            Post(json);
    });

    /// <param name="activeTitle">The active model when it isn't the scanned one; null hides the banner.</param>
    private void SendStale(string? activeTitle) => _ui.Invoke(() =>
    {
        string json = JsonSerializer.Serialize(new { type = "stale", model = activeTitle, scanned = _scannedTitle });
        if (json == _latestStale)
            return;     // ViewActivated fires on every view switch; tell the page only when this changes
        _latestStale = json;
        if (_pageReady)
            Post(json);
    });

    // Before the page is ready there is nothing busy to clear: the page starts idle once its data arrives.
    private void SendBusy(bool busy) => _ui.Invoke(() =>
    {
        if (_pageReady)
            Post(JsonSerializer.Serialize(new { type = "busy", busy }));
    });

    private void Post(string json)
    {
        try { _page?.PostWebMessageAsJson(json); }
        catch (InvalidOperationException) { }    // the page's control was disposed; the next page gets the latest data
    }
}
