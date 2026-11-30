using System.IO;
using System.Reflection;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using ModelGuard2.Commands;
using ModelGuard2.UI;

namespace ModelGuard2;

/// <summary>
/// Entry point Revit calls on startup. Adds the "ModelGuard 2.0" panel next to ModelGuard 1.0's, on the same tab:
/// the dashboard button (a dockable pane), plus Export CSV and Settings, which show the pane first.
/// </summary>
public class App : IExternalApplication
{
    private const string TabName = "ModelGuard";

    private PushButton? _settingsButton;

    /// <summary>The dashboard pane, registered at startup (Revit only allows that before a document opens).</summary>
    internal static DashboardPane? Pane { get; private set; }

    /// <summary>The pane's link to Revit; its ExternalEvent is created here because OnStartup is an API context.</summary>
    internal static DashboardHost? PaneHost { get; private set; }

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            // ModelGuard 1.0 may already have created the tab; load order is not guaranteed.
            try { application.CreateRibbonTab(TabName); }
            catch (Autodesk.Revit.Exceptions.ArgumentException) { }
            RibbonPanel panel = application.CreateRibbonPanel(TabName, "ModelGuard 2.0");

            panel.AddItem(Button<LaunchDashboardCommand>("LaunchModelGuard2", "ModelGuard\n2.0", "ModelGuard",
                "Model health dashboard: scan the active model for fire rating, TFM and MMI, and fix issues."));
            panel.AddItem(Button<ExportIssuesCommand>("ModelGuard2Export", "Export\nCSV", "Export",
                "Save the issues listed in the dashboard as a CSV file for Excel. Opens the dashboard first if needed."));
            panel.AddItem(Button<DeliveryCheckCommand>("ModelGuard2Delivery", "Before\ndelivery", "ModelGuard",
                "Check file name, coordinates, units, links and sheet numbers against the BIM execution plan. Changes nothing."));
            panel.AddItem(Button<SelfCheckReportCommand>("ModelGuard2Report", "Self-check\nreport", "Export",
                "Scan now and save a dated self-check report (egenkontroll, BEP 13.1) next to the model."));
            _settingsButton = (PushButton)panel.AddItem(Button<OpenSettingsCommand>("ModelGuard2Settings", "Settings", "Settings",
                "Edit which parameters and categories ModelGuard checks, for this model or for all models."));

            // The dashboard lives in a dockable pane, hidden until the ModelGuard 2.0 button shows it.
            PaneHost = new DashboardHost(new ModelGuard.Services.RevitDispatcher(),
                System.Windows.Threading.Dispatcher.CurrentDispatcher, () => null);
            Pane = new DashboardPane(PaneHost);
            application.RegisterDockablePane(DashboardPane.Id, "ModelGuard", Pane);
            application.ViewActivated += OnViewActivated;
            application.DockableFrameVisibilityChanged += OnPaneVisibilityChanged;
            // For gate testing only: users never have the switch file, so they never see the button.
            if (File.Exists(SelfTestCommand.SwitchFile))
                panel.AddItem(Button<SelfTestCommand>("ModelGuard2SelfTest", "Self-test", "ModelGuard",
                    "Scan, isolate the checks listed in selftest.on, clear, and write a JSON report. Never saves."));

            // The gear is dark grey, which disappears on Revit's dark ribbon; that theme gets the light gear.
            SetSettingsIcon();
            application.ThemeChanged += OnThemeChanged;
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            TaskDialog.Show("ModelGuard 2.0", "Failed to create ribbon: " + ex.Message);
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application)
    {
        application.ThemeChanged -= OnThemeChanged;
        application.ViewActivated -= OnViewActivated;
        application.DockableFrameVisibilityChanged -= OnPaneVisibilityChanged;
        return Result.Succeeded;
    }

    /// <summary>Switching to another model shows the page's "this dashboard shows …" banner; switching back hides it.</summary>
    private static void OnViewActivated(object? sender, ViewActivatedEventArgs e)
    {
        if (e.CurrentActiveView?.Document is { } doc)
            PaneHost?.ActiveDocumentChanged(doc);
    }

    private static void OnPaneVisibilityChanged(object? sender, DockableFrameVisibilityChangedEventArgs e)
    {
        if (e.PaneId == DashboardPane.Id && !e.DockableFrameShown)
            PaneHost?.PaneHidden();
    }

    private static PushButtonData Button<TCommand>(string id, string text, string icon, string tooltip) =>
        new(id, text, Assembly.GetExecutingAssembly().Location, typeof(TCommand).FullName)
        {
            ToolTip = tooltip,
            LargeImage = RibbonIcons.Load(icon, 32),
            Image = RibbonIcons.Load(icon, 16)
        };

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) => SetSettingsIcon();

    private void SetSettingsIcon()
    {
        if (_settingsButton == null)
            return;
        string icon = UIThemeManager.CurrentTheme == UITheme.Dark ? "Settings_dark" : "Settings";
        _settingsButton.LargeImage = RibbonIcons.Load(icon, 32);
        _settingsButton.Image = RibbonIcons.Load(icon, 16);
    }
}
