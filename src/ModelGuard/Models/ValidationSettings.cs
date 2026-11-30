using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ModelGuard.Models;

/// <summary>
/// Project requirements for the validation rules. ModelGuard never invents requirements: everything it checks is
/// declared here. Global settings live in ModelGuard.settings.json next to the DLL; a model can override them with
/// "&lt;model name&gt;.modelguard.json" next to it (see docs/SETTINGS.md).
/// </summary>
public class ValidationSettings
{
    /// <summary>Newest settings format this build reads. Files with a higher SchemaVersion are refused, not half-read.</summary>
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    /// <summary>Which elements every rule looks at (phase and design option). Shared by all rules.</summary>
    public ScanScopeSettings Scope { get; set; } = new();
    public DoorFireRatingSettings DoorFireRating { get; set; } = new();
    public TfmRuleSettings Tfm { get; set; } = new();
    public MmiRuleSettings Mmi { get; set; } = new();
    /// <summary>Revit's own warnings that the BEP cares about (duplicates, overlaps). Off by default.</summary>
    public WarningsRuleSettings Warnings { get; set; } = new();
    /// <summary>Room placement, boundaries, numbers and names. Off by default.</summary>
    public RoomRuleSettings Rooms { get; set; } = new();
    /// <summary>The project's property requirements table (from the BIM-egenskapsmatrise). Off while no file is set.</summary>
    public RequirementsSettings Requirements { get; set; } = new();
    /// <summary>What the "Before delivery" check compares against. Empty values skip that check.</summary>
    public DeliverySettings Delivery { get; set; } = new();
    /// <summary>Which catalogue checks run, their severity, and the health score needed to pass. Empty = catalogue defaults.</summary>
    public RulesetSettings Ruleset { get; set; } = new();

