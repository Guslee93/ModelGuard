using System.IO;
using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Findings from the M1 gate review (Claude code-review + Codex inspection), one test per fix.</summary>
public class M1ReviewFixTests
{
    private const string Tfm = "TFM classification";

    private static RuleSummary TfmSummary(int checkedCount = 50, IReadOnlyList<CheckedElement>? checkedElements = null) => new()
    {
        RuleName = Tfm, ElementsChecked = checkedCount, Covers = new[] { "CL-01", "CL-02", "CL-03" },
        Checked = checkedElements ?? Array.Empty<CheckedElement>()
    };

    // #1: a valid TFM whose only note is the PA 0805 system number is a project decision, not a format error.
    [Fact]
    public void SystemNumberNote_IsItsOwnWarningCheck()
    {
        Assert.Equal("CL-11", CheckIds.ForParameter(ParameterRuleKind.Tfm, ParameterOutcome.NeedsDecision));
        CheckDefinition check = CheckCatalogue.Find("CL-11")!;
        Assert.Equal((Severity.Warning, FixLevel.Guided), (check.Severity, check.FixLevel));
        Assert.Contains("CL-11", CheckIds.Covered(ParameterRuleKind.Tfm, hasCodeList: false, hasTarget: false));
    }

    // #2: an element whose parameter is missing or ambiguous couldn't be checked, so it is out of scope, not passing.
    [Fact]
    public void FoldedMissingParameter_LeavesScope()
    {
        var folded = ModelIssue.MissingFromCategory(Tfm, "Windows", "TFM", 20);
        IReadOnlyList<CheckTally> tallies = CheckTallies.From(new[] { TfmSummary() }, new[] { folded }, _ => true);

        Assert.Equal(30, tallies.Single(t => t.CheckId == "CL-01").InScope);
        Assert.Equal(new CheckTally("SET-01", 1, 1), tallies.Single(t => t.CheckId == "SET-01"));
    }

    [Fact]
    public void AmbiguousParameterOnOneElement_LeavesScope()
    {
        var ambiguous = new ModelIssue { RuleName = Tfm, CheckId = "SET-01", ElementId = 9, ParameterExists = true };
        Assert.Equal(49, CheckTallies.From(new[] { TfmSummary() }, new[] { ambiguous }, _ => true).Single(t => t.CheckId == "CL-02").InScope);
    }

    [Fact]
    public void SetupIssuesThatWereChecked_StayInScope()
    {
        // Unverified values (code list unreadable) and duplicate condition parameters were still checked for their rule.
        var unverified = ModelIssue.CodeListUnavailable(Tfm, "TFM", "x.csv", "file not found", 12);
        var condition = new ModelIssue { RuleName = Tfm, CheckId = "SET-01", ElementId = 5, ParameterExists = true, IsModelCheck = true };
        Assert.Equal(50, CheckTallies.From(new[] { TfmSummary() }, new[] { unverified, condition }, _ => true).Single(t => t.CheckId == "CL-01").InScope);
    }

