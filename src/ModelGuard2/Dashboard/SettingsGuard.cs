using System.IO;
using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>The settings a scan uses, and why they are not simply the files on disk.</summary>
/// <param name="Problem">What is wrong with the files on disk, or null when they were used as they are.</param>
/// <param name="UsingLastValid">True when the last valid settings for this model were used instead.</param>
public sealed record GuardedSettings(LoadedSettings Settings, string? Problem, bool UsingLastValid);

/// <summary>
/// Keeps the dashboard working while someone edits a settings file. A file that doesn't parse, or a Ruleset with a
/// named problem (an unknown check ID, a threshold outside 0–100), doesn't stop the scan: the last settings that
/// were valid for the same model are used, and the problem is reported. Revit-free, so it is unit-tested.
/// </summary>
public sealed class SettingsGuard
{
    private LoadedSettings? _lastValid;
    private string? _lastValidModel;
    private readonly Func<string, bool> _folderExists;

    /// <param name="folderExists">Whether a folder can be reached; Directory.Exists unless a test replaces it.</param>
    public SettingsGuard(Func<string, bool>? folderExists = null) => _folderExists = folderExists ?? Directory.Exists;

    /// <param name="modelPath">The path settings are looked up for (as ValidationSettings.Load takes it).</param>
    /// <param name="load">Loads the settings; throws InvalidOperationException when a file is not valid, IOException when unreadable.</param>
    /// <exception cref="InvalidOperationException">A file is not valid and there are no valid settings for this model yet.</exception>
    public GuardedSettings Load(string? modelPath, Func<string?, LoadedSettings> load)
    {
        bool haveLastValid = _lastValid != null && _lastValidModel == modelPath;
        LoadedSettings loaded;
        try
        {
            loaded = load(modelPath);
        }
        // Not valid, or not readable for the moment (a share offline, a file locked while an editor saves it).
        catch (Exception ex) when (haveLastValid && ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return new GuardedSettings(_lastValid!, ex.Message, UsingLastValid: true);
        }

        // A project file that was in use and is now "not there": File.Exists also says no when its folder is offline.
        // Only a folder that can still be reached means the file was really removed, and then the global settings apply.
        if (haveLastValid && _lastValid!.ProjectPath is { } lastProject && loaded.ProjectPath == null &&
            Path.GetDirectoryName(lastProject) is { } folder && !_folderExists(folder))
            return new GuardedSettings(_lastValid, $"The project settings folder can't be reached: {folder}", UsingLastValid: true);

        // Only the Ruleset is guarded here: other problems are the settings editor's to report, as they were before.
        List<string> problems = loaded.Settings.Validate().Where(p => p.StartsWith("Ruleset.", StringComparison.Ordinal)).ToList();
        if (problems.Count == 0)
        {
            _lastValid = loaded;
            _lastValidModel = modelPath;
            return new GuardedSettings(loaded, null, UsingLastValid: false);
        }

        string problem = string.Join(" ", problems);
        if (haveLastValid)
            return new GuardedSettings(_lastValid!, problem, UsingLastValid: true);
        // Nothing valid to fall back on: run every check at its catalogue default rather than not at all.
        loaded.Settings.Ruleset = new RulesetSettings();
        return new GuardedSettings(loaded, problem, UsingLastValid: false);
    }
}
