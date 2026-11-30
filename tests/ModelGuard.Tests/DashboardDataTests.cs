using System.Globalization;
using System.Text.Json;
using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class DashboardDataTests
{
    private const string Fire = "Door fire rating";
    private const string Tfm = "TFM classification";
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 12, 0, 0, TimeSpan.FromHours(2));

    private static DashboardModel Build(ScanResult scan, Dictionary<long, FloorInfo>? floors = null) =>
        DashboardData.Build(new(scan, "Office", Now, 1.26, floors ?? new(), Array.Empty<HistoryEntry>()));

    [Fact]
    public void Empty_scan_has_empty_rows_and_serializes_the_page_contract()
    {
        var model = Build(new());
        Assert.Equal(0, model.Scan.ElementsScanned);
        Assert.Equal(0, model.Scan.ElementsAffected);
        Assert.Equal(1.3, model.Scan.DurationS);
        Assert.Equal(Now.ToString("o", CultureInfo.InvariantCulture), model.Scan.ScannedAt);
        Assert.Empty(model.Rules);
        Assert.Empty(model.Wins);
        Assert.Empty(model.Floors);
        Assert.Empty(model.FireFlow);
        Assert.Contains("\"mmi_target\":null", DashboardData.ToJson(model));
        Assert.Contains("\"elements_scanned\":0", DashboardData.ToJson(model));
    }

    [Fact]
    public void Folded_missing_and_unverified_counts_preserve_their_different_meanings()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new() { RuleName = Fire, ElementsChecked = 2 });
        scan.Summaries.Add(new() { RuleName = Tfm, ElementsChecked = 7 });
        scan.Issues.Add(ModelIssue.MissingFromCategory(Fire, "Doors", "Rating", 5));
        scan.Issues.Add(ModelIssue.CodeListUnavailable(Tfm, "TFM", "codes", "unreadable", 7));
        var model = Build(scan);
        Assert.Equal(9, model.Scan.ElementsScanned);
        Assert.Equal(5, model.Scan.ElementsAffected);
        Assert.Equal(5, model.Rules[0].Missing);
        Assert.Equal(0, model.Rules[0].Ok);
        Assert.Equal(7, model.Rules[1].Unverified);
        Assert.Equal("2 doors checked", model.Rules[0].ScopeNote);
        Assert.Equal(new HistoryEntry(Now, 5, 5, 7, 0), DashboardData.HistoryEntryFor(model, Now));
        Assert.Equal("Code list not readable", model.Issues[1].Problem);
    }

    [Fact]
    public void Wins_merge_types_split_fix_levels_and_use_floor_elevations()
    {
        var scan = new ScanResult();
        for (int id = 1; id <= 4; id++)
            scan.Issues.Add(new() { RuleName = Fire, ElementId = id, Category = "Doors", ElementName = "D1",
                ParameterExists = true, IsTypeParameter = id == 4 });
        var model = Build(scan, new() { [1] = new("04", 12), [2] = new("01", -3), [3] = new("02", 0) });
        Assert.Equal(2, model.Wins.Count);
        Assert.Equal(3, model.Wins[0].Count);
        Assert.Equal("01–04", model.Wins[0].Floors);
        Assert.Equal("Instance", model.Wins[0].Scope);
        Assert.Equal("Type", model.Wins[1].Scope);
        Assert.Equal(new[] { "01", "02", "04" }, model.Floors.Select(f => f.Level));
        Assert.Equal(new[] { 1, 2, 3 }, model.Floors.Select(f => f.Order));
        Assert.True(model.Floors[0].BelowGround);
        Assert.False(model.Floors[1].BelowGround);
        Assert.All(model.Floors, f => Assert.Equal(1, f.Fire));
        Assert.Equal(1, model.FloorsUnplaced);
        Assert.Equal(Enumerable.Range(0, 4), model.Issues.Select(i => i.Key));
        Assert.Equal(new[] { "w1", "w1", "w1", "w2" }, model.Issues.Select(i => i.Win));
    }

    [Fact]
    public void Checked_rows_drive_distinct_scan_count_categories_mmi_and_fire_flow()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new() { RuleName = Fire, ElementsChecked = 3, Checked = new[] {
            new CheckedElement(1, "Doors", true, "60", "60"),
            new CheckedElement(2, "Doors", false, "", ""),
            new CheckedElement(3, "Doors", false, "", null) } });
        scan.Summaries.Add(new() { RuleName = "MMI level", Checked = new[] {
            new CheckedElement(1, "Doors", true, "100"), new CheckedElement(2, "Doors", true, "20"),
            new CheckedElement(4, "Walls", false, "999") } });
        var model = Build(scan);
        Assert.Equal(4, model.Scan.ElementsScanned);
        Assert.Equal(new[] { "20", "100" }, model.MmiLevels.Select(r => r.Level));
        Assert.Equal(1, model.FireFlow.Single(r => r.WallRating == "Unknown rating").Empty);
        Assert.Equal(1, model.FireFlow.Single(r => r.WallRating == "60").Rated);
        Assert.Equal(new CategoryRow("Doors", "fire", 3, 1), model.Categories[0]);
    }

    [Fact]
    public void Issue_details_include_tfm_changes_and_snake_case_keys()
    {
        var scan = new ScanResult();
        scan.Issues.Add(new() { RuleName = Tfm, ElementId = 9, ParameterExists = true, FixBlockedReason = "Review",
            Tfm = new() { Parts = new[] { new TfmPartValue("Location", "", "Instance"), new TfmPartValue("System", "", "Missing") },
                Diagnosis = new(TfmProblem.PartsMismatch, "", "suggested", SuggestionSource.Parts,
                    new[] { new PartChange(0, "Location", "", "02"), new PartChange(1, "System", "", "") }) } });
        var model = Build(scan);
        var issue = Assert.Single(model.Issues);
        Assert.Equal("TFM and parts differ", issue.Problem);
        Assert.Equal("Location: (empty) (instance)  \u2192  should be '02'", issue.TfmParts[0]);
        Assert.Equal("System: (not found)  \u2192  needs a value", issue.TfmParts[1]);
        Assert.False(issue.CanFix);
        using var json = JsonDocument.Parse(DashboardData.ToJson(model));
        var row = json.RootElement.GetProperty("issues")[0];
        Assert.Equal("TFM", row.GetProperty("rule_label").GetString());
        Assert.Equal(2, row.GetProperty("tfm_parts").GetArrayLength());
        // The page reads every source as a list of rows, so the scan is a one-row list too.
        JsonElement scanRows = json.RootElement.GetProperty("scan");
        Assert.Equal(JsonValueKind.Array, scanRows.ValueKind);
        Assert.Equal("Office", scanRows[0].GetProperty("model").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("floors_unplaced").GetInt32()); // the issue has no level
    }

    [Fact]
    public void Unknown_rules_history_and_affected_elements_are_projected_consistently()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new() { RuleName = "Other Rule", ElementsChecked = 1000, Note = "Scope" });
        scan.Issues.Add(new() { RuleName = "Other Rule", ElementId = 1, ParameterExists = true });
        scan.Issues.Add(new() { RuleName = Fire, ElementId = 1, ParameterExists = true, CurrentValue = "bad" });
        var model = DashboardData.Build(new(scan, "Office", Now, 0, new Dictionary<long, FloorInfo>(),
            new[] { new HistoryEntry(Now, 2, 1, 1, 0), new HistoryEntry(Now.AddDays(-1), 3, 2, 1, 0) }));
        Assert.Equal(1, model.Scan.ElementsAffected);
        Assert.Equal("other_rule", model.Rules[0].Rule);
        Assert.Equal("1,000 elements checked", model.Rules[0].ScopeNote);
        Assert.Equal("Scope", model.Rules[0].Note);
        Assert.Equal(3, model.History[0].Affected);
    }

    [Fact]
    public void An_element_failing_two_rules_is_one_affected_element()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new() { RuleName = "TFM classification", ElementsChecked = 2,
            Checked = new[] { new CheckedElement(1, "Walls", false, ""), new CheckedElement(2, "Walls", false, "") } });
        scan.Summaries.Add(new() { RuleName = "MMI level", ElementsChecked = 2,
            Checked = new[] { new CheckedElement(1, "Walls", false, ""), new CheckedElement(2, "Walls", true, "300") } });
        scan.Issues.Add(ModelIssue.MissingFromCategory("TFM classification", "Walls", "TFM", 2));
        scan.Issues.Add(new() { RuleName = "MMI level", ElementId = 1, ParameterExists = true });
        Assert.Equal(2, Build(scan).Scan.ElementsAffected);
    }

    [Fact]
    public void Unverified_values_do_not_count_as_passing_per_category()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new() { RuleName = "TFM classification", ElementsChecked = 3, Checked = new[] {
            new CheckedElement(1, "Walls", true, "=AVD.008"), new CheckedElement(2, "Walls", true, "=AVD.009"),
            new CheckedElement(3, "Walls", false, "") } });
        scan.Issues.Add(new() { RuleName = "TFM classification", ElementId = 3, ParameterExists = true });
        scan.Issues.Add(ModelIssue.CodeListUnavailable("TFM classification", "TFM", "codes.csv", "file not found", 2));
        CategoryRow walls = Assert.Single(Build(scan).Categories);
        Assert.Equal(3, walls.Checked);
        Assert.Equal(0, walls.Ok);
    }
    private static ScanResult ScoreScan(int elementsChecked = 10)
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new RuleSummary { RuleName = Tfm, ElementsChecked = elementsChecked,
            Covers = new[] { "CL-01", "CL-02", "CL-03" } });
        scan.Issues.Add(new ModelIssue { RuleName = Tfm, CheckId = "CL-02", ElementId = 7,
            ParameterExists = true, Category = "Doors", ElementName = "D1" });
        return scan;
    }

    private static DashboardModel BuildScore(ScanResult scan, RulesetSettings? ruleset = null) =>
        DashboardData.Build(new(scan, "Office", Now, 1, new Dictionary<long, FloorInfo>(),
            Array.Empty<HistoryEntry>(), Ruleset: ruleset));

    [Fact]
    public void Build_FillsScore()
    {
        var score = BuildScore(ScoreScan()).Score;
        Assert.Equal(97, score.Score);
        Assert.True(score.Passes);
        Assert.Equal(1, score.Critical);
        Assert.Equal(0, score.Warning);
        Assert.Equal(90, score.Threshold);
    }

    [Fact]
    public void Build_ChecksSortedBySeverityThenOpen()
    {
        var model = BuildScore(ScoreScan());
        Assert.Equal(new[] { "CL-02", "CL-01", "SET-01", "CL-03" }, model.Checks.Select(c => c.Id));
        Assert.Equal(new CheckRow("CL-02", "TFM format", "Classification and coding", "Critical", "Auto", 10, 1, true), model.Checks[0]);
    }

    [Fact]
    public void CheckRow_FixableOnlyForProvidersWithOpenFindings()
    {
        // CL-02 is one of the three checks ModelGuard can fix; CL-03 is not.
        DashboardModel withOpen = BuildScore(ScoreScan());
        Assert.True(withOpen.Checks.Single(c => c.Id == "CL-02").Fixable);

        // Nothing to fix means no Fix button, even for a check that could be fixed.
        var noFindings = ScoreScan();
        noFindings.Issues.Clear();
        Assert.False(BuildScore(noFindings).Checks.Single(c => c.Id == "CL-02").Fixable);

        // A check ModelGuard cannot fix never gets a Fix button.
        var otherCheck = ScoreScan();
        otherCheck.Issues.Clear();
        otherCheck.Issues.Add(new ModelIssue { RuleName = Tfm, CheckId = "CL-03", ElementId = 8,
            ParameterExists = true, Category = "Doors", ElementName = "D2" });
        Assert.False(BuildScore(otherCheck).Checks.Single(c => c.Id == "CL-03").Fixable);

        Assert.Contains("\"fixable\":true", DashboardData.ToJson(withOpen));
    }

    [Fact]
    public void Build_DisabledCheckHidden()
    {
        var ruleset = new RulesetSettings();
        ruleset.Checks["CL-02"] = new CheckOverride { Enabled = false };
        var model = BuildScore(ScoreScan(), ruleset);
        Assert.DoesNotContain(model.Checks, c => c.Id == "CL-02");
        Assert.Empty(model.Issues);
        Assert.Empty(model.Wins);
        Assert.Equal(100, model.Score.Score);
        Assert.Empty(model.Floors);
        Assert.Equal(0, model.FloorsUnplaced);
        Assert.Equal(0, model.Scan.ElementsAffected);
        Assert.Equal(0, model.Rules[0].Open);
    }

    [Fact]
    public void Build_DisabledCheck_KeepsKeysPointingAtTheScan()
    {
        // The window looks a row's Key up in the full scan to select or fix it, so hiding an issue must not shift keys.
        var scan = ScoreScan();
        scan.Issues.Insert(0, new ModelIssue { RuleName = Tfm, CheckId = "CL-03", ElementId = 5, ParameterExists = true });
        var ruleset = new RulesetSettings();
        ruleset.Checks["CL-03"] = new CheckOverride { Enabled = false };

        IssueRow row = Assert.Single(BuildScore(scan, ruleset).Issues);

        Assert.Equal(1, row.Key);
        Assert.Same(scan.Issues[row.Key], scan.Issues.Single(i => i.CheckId == "CL-02"));
    }

    [Fact]
    public void Build_SeverityOverrideChangesScore()
    {
        var ruleset = new RulesetSettings();
        ruleset.Checks["CL-02"] = new CheckOverride { Severity = Severity.Info };
        var model = BuildScore(ScoreScan(), ruleset);
        Assert.Equal(100, model.Score.Score);
        Assert.Equal(0, model.Score.Critical);
        Assert.Equal(1, model.Score.Info);
        Assert.Equal("Info", model.Checks.Single(c => c.Id == "CL-02").Severity);
    }

    [Fact]
    public void Build_IssueRowCarriesCheckAndSeverity()
    {
        var issue = BuildScore(ScoreScan()).Issues[0];
        Assert.Equal("CL-02", issue.CheckId);
        Assert.Equal("Critical", issue.Severity);
    }

    [Fact]
    public void Build_ThresholdAndNameFromRuleset()
    {
        var score = BuildScore(ScoreScan(), new RulesetSettings { ScoreThreshold = 98, Name = "Demo" }).Score;
        Assert.Equal(97, score.Score);
        Assert.False(score.Passes);
        Assert.Equal(98, score.Threshold);
        Assert.Equal("Demo", score.Ruleset);
    }

    [Fact]
    public void Build_EmptyScan_HasNoScore()
    {
        var score = BuildScore(new ScanResult()).Score;
        Assert.Null(score.Score);
        Assert.False(score.Passes);
    }

    [Fact]
    public void Build_NothingInScope_HasNoScore()
    {
        var scan = ScoreScan(0);
        scan.Issues.Clear();
        Assert.Null(BuildScore(scan).Score.Score);
    }

    [Fact]
    public void Build_WarningsOnly_HasNoScore()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new RuleSummary { RuleName = "Revit warnings", ElementsChecked = 0,
            Covers = new[] { "MH-01", "MH-02" } });
        scan.Issues.Add(new ModelIssue { RuleName = "Revit warnings", CheckId = "MH-01", ElementId = 1 });
        var score = BuildScore(scan).Score;
        Assert.Null(score.Score);
        Assert.Equal(1, score.Warning);
    }

    [Fact]
    public void Json_HasScoreAndChecks()
    {
        string json = DashboardData.ToJson(BuildScore(ScoreScan()));
        Assert.Contains("\"score\":[{", json);
        Assert.Contains("\"checks\":[", json);
        Assert.Contains("\"check_id\":\"CL-02\"", json);
        Assert.Contains("\"ruleset\":\"\"", json);
    }
}