    // #3: a number that is no severity must not silently drop a check out of the score.
    [Fact]
    public void UndefinedNumericSeverity_IsNamedProblem()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "CL-02": { "Severity": 999 } } } }""");
        Assert.Contains("Ruleset.Checks.CL-02.Severity: must be Critical, Warning or Info.", s.Validate());
    }

    // #4: an element that only fails a disabled check counts as passing everywhere on the page, not just in the score.
    [Fact]
    public void DisabledCheck_ElementCountsAsPassing()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(TfmSummary(2, new[] { new CheckedElement(7, "Doors", false, "x"), new CheckedElement(8, "Doors", true, "y") }));
        scan.Issues.Add(new ModelIssue { RuleName = Tfm, CheckId = "CL-03", ElementId = 7, ParameterExists = true, Category = "Doors", ElementName = "D1" });
        var ruleset = new RulesetSettings();
        ruleset.Checks["CL-03"] = new CheckOverride { Enabled = false };

        DashboardModel model = DashboardData.Build(new(scan, "M", DateTimeOffset.Now, 1, new Dictionary<long, FloorInfo>(), Array.Empty<HistoryEntry>(), Ruleset: ruleset));

        Assert.Equal(0, model.Scan.ElementsAffected);
        Assert.Equal(2, model.Rules[0].Ok);
        Assert.Equal(2, model.Categories.Single().Ok);
        Assert.Equal(100, model.Score.Score);
    }

    [Fact]
    public void ElementFailingAnEnabledCheckToo_StillFails()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(TfmSummary(1, new[] { new CheckedElement(7, "Doors", false, "x") }));
        scan.Issues.Add(new ModelIssue { RuleName = Tfm, CheckId = "CL-03", ElementId = 7, ParameterExists = true });
        scan.Issues.Add(new ModelIssue { RuleName = Tfm, CheckId = "CL-02", ElementId = 7, ParameterExists = true });
        var ruleset = new RulesetSettings();
        ruleset.Checks["CL-03"] = new CheckOverride { Enabled = false };

        Assert.Equal(1, DashboardData.Build(new(scan, "M", DateTimeOffset.Now, 1, new Dictionary<long, FloorInfo>(), Array.Empty<HistoryEntry>(), Ruleset: ruleset)).Scan.ElementsAffected);
    }

    // #6: the settings editor has no Ruleset fields, so a Ruleset problem must not block saving the fields it does have.
    [Fact]
    public void EditorProblems_LeaveOutTheRuleset()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "ScoreThreshold": 120, "Checks": { "CL02": {} } } }""");
        Assert.NotEmpty(s.Validate());
        Assert.DoesNotContain(s.EditorProblems(), p => p.StartsWith("Ruleset.", StringComparison.Ordinal));
    }

    // #8: check IDs are exact everywhere, also when a project file overlays a global one.
    [Fact]
    public void LowercaseProjectId_IsNotMergedIntoGlobalId()
    {
        var s = ValidationSettings.Parse(
            """{ "Ruleset": { "Checks": { "CL-02": { "Severity": "Warning" } } } }""",
            """{ "Ruleset": { "Checks": { "cl-02": { "Enabled": false } } } }""");
        Assert.Contains("Ruleset.Checks.cl-02: unknown check ID.", s.Validate());
        Assert.True(s.Ruleset.IsEnabled("CL-02"));
    }

    [Fact]
    public void OtherSectionNames_StillMergeIgnoringCase()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "ScoreThreshold": 80 } }""", """{ "ruleset": { "scorethreshold": 70 } }""");
        Assert.Equal(70, s.Ruleset.ScoreThreshold);
    }

    // #9: a settings file that can't be read for a moment (share offline, file locked mid-save) also falls back.
    [Fact]
    public void UnreadableFile_AfterValid_UsesLastValid()
    {
        var guard = new SettingsGuard();
        var good = new LoadedSettings(new ValidationSettings(), new ValidationSettings(), "g.json", null, null);
        guard.Load(@"C:\P\A.rvt", _ => good);

        GuardedSettings result = guard.Load(@"C:\P\A.rvt", _ => throw new IOException("The network path was not found."));

        Assert.Same(good, result.Settings);
        Assert.True(result.UsingLastValid);
    }

    // R04: a TFM check that didn't run must not count as passed (CheckStructure and CheckSystemNumber are off by default).
    [Theory]
    [InlineData(false, false, false, false, "CL-01")]
    [InlineData(true, true, false, false, "CL-01,CL-02,CL-03")]
    [InlineData(true, true, true, false, "CL-01,CL-02,CL-03,CL-11")]
    [InlineData(false, true, true, false, "CL-01")]
    [InlineData(true, true, true, true, "CL-01,CL-02,CL-03,CL-10,CL-11")]
    [InlineData(false, false, false, true, "CL-01,CL-10")]
    // MG2-R05: the structure check on but no part parameters named: the parts are never compared, so no CL-03.
    [InlineData(true, false, false, false, "CL-01,CL-02")]
    [InlineData(true, false, true, false, "CL-01,CL-02,CL-11")]
    public void TfmCoverage_FollowsWhatRan(bool structure, bool parts, bool systemNumber, bool codeList, string expected) =>
        Assert.Equal(expected.Split(','), CheckIds.CoveredTfm(structure, parts, systemNumber, codeList));

    // MG2-R01 (cap only): an open warning that isn't scored still means the model isn't at 100.
    [Fact]
    public void OpenUnscoredWarning_StillCapsAt99()
    {
        var tallies = new[] { new CheckTally("CL-01", 10, 0), new CheckTally("MH-02", 0, 2) };
        Assert.Equal(99, HealthScore.Compute(tallies, id => id == "MH-02" ? Severity.Warning : Severity.Critical, 90).Score);
    }

    [Fact]
    public void OpenInfo_DoesNotCap() =>
        Assert.Equal(100, HealthScore.Compute(new[] { new CheckTally("CL-01", 10, 0), new CheckTally("MM-02", 10, 4) },
            id => id == "MM-02" ? Severity.Info : Severity.Critical, 90).Score);

    // R02: setup problems mean the scan itself is unreliable, so they can't be switched off.
    [Fact]
    public void Setup_CannotBeDisabled()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "SET-01": { "Enabled": false } } } }""");
        Assert.True(s.Ruleset.IsEnabled("SET-01"));
        Assert.Contains("Ruleset.Checks.SET-01.Enabled: setup problems can't be switched off.", s.Validate());
    }

    [Fact]
    public void Setup_SeverityCanStillChange()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "SET-01": { "Severity": "Warning" } } } }""");
        Assert.DoesNotContain(s.Validate(), p => p.StartsWith("Ruleset.", StringComparison.Ordinal));
        Assert.Equal(Severity.Warning, s.Ruleset.SeverityOf("SET-01"));
    }

    // R03: a project folder that can't be reached (share offline) is not the same as a deleted project file.
    [Fact]
    public void ProjectFolderUnreachable_KeepsLastValid()
    {
        var guard = new SettingsGuard(folderExists: _ => false);
        var withProject = new LoadedSettings(new ValidationSettings(), new ValidationSettings(), "g.json", @"\\Mac\P\A.modelguard.json", @"\\Mac\P\A.modelguard.json");
        var globalOnly = new LoadedSettings(new ValidationSettings(), new ValidationSettings(), "g.json", null, @"\\Mac\P\A.modelguard.json");
        guard.Load(@"\\Mac\P\A.rvt", _ => withProject);

        GuardedSettings result = guard.Load(@"\\Mac\P\A.rvt", _ => globalOnly);

        Assert.Same(withProject, result.Settings);
        Assert.True(result.UsingLastValid);
        Assert.Contains("can't be reached", result.Problem);
    }

    [Fact]
    public void ProjectFileDeleted_UsesGlobalSettings()
    {
        var guard = new SettingsGuard(folderExists: _ => true);
        var withProject = new LoadedSettings(new ValidationSettings(), new ValidationSettings(), "g.json", @"C:\P\A.modelguard.json", @"C:\P\A.modelguard.json");
        var globalOnly = new LoadedSettings(new ValidationSettings(), new ValidationSettings(), "g.json", null, @"C:\P\A.modelguard.json");
        guard.Load(@"C:\P\A.rvt", _ => withProject);

        GuardedSettings result = guard.Load(@"C:\P\A.rvt", _ => globalOnly);

        Assert.Same(globalOnly, result.Settings);
        Assert.Null(result.Problem);
    }

    // #10: what the room and warning rules cover comes from the same mapping as their issues.
    [Fact]
    public void RoomAndWarningCoverage_FollowTheMapping()
    {
        Assert.Equal(Enum.GetValues<RoomProblemKind>().Select(CheckIds.ForRoom).Distinct().Order(), CheckIds.RoomChecks.Order());
        Assert.Equal(Enum.GetValues<WarningKind>().Select(CheckIds.ForWarning).Distinct().Order(), CheckIds.WarningChecks.Order());
    }
}
