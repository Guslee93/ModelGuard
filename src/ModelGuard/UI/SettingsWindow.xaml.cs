using System.IO;
using System.Windows;
using System.Windows.Controls;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.UI;

/// <summary>
/// Edits the global or the project settings file without touching JSON. Modeless, because the parameter check runs
/// through RevitDispatcher and Revit does not raise external events while a modal dialog is open.
/// </summary>
public partial class SettingsWindow : Window
{
    /// <summary>Categories offered as checkboxes. Any other category already in the settings is shown as well.</summary>
    private static readonly (string Name, string Label)[] CommonCategories =
    {
        ("OST_Walls", "Walls"), ("OST_Doors", "Doors"), ("OST_Windows", "Windows"), ("OST_Floors", "Floors"),
        ("OST_Roofs", "Roofs"), ("OST_Ceilings", "Ceilings"), ("OST_Columns", "Columns"),
        ("OST_StructuralColumns", "Structural columns"), ("OST_StructuralFraming", "Structural framing"),
        ("OST_StructuralFoundation", "Foundations"), ("OST_Stairs", "Stairs"), ("OST_StairsRailing", "Railings"),
        ("OST_CurtainWallPanels", "Curtain panels"), ("OST_GenericModel", "Generic models"),
        ("OST_Furniture", "Furniture"), ("OST_PlumbingFixtures", "Plumbing fixtures"),
        ("OST_MechanicalEquipment", "Mechanical equipment"), ("OST_ElectricalEquipment", "Electrical equipment")
    };

    private readonly LoadedSettings _loaded;
    /// <summary>The model the settings were opened for; the parameter check refuses to run on another one.</summary>
    private readonly string _docKey;
    private readonly RevitDispatcher _revit;
    private readonly Action<string> _saved;
    /// <summary>The settings the form was filled from; fields the form doesn't show are kept from here.</summary>
    private ValidationSettings? _shown;
    /// <summary>Set while a target switch is being undone, so it doesn't ask again.</summary>
    private bool _revertingTarget;

    /// <param name="saved">Called after a successful save with a status message; the caller rescans.</param>
    public SettingsWindow(LoadedSettings loaded, string docKey, RevitDispatcher revit, Action<string> saved)
    {
        InitializeComponent();
        _loaded = loaded;
        _docKey = docKey;
        _revit = revit;
        _saved = saved;

        DesignOptionsBox.ItemsSource = new[]
        {
            Choice("Main model only", DesignOptionScope.MainModelOnly),
            Choice("Main model + primary options (what Revit shows)", DesignOptionScope.MainAndPrimary),
            Choice("All options, including secondary", DesignOptionScope.All)
        };
        TfmCodeMatchBox.ItemsSource = new[]
        {
            Choice("Exact: the whole value must be on the list", CodeMatch.Exact),
            Choice("Prefix: the value must start with a code on the list", CodeMatch.Prefix)
        };
        FireScopeBox.ItemsSource = new[]
        {
            Choice("Doors in fire-rated walls", FireRatingScope.HostWallFireRated),
            Choice("Doors whose type name contains a keyword", FireRatingScope.TypeNameContains),
            Choice("All doors", FireRatingScope.AllDoors)
        };

        ProjectTarget.Content = Literal(loaded.ExpectedProjectPath != null
            ? $"This model only: {loaded.ExpectedProjectPath}" + (loaded.ProjectPath == null ? " (will be created)" : "")
            : "This model only (not available: the model has no local folder, e.g. cloud or unsaved)");
        ProjectTarget.IsEnabled = loaded.ExpectedProjectPath != null;
        GlobalTarget.Content = Literal($"All models: {loaded.GlobalPath}");

        // Opening on the file that is in effect avoids editing global values that a project file hides.
        if (loaded.ExpectedProjectPath != null && loaded.ProjectPath != null)
            ProjectTarget.IsChecked = true;
        else
            GlobalTarget.IsChecked = true;
    }

    private bool SavingProject => ProjectTarget.IsChecked == true;

