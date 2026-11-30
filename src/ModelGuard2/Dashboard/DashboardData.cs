using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>The level an issue's element is on, read from Revit after the scan.</summary>
public sealed record FloorInfo(string Name, double Elevation);
/// <summary>Everything the dashboard is built from. Plain data: no Revit objects, so it can be unit-tested.</summary>
public sealed record DashboardInput(ScanResult Scan, string ModelTitle, DateTimeOffset ScannedAt,
    double DurationSeconds, IReadOnlyDictionary<long, FloorInfo> Floors, IReadOnlyList<HistoryEntry> History,
    string? MmiTarget = null, RulesetSettings? Ruleset = null);

/// <summary>
/// The data the dashboard page reads. Each property becomes one snake_case list in the JSON (Rules -> "rules"); the
/// page's field names in Web/dashboard.html must match these record names.
/// </summary>
public sealed class DashboardModel
{
    [JsonIgnore] public ScanRow Scan { get; init; } = null!;
    /// <summary>The page reads every source as a list of rows, the scan included.</summary>
    [JsonPropertyName("scan")] public ScanRow[] ScanRows => new[] { Scan };
    [JsonIgnore] public ScoreRow Score { get; init; } = null!;
    /// <summary>The page reads the score as a list of rows.</summary>
    [JsonPropertyName("score")] public ScoreRow[] ScoreRows => new[] { Score };
    public List<CheckRow> Checks { get; init; } = new();
    public List<RuleRow> Rules { get; init; } = new();
    public List<CategoryRow> Categories { get; init; } = new();
    public List<MmiLevelRow> MmiLevels { get; init; } = new();
    public List<FireFlowRow> FireFlow { get; init; } = new();
    public List<FloorRow> Floors { get; init; } = new();
    public int FloorsUnplaced { get; init; }
    public List<HistoryRow> History { get; init; } = new();
    public List<IssueRow> Issues { get; init; } = new();
    public List<WinRow> Wins { get; init; } = new();
}

public sealed record ScoreRow(int? Score, int Threshold, bool Passes, int Critical, int Warning, int Info, string Ruleset);
/// <summary>One check row. Fixable says whether ModelGuard can fix this check at all (the pane's Fix button).</summary>
public sealed record CheckRow(string Id, string Name, string Group, string Severity, string FixLevel, int InScope, int Open, bool Fixable);
public sealed record ScanRow(string Model, string ScannedAt, double DurationS, string Scope,
    int ElementsScanned, int ElementsAffected, int? MmiTarget);
public sealed record RuleRow(string Rule, string Label, string Unit, string ScopeNote, string Note,
    int Checked, int Ok, int Issue, int Missing, int Unverified, int Open);
public sealed record CategoryRow(string Category, string Rule, int Checked, int Ok);
public sealed record MmiLevelRow(string Category, string Level, int Count);
public sealed record FireFlowRow(string WallRating, int Doors, int Rated, int Empty);
public sealed record FloorRow(string Level, double Elevation, int Order, bool BelowGround, int Fire, int Tfm, int Mmi);
public sealed record HistoryRow(string ScannedOn, int Affected, int Fire, int Tfm, int Mmi);
public sealed record IssueRow(int Key, string Rule, string RuleLabel, string Category, string Element,
    string ElementId, string Parameter, string Scope, string Current, string Problem, string Description,
    string Action, string Suggestion, string? SuggestedTfm, List<string> TfmParts, string Floor,
    bool CanSelect, bool CanFix, string FixBlocked, string Storage, string Win, string CheckId, string Severity);
public sealed record WinRow(string Id, string Type, string Category, string Rule, string RuleLabel,
    string Problem, string Floors, string Scope, int Count);

