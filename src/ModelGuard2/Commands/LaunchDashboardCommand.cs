using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Services;
using ModelGuard2.UI;

namespace ModelGuard2.Commands;

/// <summary>
/// Ribbon button command. Shows the dashboard pane and scans the active model if the pane doesn't show it already.
/// Manual transaction mode: ModelGuard opens its own transactions only when the user approves a fix.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class LaunchDashboardCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        DashboardHost? host = Open(commandData.Application, scanOtherModel: true);
        return host == null ? Result.Cancelled : Result.Succeeded;
    }

    /// <summary>
    /// Shows the dashboard pane and returns its host; scans first if nothing has been scanned yet. Null if no model
    /// is open. Call only from a ribbon command (scanning needs a Revit API context).
    /// </summary>
    /// <param name="scanOtherModel">Also scan when the active model isn't the scanned one (the main button does;
    /// Export and Settings act on what the pane shows).</param>
    internal static DashboardHost? Open(UIApplication app, bool scanOtherModel)
    {
        if (app.ActiveUIDocument?.Document is not { } doc)
        {
            TaskDialog.Show("ModelGuard 2.0", "Open a Revit project before launching ModelGuard.");
            return null;
        }
        if (App.PaneHost is not { } host)
        {
            TaskDialog.Show("ModelGuard 2.0", "The ModelGuard pane did not start with Revit. Restart Revit and try again.");
            return null;
        }

        // Show first: the page loads while Revit scans, and the host sends the result once the page is ready.
        DashboardPane.Show(app);
        string key = ElementSelector.DocumentKey(doc);
        if (host.ScannedDocKey.Length == 0 || (scanOtherModel && key != host.ScannedDocKey))
            host.RunScan(app);
        return host;
    }
}

/// <summary>Ribbon button: export the issues the dashboard lists (its filters applied), as its Export CSV button does.</summary>
[Transaction(TransactionMode.Manual)]
public class ExportIssuesCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        DashboardHost? host = LaunchDashboardCommand.Open(commandData.Application, scanOtherModel: false);
        host?.RequestExport();
        return host == null ? Result.Cancelled : Result.Succeeded;
    }
}

/// <summary>Ribbon button: ModelGuard's settings window. Saving there rescans the dashboard.</summary>
[Transaction(TransactionMode.Manual)]
public class OpenSettingsCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        DashboardHost? host = LaunchDashboardCommand.Open(commandData.Application, scanOtherModel: false);
        host?.OpenSettings();
        return host == null ? Result.Cancelled : Result.Succeeded;
    }
}

/// <summary>Ribbon button: the once-per-delivery checks (file name, coordinates, units, links, sheets). Changes nothing.</summary>
[Transaction(TransactionMode.Manual)]
public class DeliveryCheckCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        if (commandData.Application.ActiveUIDocument?.Document is not { } doc)
        {
            TaskDialog.Show("ModelGuard 2.0", "Open a Revit project first.");
            return Result.Cancelled;
        }
        try
        {
            BepActions.ShowDelivery(doc);
            return Result.Succeeded;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException)
        {
            TaskDialog.Show("ModelGuard 2.0", ex.Message);
            return Result.Failed;
        }
    }
}

/// <summary>Ribbon button: scan now and save the dated self-check report (egenkontroll, BEP 13.1) next to the model.</summary>
[Transaction(TransactionMode.Manual)]
public class SelfCheckReportCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        UIApplication app = commandData.Application;
        if (app.ActiveUIDocument?.Document is not { } doc)
        {
            TaskDialog.Show("ModelGuard 2.0", "Open a Revit project first.");
            return Result.Cancelled;
        }
        try
        {
            ModelGuard.Models.LoadedSettings settings = ModelGuard.Models.ValidationSettings.Load(BepActions.SettingsModelPath(doc));
            ModelGuard.Models.ScanResult scan = new ModelScanner(settings.Settings,
                System.IO.Path.GetDirectoryName(settings.ExpectedProjectPath)).Scan(doc);
            string path = BepActions.WriteReport(app, doc, scan, settings, DateTimeOffset.Now);
            TaskDialog.Show("ModelGuard 2.0", $"Self-check report saved:\n{path}");
            return Result.Succeeded;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            TaskDialog.Show("ModelGuard 2.0", "The self-check report could not be saved: " + ex.Message);
            return Result.Failed;
        }
    }
}
