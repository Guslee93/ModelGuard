using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.UI;

/// <summary>
/// Modeless issue dashboard. It never calls the Revit API directly from a button click:
/// all Revit work goes through RevitDispatcher, which runs it in Revit's API context.
/// </summary>
public partial class ModelGuardWindow : Window
{
    private const int MaxIdsListed = 10;

    private readonly RevitDispatcher _revit;
    private string _scannedDocKey = "";
    private ScanResult? _scan;
    /// <summary>The settings of the last scan, for the self-check report.</summary>
    private LoadedSettings? _settings;
    private string _scannedTitle = "";
    private string _scannedPath = "";
    private DateTime _scannedAt;
    /// <summary>True while the filter list is being refilled, so that doesn't count as a user choice.</summary>
    private bool _updatingFilter;
    private SettingsWindow? _settingsWindow;

    public ModelGuardWindow(RevitDispatcher revit)
    {
        InitializeComponent();
        _revit = revit;
        Closed += (_, _) => _revit.Dispose();
    }

    /// <summary>Scans the active document. Call only from a Revit API context.</summary>
    /// <param name="priorStatus">Message to keep visible (e.g. a fix result) whether or not the scan succeeds.</param>
    /// <returns>False if the scan could not run; the table then still shows the previous results.</returns>
    public bool RunScan(UIApplication app, string? priorStatus = null)
    {
        string prefix = priorStatus == null ? "" : priorStatus + "  ";
        UIDocument? uiDoc = app.ActiveUIDocument;
        if (uiDoc == null)
        {
            SetStatus(prefix + "No model is open.");
            return false;
        }

        ScanResult scan;
        LoadedSettings settings;
        try
        {
            settings = ValidationSettings.Load(SettingsModelPath(uiDoc.Document));
            scan = new ModelScanner(settings.Settings, Path.GetDirectoryName(settings.ExpectedProjectPath)).Scan(uiDoc.Document);
        }
        catch (Exception ex)
        {
            SetStatus(prefix + (priorStatus == null ? "" : "Rescan failed, so the table below is out of date. ") + ex.Message);
            return false;
        }

        Document doc = uiDoc.Document;
        string docKey = ElementSelector.DocumentKey(doc);
        string docTitle = doc.Title, docPath = doc.PathName;
        _settings = settings;
        Dispatcher.Invoke(() =>
        {
            ShowResults(scan, docTitle, docPath, docKey);
            SetStatus(priorStatus == null ? settings.Describe() : prefix + "Model rescanned.");
            BringToFront();
        });
        return true;
    }

    /// <summary>
    /// A scan blocks Revit for a few seconds; Windows then shows Revit as "Not Responding", and when it recovers
    /// this window can end up behind Revit even though Revit owns it. Bring it forward again after each scan.
    /// </summary>
    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    private static string? SettingsModelPath(Document doc) => BepActions.SettingsModelPath(doc);

    private void Delivery_Click(object sender, RoutedEventArgs e)
    {
        DeliveryButton.IsEnabled = false;
        SetStatus("Checking before delivery...");
        _revit.Run(app =>
        {
            try
            {
                SetStatus(app.ActiveUIDocument?.Document is { } doc ? BepActions.ShowDelivery(doc) : "No model is open.");
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException)
            {
                SetStatus(ex.Message);
            }
            finally
            {
                Dispatcher.Invoke(() => DeliveryButton.IsEnabled = true);
            }
        });
    }

    /// <summary>Scans again, so the report shows today's state, then writes and opens the dated report.</summary>
    private void Report_Click(object sender, RoutedEventArgs e)
    {
        ReportButton.IsEnabled = false;
        SetStatus("Scanning for the self-check report...");
        _revit.Run(app =>
        {
            try
            {
                if (!RunScan(app) || _scan == null || _settings == null || app.ActiveUIDocument?.Document is not { } doc)
                    return;
                string path = BepActions.WriteReport(app, doc, _scan, _settings, DateTimeOffset.Now);
                SetStatus($"Self-check report saved: {path}");
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                SetStatus("The self-check report could not be saved: " + ex.Message);
            }
            finally
            {
                Dispatcher.Invoke(() => ReportButton.IsEnabled = true);
            }
        });
    }

