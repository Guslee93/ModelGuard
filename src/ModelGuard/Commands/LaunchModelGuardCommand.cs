using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Services;
using ModelGuard.UI;

namespace ModelGuard.Commands;

/// <summary>
/// Ribbon button command. Opens the modeless dashboard (or brings it forward) and runs a scan.
/// Manual transaction mode: ModelGuard opens its own transactions only when the user approves a fix.
/// </summary>
[Transaction(TransactionMode.Manual)]
public class LaunchModelGuardCommand : IExternalCommand
{
    private static ModelGuardWindow? _window;

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        UIApplication app = commandData.Application;
        if (app.ActiveUIDocument == null)
        {
            TaskDialog.Show("ModelGuard", "Open a Revit project before launching ModelGuard.");
            return Result.Cancelled;
        }

        if (_window != null)
        {
            _window.Activate();
            _window.RunScan(app);
            return Result.Succeeded;
        }

        // The ExternalEvent behind RevitDispatcher must be created here, inside Revit's API context.
        _window = new ModelGuardWindow(new RevitDispatcher());
        new WindowInteropHelper(_window) { Owner = app.MainWindowHandle };
        _window.Closed += (_, _) => _window = null;
        // Show first, then scan: the window is on screen (and owned by Revit) before Revit is busy scanning.
        _window.Show();
        _window.RunScan(app);

        return Result.Succeeded;
    }
}