/// <summary>Turns a scan into the numbers the dashboard draws: counts per rule, category, floor and issue group.</summary>
public static class DashboardData
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static DashboardModel Build(DashboardInput input)
    {
        ScanResult scan = input.Scan;
        var ruleset = input.Ruleset ?? new RulesetSettings();
        var issues = scan.Issues.Where(i => ruleset.IsEnabled(i.CheckId)).ToList();
        var tallies = CheckTallies.From(scan.Summaries, issues, ruleset.IsEnabled);
        var result = HealthScore.Compute(tallies, ruleset.SeverityOf, ruleset.ScoreThreshold);
        if (!tallies.Any(t => CheckCatalogue.Find(t.CheckId)?.Level != CheckLevel.Model
                && t.InScope > 0 && HealthScore.Weight(ruleset.SeverityOf(t.CheckId)) > 0))
            result = result with { Score = null, Passes = false };
        var summaries = WithoutDisabled(scan, ruleset);
        var checkedElements = summaries.SelectMany(s => s.Checked).ToList();
        var groups = issues.GroupBy(i => (Rule: Rule(i.RuleName).Key, i.Category, i.ElementName,
                Problem: Problem(i), Scope: FixLevel(i)))
            .OrderByDescending(g => g.Sum(Weight)).ThenBy(g => g.Key.ElementName, StringComparer.Ordinal).ToList();
        var wins = groups.Select((g, index) => new WinRow("w" + (index + 1).ToString(Invariant),
            g.Key.ElementName, g.Key.Category, g.Key.Rule, Rule(g.First().RuleName).Label,
            g.Key.Problem, FloorRange(g, input.Floors), g.Key.Scope, g.Sum(Weight))).ToList();
        var winIds = new Dictionary<ModelIssue, string>(ReferenceEqualityComparer.Instance);
        for (int index = 0; index < groups.Count; index++)
            foreach (ModelIssue issue in groups[index])
                winIds[issue] = wins[index].Id;
        var placed = issues.Where(i => !i.IsCategoryIssue && input.Floors.ContainsKey(i.ElementId)).ToList();
        var floors = placed.GroupBy(i => input.Floors[i.ElementId].Name)
            .Select(g => new { Name = g.Key, Elevation = g.Min(i => input.Floors[i.ElementId].Elevation), Issues = g.ToList() })
            .OrderBy(g => g.Elevation).ThenBy(g => g.Name, StringComparer.Ordinal)
            .Select((g, index) => new FloorRow(g.Name, g.Elevation, index + 1, g.Elevation < 0,
                CountRule(g.Issues, "fire"), CountRule(g.Issues, "tfm"), CountRule(g.Issues, "mmi"))).ToList();
        return new DashboardModel
        {
            Score = new(result.Score, result.Threshold, result.Passes, result.Critical, result.Warning, result.Info, ruleset.Name),
            Checks = tallies.OrderByDescending(t => ruleset.SeverityOf(t.CheckId))
                .ThenByDescending(t => Math.Max(t.Failing - t.Accepted, 0))
                .ThenBy(t => t.CheckId, StringComparer.Ordinal)
                .Select(t =>
                {
                    var check = CheckCatalogue.Find(t.CheckId);
                    int open = Math.Max(t.Failing - t.Accepted, 0);
                    // The pane shows a Fix button only for a check ModelGuard can fix and that still has findings.
                    return new CheckRow(t.CheckId, check?.Name ?? t.CheckId, check?.Group ?? "Other",
                        ruleset.SeverityOf(t.CheckId).ToString(), check?.FixLevel.ToString() ?? "Guided",
                        t.InScope, open, FixProviders.For(t.CheckId) != null && open > 0);
                }).ToList(),
            Scan = new(input.ModelTitle, Iso(input.ScannedAt), Math.Round(input.DurationSeconds, 1), scan.ScopeSummary,
                checkedElements.Count > 0 ? checkedElements.Select(c => c.ElementId).Distinct().Count() : summaries.Sum(s => s.ElementsChecked),
                Affected(issues, checkedElements), MmiLevel.Parse(input.MmiTarget)),
            Rules = summaries.Select(s => BuildRule(s, issues)).ToList(),
            Categories = summaries.SelectMany(s => s.Checked.GroupBy(c => c.Category)
                .Select(g => new CategoryRow(g.Key, Rule(s.RuleName).Key, g.Count(), g.Count(c => Verified(s, issues, c)))))
                .OrderBy(c => c.Category, StringComparer.Ordinal).ToList(),
            MmiLevels = summaries.Where(s => Rule(s.RuleName).Key == "mmi").SelectMany(s => s.Checked)
                // Allowed levels below the delivery target count too: the chart shows how far from the target they are.
                .Where(c => c.Passed || c.Context == CheckedElement.AllowedValue).GroupBy(c => (c.Category, c.Value))
                .Select(g => new MmiLevelRow(g.Key.Category, g.Key.Value, g.Count()))
                .OrderBy(r => r.Category, StringComparer.Ordinal).ThenBy(r => r.Level, Comparer<string>.Create(CompareLevels)).ToList(),
            FireFlow = summaries.Where(s => Rule(s.RuleName).Key == "fire").SelectMany(s => s.Checked)
                .Where(c => c.Context != null).GroupBy(c => c.Context == "" ? "Unknown rating" : c.Context!)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new FireFlowRow(g.Key, g.Count(), g.Count(c => c.Passed), g.Count(c => !c.Passed))).ToList(),
            Floors = floors,
            FloorsUnplaced = issues.Count(i => !i.IsCategoryIssue && !input.Floors.ContainsKey(i.ElementId)),
            History = input.History.OrderBy(h => h.ScannedAt).Select(h => new HistoryRow(Iso(h.ScannedAt), h.Affected, h.Fire, h.Tfm, h.Mmi)).ToList(),
            // Key = the issue's index in the full scan, which the window uses to select or fix it; hidden issues keep theirs.
            Issues = scan.Issues.Select((i, index) => (Issue: i, Index: index)).Where(x => ruleset.IsEnabled(x.Issue.CheckId))
                .Select(x => BuildIssue(x.Issue, x.Index, input.Floors, winIds[x.Issue], ruleset)).ToList(),
            Wins = wins
        };
    }

    /// <summary>
    /// The rule summaries as the ruleset sees them: an element that failed only checks the ruleset switched off counts
    /// as passing, so the cards, categories, fire doors and history agree with the issue list and the score.
    /// </summary>
    private static List<RuleSummary> WithoutDisabled(ScanResult scan, RulesetSettings ruleset)
    {
        var onlyDisabled = scan.Issues.GroupBy(i => (i.RuleName, i.ElementId))
            .Where(g => g.All(i => !ruleset.IsEnabled(i.CheckId))).Select(g => g.Key).ToHashSet();
        if (onlyDisabled.Count == 0)
            return scan.Summaries;
        bool Hidden(RuleSummary s, CheckedElement c) => !c.Passed && onlyDisabled.Contains((s.RuleName, c.ElementId));
        return scan.Summaries.Select(s => !s.Checked.Any(c => Hidden(s, c)) ? s : new RuleSummary
        {
            RuleName = s.RuleName, ElementsChecked = s.ElementsChecked, IssueCount = s.IssueCount, Note = s.Note, Covers = s.Covers,
            Checked = s.Checked.Select(c => Hidden(s, c) ? c with { Passed = true } : c).ToList()
        }).ToList();
    }

    /// <summary>
    /// Elements with at least one failed check, each counted once: a wall missing both TFM and MMI is one element.
    /// Without per-element results (older data), falls back to issue rows plus the size of category-wide issues.
    /// </summary>
    private static int Affected(IReadOnlyList<ModelIssue> issues, List<CheckedElement> checkedElements) =>
        checkedElements.Count > 0
            ? checkedElements.Where(c => !c.Passed).Select(c => c.ElementId).Distinct().Count()
            : issues.Where(i => !i.IsCategoryIssue && !i.IsUnverified).Select(i => i.ElementId).Distinct().Count()
              + issues.Where(i => i.IsCategoryIssue && !i.IsUnverified).Sum(i => i.ElementCount);

    /// <summary>
    /// Passing, and actually checked: when a rule's code list could not be read, its filled-in values were never
    /// verified, so they don't count as passing (they are the rule card's "Not verified").
    /// </summary>
    private static bool Verified(RuleSummary summary, IEnumerable<ModelIssue> issues, CheckedElement c) =>
        c.Passed && !(c.Value.Length > 0 && issues.Any(i => i.IsUnverified && i.RuleName == summary.RuleName));

    public static HistoryEntry HistoryEntryFor(DashboardModel model, DateTimeOffset scannedAt) =>
        new(scannedAt, model.Scan.ElementsAffected, Open(model, "fire"), Open(model, "tfm"), Open(model, "mmi"));

    public static string ToJson(DashboardModel model) => JsonSerializer.Serialize(model,
        new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });

    private static RuleRow BuildRule(RuleSummary summary, IEnumerable<ModelIssue> issues)
    {
        var rule = Rule(summary.RuleName);
        var matching = issues.Where(i => i.RuleName == summary.RuleName).ToList();
        int missing = matching.Where(i => !i.ParameterExists && !i.IsUnverified).Sum(Weight);
        int unverified = matching.Where(i => i.IsUnverified).Sum(i => i.ElementCount);
        int issue = matching.Count(i => i.ParameterExists && !i.IsUnverified);
        int open = issue + missing + unverified;
        // Passing elements, not "checked minus issue rows": one room can have two problems (no name and a duplicate number).
        int ok = summary.Checked.Count > 0 ? CheckedElement.Passing(summary, issues) : Math.Max(0, summary.ElementsChecked - open);
        // Elements with a known problem, each once (a room with two problems is one element). Counted from the issues,
        // not by subtraction: a TFM can be both malformed and not verified against an unreadable code list.
        int failing = summary.Checked.Count > 0
            ? matching.Where(i => i.ParameterExists && !i.IsUnverified && !i.IsCategoryIssue).Select(i => i.ElementId).Distinct().Count()
              + matching.Where(i => i.ParameterExists && !i.IsUnverified && i.IsCategoryIssue).Sum(i => i.ElementCount)
            : issue;
        return new(rule.Key, rule.Label, rule.Unit, summary.ElementsChecked.ToString("N0", Invariant) + " " + rule.Unit + " checked",
            summary.Note, summary.ElementsChecked, ok, failing, missing, unverified, open);
    }

    private static IssueRow BuildIssue(ModelIssue issue, int index, IReadOnlyDictionary<long, FloorInfo> floors, string win, RulesetSettings ruleset)
    {
        var rule = Rule(issue.RuleName);
        return new(index, rule.Key, rule.Label, issue.Category, issue.ElementName, issue.ElementIdText,
            issue.ParameterName, issue.ParameterScope, issue.CurrentValue, Problem(issue), issue.Description,
            issue.SuggestedAction, issue.SuggestionText, issue.Tfm?.Diagnosis.SuggestedTfm, Parts(issue.Tfm),
            !issue.IsCategoryIssue && floors.TryGetValue(issue.ElementId, out var floor) ? floor.Name : "",
            !issue.IsCategoryIssue, issue.ParameterExists && issue.FixBlockedReason == null,
            issue.FixBlockedReason ?? "", issue.StorageType, win, issue.CheckId, ruleset.SeverityOf(issue.CheckId).ToString());
    }

    private static List<string> Parts(TfmIssueDetails? tfm) => tfm == null ? new() : tfm.Parts.Select((part, index) =>
    {
        string change = tfm.Diagnosis.PartChanges.FirstOrDefault(c => c.Index == index) is { } c
            ? c.Suggested.Length > 0 ? $"  \u2192  should be '{c.Suggested}'" : "  \u2192  needs a value" : "";
        return $"{part.ParameterName}: {tfm.PartText(index)}{change}";
    }).ToList();

    private static string FloorRange(IEnumerable<ModelIssue> issues, IReadOnlyDictionary<long, FloorInfo> floors)
    {
        var names = issues.Where(i => !i.IsCategoryIssue && floors.ContainsKey(i.ElementId))
            .Select(i => floors[i.ElementId]).OrderBy(f => f.Elevation).ThenBy(f => f.Name, StringComparer.Ordinal)
            .Select(f => f.Name).Distinct(StringComparer.Ordinal).ToList();
        return names.Count switch { 0 => "", 1 => names[0], _ => names[0] + "–" + names[^1] };
    }

    private static string Problem(ModelIssue issue)
    {
        if (issue.IsUnverified) return "Code list not readable";
        // Revit warnings and rooms: the kind ("Duplicate elements", "Not enclosed") is the problem.
        if (issue.IsModelCheck) return issue.CurrentValue;
        if (issue.IsCategoryIssue) return "Parameter missing on category";
        if (!issue.ParameterExists) return "Parameter missing";
        return issue.Tfm?.Diagnosis.Problem switch
        {
            TfmProblem.Malformed => "TFM format wrong",
            TfmProblem.PartsMismatch => "TFM and parts differ",
            TfmProblem.PartMissing => "TFM part missing",
            _ => issue.CurrentValue.Trim().Length == 0 ? Rule(issue.RuleName).Label + " empty" : "Value not allowed"
        };
    }

    private static (string Key, string Label, string Unit) Rule(string name) => name switch
    {
        "Door fire rating" => ("fire", "Fire rating", "doors"),
        "TFM classification" => ("tfm", "TFM", "elements"),
        "MMI level" => ("mmi", "MMI", "elements"),
        "Revit warnings" => ("warnings", "Revit warnings", "warnings"),
        "Rooms" => ("rooms", "Rooms", "rooms"),
        _ => (name.ToLowerInvariant().Replace(' ', '_'), name, "elements")
    };

    private static int CompareLevels(string a, string b) =>
        int.TryParse(a, NumberStyles.Integer, Invariant, out int x) && int.TryParse(b, NumberStyles.Integer, Invariant, out int y)
            ? x.CompareTo(y) : StringComparer.Ordinal.Compare(a, b);
    private static string FixLevel(ModelIssue i) =>
        i.IsModelCheck ? "Model" : i.IsUnverified || !i.ParameterExists ? "Setup" : i.IsTypeParameter ? "Type" : "Instance";
    private static int Weight(ModelIssue i) => i.IsCategoryIssue || i.IsUnverified ? i.ElementCount : 1;
    private static int CountRule(IEnumerable<ModelIssue> issues, string key) => issues.Count(i => Rule(i.RuleName).Key == key);
    private static int Open(DashboardModel model, string key) => model.Rules.Where(r => r.Rule == key).Sum(r => r.Open);
    private static string Iso(DateTimeOffset date) => date.ToString("o", Invariant);
}
