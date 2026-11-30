using System.Reflection;
using Autodesk.Revit.UI;
using ModelGuard.Commands;

namespace ModelGuard;

/// <summary>
/// Entry point Revit calls on startup. Adds the ModelGuard ribbon tab and button.
/// </summary>
public class App : IExternalApplication
{
    private const string TabName = "ModelGuard";

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            // Another add-in may already have created a tab with this name; load order is not guaranteed.
            try { application.CreateRibbonTab(TabName); }
            catch (Autodesk.Revit.Exceptions.ArgumentException) { }
            RibbonPanel panel = application.CreateRibbonPanel(TabName, "Quality Control");

            var button = new PushButtonData(
                "LaunchModelGuard",
                "ModelGuard",
                Assembly.GetExecutingAssembly().Location,
                typeof(LaunchModelGuardCommand).FullName)
            {
                ToolTip = "Scan the active model for missing fire rating, TFM and MMI information."
            };

            panel.AddItem(button);
            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            TaskDialog.Show("ModelGuard", "Failed to create ribbon: " + ex.Message);
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;
}
