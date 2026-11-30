using System.Diagnostics;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// The "Before delivery" checklist and the dated self-check report, shared by ModelGuard 1.0 and 2.0.
/// Call from a Revit API context (RevitDispatcher). Neither changes the model.
/// </summary>
public static class BepActions
{
    /// <summary>The path project settings are looked up for: the central model for a workshared local copy.</summary>
    public static string? SettingsModelPath(Document doc)
    {
        if (doc.IsModelInCloud)
            return null;
        // A detached workshared model has no central; its own file is then the one settings belong to.
        if (doc.IsWorkshared && doc.GetWorksharingCentralModelPath() is { Empty: false } central)
            return ModelPathUtils.ConvertModelPathToUserVisiblePath(central);
        return doc.PathName;
    }

    /// <summary>Runs the delivery checks and shows them in a Revit dialog. Returns a one-line status.</summary>
    public static string ShowDelivery(Document doc)
    {
        string? modelPath = SettingsModelPath(doc);
        LoadedSettings settings = ValidationSettings.Load(modelPath);
        List<DeliveryCheckResult> results = DeliveryChecklist.Run(doc, settings.Settings.Delivery, modelPath);

        var text = new StringBuilder();
        foreach (DeliveryCheckResult r in results)
            text.Append($"{Mark(r.Status)}  {r.Check} ({r.Reference})\n      {r.Detail}\n\n");
        int failed = results.Count(r => r.Status == CheckStatus.Fail), warned = results.Count(r => r.Status == CheckStatus.Warn);
        string summary = failed == 0 && warned == 0
            ? "Ready for delivery: no check failed."
            : $"{failed} failed, {warned} to review.";

        new TaskDialog("ModelGuard: before delivery")
        {
            MainInstruction = summary,
            MainContent = text.ToString().TrimEnd(),
            FooterText = "Skipped checks have no value in settings yet (Delivery section). Nothing was changed."
        }.Show();
        return $"Before delivery: {summary}";
    }

    /// <summary>
    /// Writes the dated self-check report (BEP 13.1) next to the model, or in Documents when the model has no folder,
    /// and opens it. The scan passed in should be fresh. Returns the report's path.
    /// </summary>
    public static string WriteReport(UIApplication app, Document doc, ScanResult scan, LoadedSettings settings, DateTimeOffset now)
    {
        string? modelPath = SettingsModelPath(doc);
        string? modelFolder = Path.GetDirectoryName(settings.ExpectedProjectPath);
        ValidationSettings s = settings.Settings;

        var sources = new List<string> { settings.Describe() };
        if (ModelScanner.ResolveCodeList(s.Tfm, modelFolder) is { } codes && s.Tfm.Enabled)
            sources.Add($"TFM code list: {codes}");
        if (s.Requirements.Enabled && ModelScanner.ResolveRequirements(s.Requirements, modelFolder) is { } requirements)
            sources.Add($"Property requirements: {requirements}");

        var input = new ReportInput(doc.Title, modelPath ?? doc.PathName, app.Application.Username, now, scan.ScopeSummary,
            scan.Summaries, scan.Issues, sources, s.Mmi.Enabled && s.Mmi.TargetLevel.Trim().Length > 0 ? s.Mmi.TargetLevel.Trim() : null,
            DeliveryChecklist.Run(doc, s.Delivery, modelPath));

        string folder = modelFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string path = Path.Combine(folder, SelfCheckReport.SuggestedFileName(doc.Title, now));
        File.WriteAllText(path, SelfCheckReport.Html(input), new UTF8Encoding(true));
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // No default browser: the file is still saved, and the status line says where.
        }
        return path;
    }

    private static string Mark(CheckStatus status) => status switch
    {
        CheckStatus.Pass => "✓",
        CheckStatus.Warn => "!",
        CheckStatus.Fail => "✗",
        _ => "–"
    };
}
