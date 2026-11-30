using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using ModelGuard.Models;
using ModelGuard2.Dashboard;

namespace ModelGuard2.UI;

/// <summary>
/// The preview of a fix batch, as a modal window (plan decision D1). While it is open, Revit is blocked: the user
/// cannot change the model, switch documents or undo, so the model that was previewed is the model that is written.
/// The page only draws and asks. The decision to write is not the page's: it comes from <see cref="ApprovalGate"/>,
/// which only approves a plan it issued itself, for this document and this scan.
/// </summary>
public partial class PreviewWindow : Window
{
    private readonly ApprovalGate _gate;
    private readonly BatchPlan _plan;
    private readonly string _token;
    private readonly string _docKey;
    private readonly int _scanId;
    private WebView2? _browser;
    /// <summary>The approved batch, set only when the gate approved it.</summary>
    private ApprovedBatch? _approved;
    /// <summary>True once the window has a final answer (approved or cancelled), so closing cannot change it.</summary>
    private bool _answered;

    public PreviewWindow(ApprovalGate gate, BatchPlan plan, string token, string docKey, int scanId)
    {
        InitializeComponent();
        _gate = gate;
        _plan = plan;
        _token = token;
        _docKey = docKey;
        _scanId = scanId;
        // The WebView2 control is created on Loaded: it needs a window handle, which only exists once shown.
        // ShowDialog runs a nested message pump, so the await inside StartBrowser can finish while this modal
        // window is open.
        Loaded += async (_, _) => await StartBrowser();
        Closed += (_, _) => OnClosed();
    }

    /// <summary>The batch the user approved, or null when they cancelled or closed the window.</summary>
    public ApprovedBatch? Approved => _approved;

    /// <summary>
    /// Shows the preview modally and waits for the user's answer. Returns the approved batch, or null when the
    /// user cancelled or closed the window. Call only from Revit's API context: the modal window blocks Revit.
    /// </summary>
    public static ApprovedBatch? Show(UIApplication app, ApprovalGate gate, BatchPlan plan, string token,
        string docKey, int scanId)
    {
        var window = new PreviewWindow(gate, plan, token, docKey, scanId);
        // Revit's main window owns it, so the preview is modal to Revit and cannot go behind it.
        new WindowInteropHelper(window).Owner = app.MainWindowHandle;
        window.ShowDialog();
        return window.Approved;
    }

    private async Task StartBrowser()
    {
        if (_browser != null)
            return;
        var browser = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0xF4, 0xF4, 0xF5) };
        _browser = browser;
        Root.Children.Insert(0, browser);
        try
        {
            CoreWebView2 page = await StartPreviewPageAsync(browser);
            if (!ReferenceEquals(_browser, browser))
                return;     // the window closed while the page was starting; nothing to show
            page.WebMessageReceived += OnPageMessage;
            LoadError.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ReferenceEquals(_browser, browser))
        {
            browser.Visibility = Visibility.Collapsed;
            LoadError.Visibility = Visibility.Visible;
            LoadError.Text = "ModelGuard could not start the preview (WebView2): " + ex.Message;
        }
        catch (Exception)
        {
            // The window was closed while the page was starting: nothing to show for this one.
        }
    }

    /// <summary>
    /// Starts WebView2 with ModelGuard's own profile and the embedded preview page. The same environment folder as
    /// the dashboard, so both pages share one WebView2 profile (and one message pump owner).
    /// </summary>
    private static async Task<CoreWebView2> StartPreviewPageAsync(WebView2 browser)
    {
        string dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ModelGuard", "WebView2");
        CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, dataFolder);
        await browser.EnsureCoreWebView2Async(env);
        CoreWebView2Settings settings = browser.CoreWebView2.Settings;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDevToolsEnabled = false;
        settings.IsStatusBarEnabled = false;
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ModelGuard2.preview.html")
                              ?? throw new InvalidOperationException("The preview page is missing from ModelGuard2.dll.");
        using var reader = new StreamReader(stream);
        browser.CoreWebView2.NavigateToString(reader.ReadToEnd());
        return browser.CoreWebView2;
    }

    /// <summary>Handles what the page sends: ready, cancel and apply. Nothing else is read from the page.</summary>
    private void OnPageMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // The page posts objects (postMessage({cmd:...})), like the dashboard, so read the message as JSON.
        // TryGetWebMessageAsString throws for anything that is not a plain string, which lost every message
        // (found at the M3 gate, 4 Nov: the preview stayed empty).
        string json;
        try { json = e.WebMessageAsJson; }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { return; }   // the page is gone

        PreviewRequest request;
        try { request = PreviewRequest.Parse(json); }
        catch (JsonException) { return; }               // not our message: the page is not trusted to be well-formed

        switch (request.Command)
        {
            case "ready":
                // The page is up: give it the plan it may show.
                Post(PreviewData.Build(_plan, _token));
                break;

            case "cancel":
                Cancel();
                break;

            case "apply":
                Apply(request);
                break;
        }
    }

    /// <summary>The user pressed Apply: only the gate may say yes.</summary>
    private void Apply(PreviewRequest request)
    {
        if (_answered)
            return;     // already approved or cancelled; a second message changes nothing
        Approval approval = _gate.Approve(_token, _docKey, _scanId, request);
        if (!approval.Ok || approval.Approved == null)
        {
            // Refused: the window stays open so the user can correct the value and press Apply again.
            Post(JsonSerializer.Serialize(new { type = "refused", problem = approval.Problem }));
            return;
        }
        _approved = approval.Approved;
        _answered = true;
        DialogResult = true;     // closes the modal window; the host writes the batch
    }

    /// <summary>The user pressed Cancel: the token dies with the window.</summary>
    private void Cancel()
    {
        if (_answered)
            return;
        _answered = true;
        _gate.Close(_token);
        DialogResult = false;
    }

    /// <summary>The window's X: the same as Cancel (plan decision D2: the token dies when the dialog closes).</summary>
    private void OnClosed()
    {
        if (_answered)
            return;
        _answered = true;
        _gate.Close(_token);
    }

    private void Post(string json)
    {
        try { _browser?.CoreWebView2?.PostWebMessageAsJson(json); }
        catch (InvalidOperationException) { }    // the page's control was disposed; the window closes by itself
    }
}