    private void ShowResults(ScanResult scan, string docTitle, string docPath, string docKey)
    {
        _scannedDocKey = docKey;
        _scan = scan;
        _scannedTitle = docTitle;
        _scannedPath = docPath;
        _scannedAt = DateTime.Now;
        ModelText.Text = $"Model: {docTitle}   ·   Scanned {_scannedAt:HH:mm:ss}";
        ScopeText.Text = scan.ScopeSummary;
        SummaryList.ItemsSource = scan.Summaries;

        // Keep the user's rule filter across rescans (e.g. after a fix) if that rule still ran.
        List<string> choices = IssueFilter.Choices(scan);
        string keep = IssueFilter.Keep(RuleFilterBox.SelectedItem as string, choices);
        _updatingFilter = true;
        RuleFilterBox.ItemsSource = choices;
        RuleFilterBox.SelectedItem = keep;
        RuleFilterBox.IsEnabled = true;
        _updatingFilter = false;

        ApplyFilter();
        ScanButton.IsEnabled = true;
    }

    /// <summary>Shows the issues for the chosen rule. Rows are the scanned ModelIssue objects, so Select and Fix still target the right element.</summary>
    private void ApplyFilter()
    {
        if (_scan == null)
            return;
        string? rule = RuleFilterBox.SelectedItem as string;
        List<ModelIssue> visible = IssueFilter.Apply(_scan.Issues, rule);

        IssueGrid.ItemsSource = visible;
        TotalText.Text = IssueFilter.CountLabel(visible.Count, _scan.Issues.Count, rule);
        TotalText.Foreground = visible.Count == 0
            ? System.Windows.Media.Brushes.SeaGreen
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xB9, 0x1C, 0x1C));
        ExportButton.IsEnabled = visible.Count > 0;
        ShowDetails(null);
    }

    private void RuleFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingFilter)
            ApplyFilter();
    }

    /// <summary>Saves the visible rows as CSV. Issues are plain data, so this needs no Revit API call.</summary>
    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_scan == null || IssueGrid.ItemsSource is not List<ModelIssue> visible || visible.Count == 0)
        {
            SetStatus("Nothing to export. Scan the model first.");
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
        if (dialog.ShowDialog(this) != true)
            return;

        string filter = RuleFilterBox.SelectedItem as string ?? IssueFilter.AllRules;
        var context = new ExportContext(_scannedTitle, _scannedPath, _scannedAt, _scan.ScopeSummary, filter);
        try
        {
            IssueCsvExporter.Write(dialog.FileName, visible, context, IssueCsvExporter.DefaultDelimiter);
            string which = filter == IssueFilter.AllRules ? "" : $" (filter: {filter})";
            SetStatus($"Exported {visible.Count} issue(s){which} to {dialog.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus($"Export failed: {ex.Message}");
        }
    }

    private void Scan_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        SetStatus("Scanning...");
        _revit.Run(app =>
        {
            RunScan(app);
            Dispatcher.Invoke(() => ScanButton.IsEnabled = true);
        });
    }

    private void Select_Click(object sender, RoutedEventArgs e) => SelectCurrentIssue();

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }

        // The model path (central model for workshared) needs the Revit API, so load in Revit's context.
        SettingsButton.IsEnabled = false;
        _revit.Run(app =>
        {
            LoadedSettings? loaded = null;
            string? error = null, docKey = null;
            try
            {
                if (app.ActiveUIDocument?.Document is { } doc)
                {
                    loaded = ValidationSettings.Load(SettingsModelPath(doc));
                    docKey = ElementSelector.DocumentKey(doc);
                }
                else
                    error = "No model is open.";
            }
            catch (Exception ex) { error = ex.Message; }

            Dispatcher.Invoke(() =>
            {
                SettingsButton.IsEnabled = true;
                if (loaded == null)
                {
                    SetStatus(error!);
                    return;
                }
                _settingsWindow = new SettingsWindow(loaded, docKey!, _revit, message => _revit.Run(a => RunScan(a, message))) { Owner = this };
                _settingsWindow.Closed += (_, _) => _settingsWindow = null;
                _settingsWindow.Show();
            });
        });
    }

    private void IssueGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => SelectCurrentIssue();

    private void IssueGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ShowDetails(IssueGrid.SelectedItem as ModelIssue);

    private void SelectCurrentIssue()
    {
        if (IssueGrid.SelectedItem is not ModelIssue issue)
        {
            SetStatus("Select an issue in the table first.");
            return;
        }
        if (issue.IsCategoryIssue)
        {
            SetStatus("This issue covers a whole category, not one element, so there is nothing to select.");
            return;
        }

        string docKey = _scannedDocKey;
        _revit.Run(app =>
        {
            string message = ElementSelector.Select(app, issue, docKey);
            Dispatcher.Invoke(() => SetStatus(message));
        });
    }

    private void NewValueBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && FixButton.IsEnabled)
            Fix_Click(sender, e);
    }

    private void Fix_Click(object sender, RoutedEventArgs e)
    {
        if (IssueGrid.SelectedItem is not ModelIssue issue)
        {
            SetStatus("Select an issue in the table first.");
            return;
        }

        string input = NewValueBox.Text;
        string docKey = _scannedDocKey;
        FixButton.IsEnabled = false;
        SetStatus("Checking the value...");

        _revit.Run(app =>
        {
            try
            {
                UIDocument? uiDoc = app.ActiveUIDocument;
                if (uiDoc == null || ElementSelector.DocumentKey(uiDoc.Document) != docKey)
                {
                    SetStatus("The active model is not the one that was scanned. Switch back to it or click Scan Model.");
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
                    SetStatus(ex.Message);
                    return;
                }

                if (!Confirm(issue, plan))
                {
                    SetStatus("Cancelled. Nothing was changed.");
                    return;
                }

                FixResult result = ParameterFixer.Apply(doc, plan);
                if (result.Success)
                    RunScan(app, result.Message);
                else
                    SetStatus(result.Message);
            }
            finally
            {
                Dispatcher.Invoke(() => FixButton.IsEnabled = IssueGrid.SelectedItem is ModelIssue { ParameterExists: true, FixBlockedReason: null });
            }
        });
    }

    /// <summary>Explicit confirmation, shown in Revit before any change. Defaults to No.</summary>
    private static bool Confirm(ModelIssue issue, FixPlan plan)
    {
        string scope = plan.IsTypeParameter
            ? $"TYPE parameter on '{plan.TargetName}'"
            : "instance parameter (this element only)";

        var dialog = new TaskDialog("ModelGuard")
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

    private void ShowDetails(ModelIssue? issue)
    {
        SelectButton.IsEnabled = issue is { IsCategoryIssue: false };
        bool canFix = issue is { ParameterExists: true, FixBlockedReason: null };
        NewValueBox.IsEnabled = canFix;
        FixButton.IsEnabled = canFix;
        NewValueBox.Text = "";
        ShowTfmDetails(issue, canFix);

        if (issue == null)
        {
            DetailDescription.Text = "Select an issue in the table.";
            DetailAction.Text = "";
            FixLabel.Text = "New value:";
            return;
        }

        string scope = issue.ParameterScope switch
        {
            "Type" => "type parameter (shared by every element of this type)",
            "Instance" => "instance parameter (this element only)",
            "Not verified" => "values not verified",
            "Model" => "model check (no parameter to fix)",
            _ => "parameter not found"
        };
        string element = issue.IsCategoryIssue ? issue.ElementName : $"{issue.ElementName} [{issue.ElementId}]";
        DetailDescription.Text = $"{element}  ·  {issue.ParameterName}: {issue.CurrentValue}  ·  {scope}\n{issue.Description}";
        DetailAction.Text = "Suggested action: " + issue.SuggestedAction;
        FixLabel.Text = canFix
            ? $"New {issue.ParameterName} ({issue.StorageType}, {issue.ParameterScope.ToLowerInvariant()}):"
            : issue.FixBlockedReason is { } blocked
                ? "Cannot fix here: " + blocked
                : issue.IsUnverified
                    ? "Cannot fix here: make the code list readable, then scan again."
                    : "Cannot fix here: the parameter does not exist.";
    }

    /// <summary>The three TFM parts (with instance/type) and the "Use suggestion" button, for TFM issues.</summary>
    private void ShowTfmDetails(ModelIssue? issue, bool canFix)
    {
        TfmIssueDetails? tfm = issue?.Tfm;
        DetailParts.Visibility = tfm is { Parts.Count: > 0 } ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        if (tfm is { Parts.Count: > 0 })
        {
            IEnumerable<string> lines = tfm.Parts.Select((part, i) =>
            {
                string change = tfm.Diagnosis.PartChanges.FirstOrDefault(c => c.Index == i) is { } c
                    ? c.Suggested.Length > 0 ? $"  →  should be '{c.Suggested}'" : "  →  needs a value"
                    : "";
                return $"{part.ParameterName}: {tfm.PartText(i)}{change}";
            });
            DetailParts.Text = "TFM parts:\n" + string.Join("\n", lines);
        }

        string? suggested = tfm?.Diagnosis.SuggestedTfm;
        UseSuggestionButton.Visibility = suggested != null && canFix && issue?.FixBlockedReason == null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        UseSuggestionButton.Tag = suggested;
    }

    // Only fills in the box: the value is checked and written by Fix Selected, as if typed.
    private void UseSuggestion_Click(object sender, RoutedEventArgs e)
    {
        if (UseSuggestionButton.Tag is string suggested)
        {
            NewValueBox.Text = suggested;
            NewValueBox.Focus();
        }
    }

    private void SetStatus(string text) => Dispatcher.Invoke(() => StatusText.Text = text);
}
