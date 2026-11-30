using System.Windows;
using System.Windows.Controls;
using Autodesk.Revit.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace ModelGuard2.UI;

/// <summary>
/// The dashboard: the page in a Revit dockable pane. All page traffic and Revit work is in <see cref="DashboardHost"/>.
/// Revit loads the pane's content when a model opens, even while it is hidden, so nothing here scans: the ribbon
/// button does (spike S1, finding B).
/// </summary>
public partial class DashboardPane : Page, IDockablePaneProvider
{
    /// <summary>Fixed so Revit remembers the pane's dock position and size between sessions.</summary>
    public static readonly DockablePaneId Id = new(new Guid("96767870-5fd9-4ed2-aff0-1a6e2333f750"));

    /// <summary>First width in pixels; Revit opened the pane 200 px wide without it (finding D). Revit remembers the user's own after that.</summary>
    private const int InitialWidth = 420;

    private readonly DashboardHost _host;
    private WebView2? _browser;

    public DashboardPane(DashboardHost host)
    {
        InitializeComponent();
        _host = host;
        // A pane that has never been shown has no window handle, and WebView2 needs one: start on Loaded.
        // Revit can rebuild the pane's host window, which disposes the control: a new one on every Loaded,
        // the old one disposed on Unloaded (spike S1, docs/M2-SPIKES.md finding A).
        Loaded += async (_, _) => await StartBrowser();
        Unloaded += (_, _) => DropBrowser();
    }

    public void SetupDockablePane(DockablePaneProviderData data)
    {
        data.FrameworkElement = this;
        data.VisibleByDefault = false;
        var state = new DockablePaneState { DockPosition = DockPosition.Right, MinimumWidth = 320 };
        state.SetFloatingRectangle(new Autodesk.Revit.DB.Rectangle(100, 100, 100 + InitialWidth, 900));
        data.InitialState = state;
    }

    /// <summary>Shows the pane (Revit brings it forward if it is a tab behind another).</summary>
    public static void Show(UIApplication app) => app.GetDockablePane(Id).Show();

    private async Task StartBrowser()
    {
        if (_browser != null)
            return;
        var browser = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0xF4, 0xF4, 0xF5) };
        _browser = browser;
        Root.Children.Insert(0, browser);
        try
        {
            CoreWebView2 page = await DashboardHost.StartPageAsync(browser);
            if (!ReferenceEquals(_browser, browser))
                return;     // unloaded while starting; the next Loaded starts a new one
            _host.Attach(page);
            LoadError.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ReferenceEquals(_browser, browser))
        {
            browser.Visibility = Visibility.Collapsed;
            LoadError.Visibility = Visibility.Visible;
            LoadError.Text = "ModelGuard could not start its dashboard in the pane (WebView2): " + ex.Message;
        }
        catch (Exception)
        {
            // The control was replaced while it started (Revit rebuilt the pane): nothing to show for this one.
        }
    }

    private void DropBrowser()
    {
        if (_browser == null)
            return;
        CoreWebView2? page = null;
        try { page = _browser.CoreWebView2; }
        catch (InvalidOperationException) { }    // already disposed
        _host.Detach(page);
        Root.Children.Remove(_browser);
        _browser.Dispose();
        _browser = null;
    }
}