    private void Target_Checked(object sender, RoutedEventArgs e)
    {
        if (_revertingTarget)
            return;
        // Each target shows its own file's values, so switching refills the form; don't lose edits without asking.
        if (_shown != null && ValidationSettings.Serialize(Read()) != ValidationSettings.Serialize(_shown) &&
            MessageBox.Show(this, "Switching where to save shows that file's values and discards your unsaved changes. Continue?",
                "ModelGuard", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            _revertingTarget = true;
            (sender == ProjectTarget ? GlobalTarget : ProjectTarget).IsChecked = true;
            _revertingTarget = false;
            return;
        }

        Fill(SavingProject ? _loaded.Settings : _loaded.Global);
        TargetHint.Text = SavingProject
            ? "Shows the global settings with this model's project file on top. Only values that differ from the global " +
              "settings are saved, so later changes to the global file still reach this model. Comments in an existing " +
              "project file are not kept."
            : _loaded.ProjectPath != null
                ? $"Shows the global settings only. This model also has {Path.GetFileName(_loaded.ProjectPath)}, which " +
                  "overrides some of them, so a change here may not show up when you scan this model."
                : "Shows the global settings, used by every model without its own project file.";
        ProblemsText.Visibility = Visibility.Collapsed;
    }

    private void Fill(ValidationSettings s)
    {
        _shown = ValidationSettings.Copy(s);

        PhaseBox.Text = s.Scope.Phase;
        IncludeExistingBox.IsChecked = s.Scope.IncludeExisting;
        IncludeDemolishedBox.IsChecked = s.Scope.IncludeDemolished;
        IncludeTemporaryBox.IsChecked = s.Scope.IncludeTemporary;
        Select(DesignOptionsBox, s.Scope.DesignOptions);

        FireEnabledBox.IsChecked = s.DoorFireRating.Enabled;
        FireParameterBox.Text = s.DoorFireRating.ParameterName;
        Select(FireScopeBox, s.DoorFireRating.Scope);
        FireWallParameterBox.Text = s.DoorFireRating.HostWallParameterName;
        FireKeywordsBox.Text = string.Join(", ", s.DoorFireRating.TypeNameContains);
        FireNotRatedBox.Text = string.Join(", ", s.DoorFireRating.NotRatedValues);
        FireExcludeBox.Text = string.Join(", ", s.DoorFireRating.ExcludeFamilyNameContains);

        TfmEnabledBox.IsChecked = s.Tfm.Enabled;
        TfmParameterBox.Text = s.Tfm.ParameterName;
        FillCategories(TfmCategories, s.Tfm.Categories);
        TfmCodesFileBox.Text = s.Tfm.ApprovedCodesFile;
        Select(TfmCodeMatchBox, s.Tfm.CodeMatch);
        TfmStructureBox.IsChecked = s.Tfm.CheckStructure;
        TfmLocationPartBox.Text = s.Tfm.LocationParameter;
        TfmSystemPartBox.Text = s.Tfm.SystemParameter;
        TfmComponentPartBox.Text = s.Tfm.ComponentTypeParameter;
        TfmLocationDigitsBox.Text = string.Join(", ", s.Tfm.LocationDigits);
        TfmAllowedLocationsBox.Text = string.Join(", ", s.Tfm.AllowedLocations);
        TfmSystemNumberBox.IsChecked = s.Tfm.CheckSystemNumber;
        TfmApprovedNumbersBox.Text = string.Join(", ", s.Tfm.ApprovedSystemNumbers);

        MmiEnabledBox.IsChecked = s.Mmi.Enabled;
        MmiParameterBox.Text = s.Mmi.ParameterName;
        MmiAllowedBox.Text = string.Join(", ", s.Mmi.AllowedValues);
        FillCategories(MmiCategories, s.Mmi.Categories);
        MmiTargetBox.Text = s.Mmi.TargetLevel;
        WarningsEnabledBox.IsChecked = s.Warnings.Enabled;
        WarningsOtherBox.IsChecked = s.Warnings.IncludeOther;
        RoomsEnabledBox.IsChecked = s.Rooms.Enabled;
        RequirementsEnabledBox.IsChecked = s.Requirements.Enabled;
        RequirementsFileBox.Text = s.Requirements.File;
    }

    /// <summary>The form's values on top of the settings it was filled from.</summary>
    private ValidationSettings Read()
    {
        ValidationSettings s = ValidationSettings.Copy(_shown!);

        s.Scope.Phase = PhaseBox.Text.Trim();
        s.Scope.IncludeExisting = IncludeExistingBox.IsChecked == true;
        s.Scope.IncludeDemolished = IncludeDemolishedBox.IsChecked == true;
        s.Scope.IncludeTemporary = IncludeTemporaryBox.IsChecked == true;
        s.Scope.DesignOptions = Selected<DesignOptionScope>(DesignOptionsBox);

        s.DoorFireRating.Enabled = FireEnabledBox.IsChecked == true;
        s.DoorFireRating.ParameterName = FireParameterBox.Text.Trim();
        s.DoorFireRating.Scope = Selected<FireRatingScope>(FireScopeBox);
        s.DoorFireRating.HostWallParameterName = FireWallParameterBox.Text.Trim();
        s.DoorFireRating.TypeNameContains = SplitList(FireKeywordsBox.Text);
        s.DoorFireRating.NotRatedValues = SplitList(FireNotRatedBox.Text);
        s.DoorFireRating.ExcludeFamilyNameContains = SplitList(FireExcludeBox.Text);

        s.Tfm.Enabled = TfmEnabledBox.IsChecked == true;
        s.Tfm.ParameterName = TfmParameterBox.Text.Trim();
        s.Tfm.Categories = CheckedCategories(TfmCategories);
        s.Tfm.ApprovedCodesFile = TfmCodesFileBox.Text.Trim();
        s.Tfm.CodeMatch = Selected<CodeMatch>(TfmCodeMatchBox);
        s.Tfm.CheckStructure = TfmStructureBox.IsChecked == true;
        s.Tfm.LocationParameter = TfmLocationPartBox.Text.Trim();
        s.Tfm.SystemParameter = TfmSystemPartBox.Text.Trim();
        s.Tfm.ComponentTypeParameter = TfmComponentPartBox.Text.Trim();
        // Anything that isn't a whole number becomes 0, so Validate() reports it instead of it vanishing.
        s.Tfm.LocationDigits = SplitList(TfmLocationDigitsBox.Text)
            .Select(d => int.TryParse(d, out int n) ? n : 0).ToList();
        s.Tfm.AllowedLocations = SplitList(TfmAllowedLocationsBox.Text);
        s.Tfm.CheckSystemNumber = TfmSystemNumberBox.IsChecked == true;
        s.Tfm.ApprovedSystemNumbers = SplitList(TfmApprovedNumbersBox.Text);

        s.Mmi.Enabled = MmiEnabledBox.IsChecked == true;
        s.Mmi.ParameterName = MmiParameterBox.Text.Trim();
        s.Mmi.AllowedValues = SplitList(MmiAllowedBox.Text);
        s.Mmi.Categories = CheckedCategories(MmiCategories);
        s.Mmi.TargetLevel = MmiTargetBox.Text.Trim();
        s.Warnings.Enabled = WarningsEnabledBox.IsChecked == true;
        s.Warnings.IncludeOther = WarningsOtherBox.IsChecked == true;
        s.Rooms.Enabled = RoomsEnabledBox.IsChecked == true;
        s.Requirements.Enabled = RequirementsEnabledBox.IsChecked == true;
        s.Requirements.File = RequirementsFileBox.Text.Trim();
        return s;
    }

    private void Check_Click(object sender, RoutedEventArgs e)
    {
        ValidationSettings settings = Read();
        CheckButton.IsEnabled = false;
        CheckButton.Content = "Checking...";
        _revit.Run(app =>
        {
            List<ParameterCheckRow>? rows = null;
            string? error = null;
            try
            {
                if (app.ActiveUIDocument?.Document is not { } doc)
                    error = "No model is open.";
                else if (ElementSelector.DocumentKey(doc) != _docKey)
                    error = "The active model is not the one these settings were opened for. Switch back to it, or close " +
                            "Settings and open it again from the other model.";
                else
                    rows = ParameterCheck.Run(doc, settings, Path.GetDirectoryName(_loaded.ExpectedProjectPath));
            }
            catch (Exception ex) { error = ex.Message; }

            Dispatcher.Invoke(() =>
            {
                CheckButton.IsEnabled = true;
                CheckButton.Content = "Check parameters";
                CheckGrid.ItemsSource = rows;
                CheckGrid.Visibility = rows == null ? Visibility.Collapsed : Visibility.Visible;
                ShowProblems(error == null ? new List<string>() : new List<string> { error });
            });
        });
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ValidationSettings settings = Read();
        List<string> problems = settings.EditorProblems();
        if (problems.Count > 0)
        {
            ShowProblems(problems);
            return;
        }

        try
        {
            string path;
            if (SavingProject)
            {
                path = _loaded.ExpectedProjectPath!;
                ValidationSettings.SaveProject(path, _loaded.Global, settings, _loaded.ProjectJson);
            }
            else
            {
                path = _loaded.GlobalPath;
                ValidationSettings.SaveGlobal(settings);
            }
            _saved($"Settings saved to {path}.");
            Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowProblems(new List<string> { "Could not save the settings: " + ex.Message });
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void ShowProblems(List<string> problems)
    {
        ProblemsText.Text = string.Join("\n", problems);
        ProblemsText.Visibility = problems.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void FillCategories(WrapPanel panel, List<string> selected)
    {
        panel.Children.Clear();
        IEnumerable<(string Name, string Label)> extra = selected
            .Where(c => CommonCategories.All(k => k.Name != c))
            .Select(c => (c, c.StartsWith("OST_", StringComparison.Ordinal) ? c[4..] : c));
        foreach ((string name, string label) in CommonCategories.Concat(extra))
            panel.Children.Add(new CheckBox { Content = Literal(label), Tag = name, IsChecked = selected.Contains(name) });
    }

    private static List<string> CheckedCategories(WrapPanel panel) =>
        panel.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();

    private static List<string> SplitList(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static ComboBoxItem Choice(string label, object value) => new() { Content = label, Tag = value };

    /// <summary>
    /// Text shown exactly as written. A plain string as a RadioButton or CheckBox caption treats the first '_' as a
    /// keyboard-shortcut marker and hides it, so "MG_V02_TEST" would show as "MGV02_TEST".
    /// </summary>
    private static TextBlock Literal(string text) => new() { Text = text };

    private static void Select(ComboBox box, object value) =>
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, value));

    private static T Selected<T>(ComboBox box) => (T)((ComboBoxItem)box.SelectedItem).Tag;
}