    public static string FilePath =>
        Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "ModelGuard.settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Settings are hand-written: "tfm" means Tfm, and a misspelled name is an error rather than silently ignored.
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Project settings file for a model: "&lt;model name&gt;.modelguard.json" in the model's folder. Null when the model
    /// has no local folder (unsaved, cloud or Revit Server), in which case only the global settings apply.
    /// </summary>
    public static string? ProjectFilePath(string? modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath) || modelPath.Contains("://") || !Path.IsPathRooted(modelPath))
            return null;
        string? folder = Path.GetDirectoryName(modelPath);
        return string.IsNullOrEmpty(folder)
            ? null
            : Path.Combine(folder, Path.GetFileNameWithoutExtension(modelPath) + ".modelguard.json");
    }

    /// <summary>
    /// Loads the global settings (writing a default file on first run so the user can edit it), with the model's
    /// project file on top if it exists.
    /// </summary>
    /// <param name="modelPath">The model's path; for a workshared local copy, the central model's path.</param>
    public static LoadedSettings Load(string? modelPath)
    {
        if (!File.Exists(FilePath))
            File.WriteAllText(FilePath, Serialize(new ValidationSettings()));

        string? projectPath = ProjectFilePath(modelPath);
        bool hasProject = projectPath != null && File.Exists(projectPath);
        try
        {
            string globalJson = File.ReadAllText(FilePath);
            string? projectJson = hasProject ? File.ReadAllText(projectPath!) : null;
            ValidationSettings settings = Parse(globalJson, projectJson, FilePath, projectPath ?? "");
            ValidationSettings global = hasProject ? Parse(globalJson, null, FilePath) : Copy(settings);
            return new LoadedSettings(settings, global, FilePath, hasProject ? projectPath : null, projectPath, projectJson);
        }
        catch (JsonException ex)
        {
            string files = hasProject ? $"{FilePath}\n{projectPath}" : FilePath;
            throw new InvalidOperationException($"Settings are not valid:\n{files}\n\n{ex.Message}", ex);
        }
    }

    /// <summary>
    /// Global settings with project settings on top. Objects are merged key by key, so a project file only needs the
    /// values that differ; any other value (including a whole list) replaces the global one.
    /// </summary>
    public static ValidationSettings Parse(string globalJson, string? projectJson,
        string globalSource = "global settings", string projectSource = "project settings")
    {
        JsonObject merged = ParseObject(globalJson, globalSource);
        if (projectJson != null)
            MergeInto(merged, ParseObject(projectJson, projectSource));
        return (merged.Deserialize<ValidationSettings>(JsonOptions) ?? new ValidationSettings()).Normalize();
    }

    /// <summary>
    /// Replaces nulls from the file ("AllowedValues": null) with empty values, so rules never meet a null section or
    /// list. A null list means "none", which for AllowedValues means any value is accepted.
    /// </summary>
    private ValidationSettings Normalize()
    {
        Scope ??= new ScanScopeSettings();
        Scope.Phase ??= "";
        DoorFireRating ??= new DoorFireRatingSettings();
        DoorFireRating.ParameterName ??= "";
        DoorFireRating.HostWallParameterName ??= "";
        DoorFireRating.TypeNameContains ??= new List<string>();
        DoorFireRating.NotRatedValues ??= new List<string>();
        DoorFireRating.ExcludeFamilyNameContains ??= new List<string>();
        Tfm ??= new TfmRuleSettings();
        Tfm.ApprovedCodesFile ??= "";
        Tfm.LocationParameter ??= "";
        Tfm.SystemParameter ??= "";
        Tfm.ComponentTypeParameter ??= "";
        Tfm.LocationDigits ??= new List<int> { 2, 6 };
        Tfm.AllowedLocations ??= new List<string>();
        Tfm.AllowedLocations.RemoveAll(v => v == null);
        Tfm.ApprovedSystemNumbers ??= new List<string>();
        Tfm.ApprovedSystemNumbers.RemoveAll(v => v == null);
        Mmi ??= new MmiRuleSettings();
        foreach (ParameterRuleSettings rule in new ParameterRuleSettings[] { Tfm, Mmi })
        {
            rule.ParameterName ??= "";
            rule.Categories ??= new List<string>();
        }
        Mmi.AllowedValues ??= new List<string>();
        Mmi.TargetLevel ??= "";
        Warnings ??= new WarningsRuleSettings();
        Rooms ??= new RoomRuleSettings();
        Requirements ??= new RequirementsSettings();
        Requirements.File ??= "";
        Requirements.EmptyValues ??= new List<string>();
        Delivery ??= new DeliverySettings();
        Delivery.FileNamePattern ??= "";
        Delivery.SheetNumberPattern ??= "";
        Delivery.BuildingIds ??= new List<string>();
        Ruleset ??= new();
        Ruleset.Name ??= "";
        Ruleset.Checks ??= new();
        foreach (string key in Ruleset.Checks.Where(p => p.Value == null).Select(p => p.Key).ToList())
            Ruleset.Checks.Remove(key);
        // A null entry ("AllowedValues": [null]) means nothing; dropping it keeps rules and Validate from crashing.
        foreach (List<string> list in new[] { DoorFireRating.TypeNameContains, DoorFireRating.NotRatedValues,
                     DoorFireRating.ExcludeFamilyNameContains, Tfm.Categories, Mmi.Categories, Mmi.AllowedValues })
            list.RemoveAll(v => v == null);
        Requirements.EmptyValues.RemoveAll(v => v == null);
        Delivery.BuildingIds.RemoveAll(v => v == null);
        // Numbers are accepted for enums ("DesignOptions": 1), so a number with no name would reach the rules and the form.
        RequireDefined(Scope.DesignOptions, "Scope.DesignOptions");
        RequireDefined(DoorFireRating.Scope, "DoorFireRating.Scope");
        RequireDefined(Tfm.CodeMatch, "Tfm.CodeMatch");
        return this;
    }

    private static void RequireDefined<T>(T value, string name) where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new InvalidOperationException($"Settings value {name} is {value}, which is not one of: " +
                                                $"{string.Join(", ", Enum.GetNames<T>())}.");
    }

    private static JsonObject ParseObject(string json, string source)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions
                { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Settings file is not valid JSON:\n{source}\n\n{ex.Message}", ex);
        }

        if (node is not JsonObject obj)
            throw new InvalidOperationException($"Settings file must contain a JSON object ({{ ... }}):\n{source}");
        if (FindKey(obj, nameof(SchemaVersion)) is { } versionKey && obj[versionKey] is JsonValue v && v.TryGetValue(out int version) && version > CurrentSchemaVersion)
            throw new InvalidOperationException($"Settings file has SchemaVersion {version}, but this ModelGuard reads up to " +
                                                $"{CurrentSchemaVersion}. Update ModelGuard:\n{source}");
        return obj;
    }

    private static void MergeInto(JsonObject target, JsonObject overlay, string path = "")
    {
        // Check IDs under Ruleset.Checks are data, not setting names: "cl-02" must stay a separate (unknown) key.
        bool exactKeys = string.Equals(path, "Ruleset.Checks", StringComparison.OrdinalIgnoreCase);
        foreach ((string key, JsonNode? value) in overlay.ToList())
        {
            // Names match ignoring case, like the deserializer, so "tfm" in a project file overrides "Tfm".
            string targetKey = exactKeys ? key : FindKey(target, key) ?? key;
            if (value is JsonObject child && target[targetKey] is JsonObject existing)
                MergeInto(existing, child, path.Length == 0 ? targetKey : path + "." + targetKey);
            else
                target[targetKey] = value?.DeepClone();
        }
    }

    private static string? FindKey(JsonObject obj, string key) =>
        obj.Select(p => p.Key).FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads settings from JSON. Sections missing from older files keep their defaults.</summary>
    public static ValidationSettings Parse(string json) =>
        (JsonSerializer.Deserialize<ValidationSettings>(json, JsonOptions) ?? new ValidationSettings()).Normalize();

    public static string Serialize(ValidationSettings settings) => JsonSerializer.Serialize(settings, JsonOptions);

    public static ValidationSettings Copy(ValidationSettings settings) => Parse(Serialize(settings));

    /// <summary>Writes the global file in full.</summary>
    public static void SaveGlobal(ValidationSettings settings) => File.WriteAllText(FilePath, Serialize(settings));

    /// <summary>Writes a project file holding only what differs from the global settings, so later global changes still apply.</summary>
    public static void SaveProject(string path, ValidationSettings global, ValidationSettings edited, string? existingProjectJson) =>
        File.WriteAllText(path, ProjectJson(global, edited, existingProjectJson));

    /// <summary>
    /// Project file content: SchemaVersion plus every value in <paramref name="edited"/> that differs from
    /// <paramref name="global"/>. Values the existing project file already sets are kept even when they equal the
    /// global ones: setting a value there pins it, so later global changes don't reach this project.
    /// </summary>
    public static string ProjectJson(ValidationSettings global, ValidationSettings edited, string? existingProjectJson = null)
    {
        JsonObject? pinned = existingProjectJson == null ? null : ParseObject(existingProjectJson, "project settings");
        JsonObject diff = Diff(ToObject(global), ToObject(edited), pinned);
        var result = new JsonObject { ["SchemaVersion"] = CurrentSchemaVersion };
        foreach ((string key, JsonNode? value) in diff.ToList())
        {
            if (key == nameof(SchemaVersion))
                continue;
            diff.Remove(key);
            result[key] = value;
        }
        return result.ToJsonString(JsonOptions);
    }

    private static JsonObject ToObject(ValidationSettings settings) => (JsonObject)JsonSerializer.SerializeToNode(settings, JsonOptions)!;

    private static JsonObject Diff(JsonObject baseline, JsonObject edited, JsonObject? pinned)
    {
        var diff = new JsonObject();
        foreach ((string key, JsonNode? value) in edited)
        {
            JsonNode? old = baseline[key];
            string? pinnedKey = pinned == null ? null : FindKey(pinned, key);
            // A section the project file sets to null replaces the global one with defaults, so keep the whole section pinned.
            if (value is JsonObject && pinnedKey != null && pinned![pinnedKey] is null)
                diff[key] = value.DeepClone();
            else if (value is JsonObject child && old is JsonObject oldChild)
            {
                JsonObject sub = Diff(oldChild, child, pinnedKey == null ? null : pinned![pinnedKey] as JsonObject);
                if (sub.Count > 0)
                    diff[key] = sub;
            }
            else if (pinnedKey != null || !JsonNode.DeepEquals(old, value))
                diff[key] = value?.DeepClone();
        }
        return diff;
    }

    /// <summary>Problems that would make a rule check nothing or the wrong thing. Empty = OK to save.</summary>
    public List<string> Validate()
    {
        var problems = new List<string>();
        if (DoorFireRating.Enabled)
        {
            if (string.IsNullOrWhiteSpace(DoorFireRating.ParameterName))
                problems.Add("Door fire rating: enter the door parameter name.");
            if (DoorFireRating.Scope == FireRatingScope.HostWallFireRated && string.IsNullOrWhiteSpace(DoorFireRating.HostWallParameterName))
                problems.Add("Door fire rating: enter the wall parameter that holds the wall's rating.");
            if (DoorFireRating.Scope == FireRatingScope.TypeNameContains && !DoorFireRating.TypeNameContains.Any(k => !string.IsNullOrWhiteSpace(k)))
                problems.Add("Door fire rating: enter at least one type name keyword.");
        }
        ValidateParameterRule("TFM", Tfm, problems);
        if (Tfm.Enabled && Tfm.CheckStructure)
        {
            string[] parts = { Tfm.LocationParameter, Tfm.SystemParameter, Tfm.ComponentTypeParameter };
            if (parts.Any(string.IsNullOrWhiteSpace) && !parts.All(string.IsNullOrWhiteSpace))
                problems.Add("TFM: enter all three part parameters (location, system, component type), or none.");
            if (Tfm.LocationDigits.Count == 0 || Tfm.LocationDigits.Any(d => d <= 0))
                problems.Add("TFM: location digits must be one or more positive numbers, e.g. 2 or 6.");
            // Only checked while the system number check is on, so an old entry can't block saving.
            if (Tfm.CheckSystemNumber)
                foreach (string number in Tfm.ApprovedSystemNumbers.Select(n => n.Trim())
                             .Where(n => n.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(n, @"^\d{4}\.\d{3}(?:\.\d{2,3})?$")))
                    problems.Add($"TFM: approved system number '{number}' should look like 2330.002.");
        }
        ValidateParameterRule("MMI", Mmi, problems);
        foreach (string duplicate in Mmi.AllowedValues.GroupBy(v => v.Trim()).Where(g => g.Count() > 1).Select(g => g.Key))
            problems.Add($"MMI: '{duplicate}' is listed more than once in the allowed values.");
        string target = Mmi.TargetLevel.Trim();
        if (Mmi.Enabled && target.Length > 0)
        {
            if (MmiLevel.Parse(target) == null)
                problems.Add($"MMI: the delivery target '{target}' is not a level number, e.g. 400.");
            else if (Mmi.AllowedValues.Count > 0 && !Mmi.AllowedValues.Any(v => v.Trim() == target))
                problems.Add($"MMI: the delivery target '{target}' is not one of the allowed values.");
        }
        if (Requirements.Enabled && string.IsNullOrWhiteSpace(Requirements.File))
            problems.Add("Requirements: choose the requirements file, or switch the check off.");
        foreach ((string label, string pattern) in new[] { ("file name", Delivery.FileNamePattern), ("sheet number", Delivery.SheetNumberPattern) })
            if (pattern.Trim().Length > 0 && !IsValidPattern(pattern.Trim()))
                problems.Add($"Before delivery: the {label} pattern is not a valid regular expression.");
        if (Delivery.ToleranceM <= 0)
            problems.Add("Before delivery: the coordinate tolerance must be more than 0 m.");
        foreach ((string key, CheckOverride check) in Ruleset.Checks)
        {
            if (CheckCatalogue.Find(key) == null)
                problems.Add($"Ruleset.Checks.{key}: unknown check ID.");
            // Numbers are accepted for enums ("Severity": 2); one that is no severity would weigh nothing in the score.
            if (check.Severity is { } severity && !Enum.IsDefined(severity))
                problems.Add($"Ruleset.Checks.{key}.Severity: must be Critical, Warning or Info.");
            if (key == CheckIds.Setup && check.Enabled == false)
                problems.Add($"Ruleset.Checks.{key}.Enabled: setup problems can't be switched off.");
        }
        if (Ruleset.ScoreThreshold < 0 || Ruleset.ScoreThreshold > 100)
            problems.Add($"Ruleset.ScoreThreshold: must be 0–100, was {Ruleset.ScoreThreshold}.");
        return problems;
    }

    /// <summary>
    /// The problems the settings editor blocks saving on. The Ruleset has no fields there and is saved as it was loaded,
    /// so its problems are left to the dashboard, which names them on every scan.
    /// </summary>
    public List<string> EditorProblems() => Validate().Where(p => !p.StartsWith("Ruleset.", StringComparison.Ordinal)).ToList();

    private static bool IsValidPattern(string pattern)
    {
        try
        {
            _ = new System.Text.RegularExpressions.Regex(pattern);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void ValidateParameterRule(string label, ParameterRuleSettings rule, List<string> problems)
    {
        if (!rule.Enabled)
            return;
        if (string.IsNullOrWhiteSpace(rule.ParameterName))
            problems.Add($"{label}: enter the parameter name.");
        if (rule.Categories.Count == 0)
            problems.Add($"{label}: choose at least one category.");
        foreach (string category in rule.Categories.Where(c => !c.StartsWith("OST_", StringComparison.Ordinal)))
            problems.Add($"{label}: '{category}' is not a Revit category name (they start with OST_, e.g. OST_Walls).");
    }
}

/// <summary>Settings in effect for one scan, and where they came from.</summary>
/// <param name="ProjectPath">The project file that was applied, or null if none exists.</param>
/// <param name="ExpectedProjectPath">Where a project file for this model would go; null if the model has no local folder.</param>
/// <param name="Global">The global settings alone, without the project file (the base a project file is saved against).</param>
/// <param name="ProjectJson">The project file's text as loaded, so saving keeps the values it pins.</param>
public record LoadedSettings(ValidationSettings Settings, ValidationSettings Global, string GlobalPath, string? ProjectPath,
    string? ExpectedProjectPath, string? ProjectJson = null)
{
    public string Describe() => ProjectPath != null
        ? $"Settings: {Path.GetFileName(ProjectPath)} (project) on top of {GlobalPath}"
        : ExpectedProjectPath != null
            ? $"Settings: {GlobalPath}. No project file; create {Path.GetFileName(ExpectedProjectPath)} next to the model to override."
            : $"Settings: {GlobalPath}. This model has no local folder, so only global settings apply.";
}

/// <summary>Which design options are scanned. Elements outside any design option (main model) are always scanned.</summary>
public enum DesignOptionScope
{
    /// <summary>Only elements that are not in any design option.</summary>
    MainModelOnly,
    /// <summary>Main model plus the primary option of each option set (what Revit shows by default).</summary>
    MainAndPrimary,
    /// <summary>Every option, including secondary ones. Expect duplicate-looking issues.</summary>
    All
}

/// <summary>
/// The scan scope, evaluated against one phase. See docs/SCAN-SCOPE.md for the full decision table.
/// New elements and elements without phases are always scanned; elements demolished in an earlier phase
/// or created in a later phase never are.
/// </summary>
public class ScanScopeSettings
{
    /// <summary>Phase name to evaluate against. Empty = the last phase in the project.</summary>
    public string Phase { get; set; } = "";
    public bool IncludeExisting { get; set; } = true;
    public bool IncludeDemolished { get; set; } = false;
    /// <summary>Elements created and demolished in the same phase.</summary>
    public bool IncludeTemporary { get; set; } = false;
    public DesignOptionScope DesignOptions { get; set; } = DesignOptionScope.MainAndPrimary;
}

public enum FireRatingScope
{
    /// <summary>Only doors hosted in a wall whose Fire Rating has a value.</summary>
    HostWallFireRated,
    /// <summary>Every door in the model (explicit project decision).</summary>
    AllDoors,
    /// <summary>Doors whose family or type name contains one of TypeNameContains.</summary>
    TypeNameContains
}

public class DoorFireRatingSettings
{
    public bool Enabled { get; set; } = true;
    public string ParameterName { get; set; } = "Fire Rating";
    public FireRatingScope Scope { get; set; } = FireRatingScope.HostWallFireRated;
    public string HostWallParameterName { get; set; } = "Fire Rating";
    public List<string> TypeNameContains { get; set; } = new() { "EI", "Fire" };
    /// <summary>
    /// Values that mean "not rated" (compared ignoring case and surrounding spaces). A wall with one of these does not
    /// require a rated door; a door with one of these in a rated wall is reported.
    /// </summary>
    public List<string> NotRatedValues { get; set; } = new() { "NR", "N/A", "-", "0", "Ingen", "None" };
    /// <summary>
    /// Door families never checked, matched as part of the family name ignoring case (e.g. "Opening" for cased
    /// openings). Empty by default: an opening in a fire wall usually still needs a rated closure, so excluding
    /// one is a deliberate project decision.
    /// </summary>
    public List<string> ExcludeFamilyNameContains { get; set; } = new();

    public bool IsExcludedFamily(string familyName) =>
        ExcludeFamilyNameContains.Any(k => !string.IsNullOrWhiteSpace(k) &&
                                           familyName.Contains(k.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>True if the value is a real fire rating: not empty and not one of <see cref="NotRatedValues"/>.</summary>
    public bool IsRated(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !NotRatedValues.Any(n => string.Equals(n.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase));
}

public class ParameterRuleSettings
{
    public bool Enabled { get; set; } = true;
    public string ParameterName { get; set; } = "";
    /// <summary>BuiltInCategory names, e.g. "OST_Walls".</summary>
    public List<string> Categories { get; set; } = new() { "OST_Walls", "OST_Doors", "OST_Windows", "OST_Floors", "OST_Roofs" };
}

public class TfmRuleSettings : ParameterRuleSettings
{
    public TfmRuleSettings() => ParameterName = "TFM";

    /// <summary>
    /// The project's approved codes (one per line; see docs/SETTINGS.md). Empty = only check that a value is filled in.
    /// A relative path is taken from the model's folder.
    /// </summary>
    public string ApprovedCodesFile { get; set; } = "";
    public CodeMatch CodeMatch { get; set; } = CodeMatch.Exact;

    /// <summary>
    /// Check that TFM has the NS 3457-7 / PA 0805 form (++03=2420.008%AVD.008) and explain what is wrong.
    /// Off = only check that TFM is filled in (and on the code list).
    /// </summary>
    public bool CheckStructure { get; set; }

    /// <summary>The parameters TFM is put together from. All three empty = parts are not compared.</summary>
    public string LocationParameter { get; set; } = "";
    public string SystemParameter { get; set; } = "";
    public string ComponentTypeParameter { get; set; } = "";

    /// <summary>Allowed digit counts for the location (BEP Bygg-ID = 2, PA 0805 building number = 6).</summary>
    public List<int> LocationDigits { get; set; } = new() { 2, 6 };

    /// <summary>Allowed locations, e.g. the BEP's Bygg-IDs "01".."09". Empty = any location.</summary>
    public List<string> AllowedLocations { get; set; } = new();

    /// <summary>Warn when a 2xxx system number isn't .001 (PA 0805 2.2.1.2). Needs CheckStructure.</summary>
    public bool CheckSystemNumber { get; set; }

    /// <summary>System numbers the project has decided on, e.g. "2330.002". Not warned about.</summary>
    public List<string> ApprovedSystemNumbers { get; set; } = new();

    /// <summary>The three part parameter names, in TFM order, or null if none are set.</summary>
    [JsonIgnore]
    public IReadOnlyList<string>? PartParameters =>
        new[] { LocationParameter, SystemParameter, ComponentTypeParameter }.All(string.IsNullOrWhiteSpace)
            ? null
            : new[] { LocationParameter.Trim(), SystemParameter.Trim(), ComponentTypeParameter.Trim() };

    public TfmFormat Format() => new()
    {
        LocationDigits = LocationDigits.ToArray(),
        AllowedLocations = AllowedLocations.Select(l => l.Trim()).Where(l => l.Length > 0).ToArray(),
        CheckSystemNumber = CheckSystemNumber,
        ApprovedSystemNumbers = ApprovedSystemNumbers.Select(n => n.Trim()).Where(n => n.Length > 0).ToArray()
    };
}

public class MmiRuleSettings : ParameterRuleSettings
{
    public MmiRuleSettings() => ParameterName = "MMI";

    /// <summary>Accepted MMI levels. Empty list = any non-empty value is accepted.</summary>
    public List<string> AllowedValues { get; set; } = new() { "000", "100", "200", "300", "350", "400", "450", "500", "600", "650", "700" };

    /// <summary>
    /// Level the next delivery requires, e.g. "400" for working drawings or "500" for FDV handover (BEP 12).
    /// Elements with a lower level are reported. Empty = no target.
    /// </summary>
    public string TargetLevel { get; set; } = "";
}

public class WarningsRuleSettings
{
    public bool Enabled { get; set; }
    /// <summary>Also report warnings of kinds ModelGuard doesn't group (one row each). Off: they are only counted.</summary>
    public bool IncludeOther { get; set; }
}

public class RoomRuleSettings
{
    public bool Enabled { get; set; }
}

public class RequirementsSettings
{
    public bool Enabled { get; set; }
    /// <summary>CSV requirements table (see docs/REQUIREMENTS.md). A relative path is taken from the model's folder.</summary>
    public string File { get; set; } = "";
    /// <summary>Values that count as "not filled in", compared ignoring case and surrounding spaces.</summary>
    public List<string> EmptyValues { get; set; } = new() { "NR", "N/A", "-", "Ingen", "None" };
}

public class DeliverySettings
{
    /// <summary>Regular expression the model's file name must match, e.g. ^\d{2}_[A-Z]_.+$ (BEP 14.1). Empty = skip.</summary>
    public string FileNamePattern { get; set; } = "";
    /// <summary>Valid Bygg-IDs, the part of the file name before the first '_'. Empty = any.</summary>
    public List<string> BuildingIds { get; set; } = new();
    /// <summary>Regular expression every sheet number must match (DAK manual). Empty = skip.</summary>
    public string SheetNumberPattern { get; set; } = "";
    /// <summary>Shared coordinates of the project base point (the BEP's local zero, BEP 4), in metres. Null = that axis is not checked.</summary>
    public double? BasePointNorthM { get; set; }
    public double? BasePointEastM { get; set; }
    public double? BasePointElevationM { get; set; }
    public double ToleranceM { get; set; } = 0.01;
}

/// <summary>The project's choice of checks: which run, how serious each is, and the score needed to pass.</summary>
public class RulesetSettings
{
    public string Name { get; set; } = "";
    public int ScoreThreshold { get; set; } = 90;
    public Dictionary<string, CheckOverride> Checks { get; set; } = new();

    /// <summary>Checks run unless their exact ID is disabled.</summary>
    public bool IsEnabled(string checkId) =>
        // Setup problems mean the scan itself is unreliable, so they always count (Validate reports an attempt to switch them off).
        checkId == CheckIds.Setup || (Checks.TryGetValue(checkId, out var check) ? check?.Enabled ?? true : true);

    /// <summary>The override severity, catalogue default, or Warning for an unknown ID.</summary>
    public Severity SeverityOf(string checkId) =>
        (Checks.TryGetValue(checkId, out var check) ? check?.Severity : null)
        ?? CheckCatalogue.Find(checkId)?.Severity ?? Severity.Warning;
}

/// <summary>Optional changes to a check's enabled state and severity.</summary>
public class CheckOverride
{
    public bool? Enabled { get; set; }
    public Severity? Severity { get; set; }
}
