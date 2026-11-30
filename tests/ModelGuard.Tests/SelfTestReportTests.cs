using System.Globalization;
using System.Text.Json;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class SelfTestReportTests
{
    private static readonly DateTimeOffset At = new(2026, 10, 27, 14, 5, 0, TimeSpan.FromHours(1));

    private static SelfTestIsolate Isolate(string checkId = "CL-02", double own = 0.4,
        int targets = 47, string? error = null) =>
        new(checkId, targets, 0, false, own, 12.34, new[] { "Walls" }, error);

    private static SelfTestReport Report(params SelfTestIsolate[] isolates) =>
        new("CD/ARK:1", At, 2.34, 85, 47, new Dictionary<string, int> { ["CL-02"] = 47 },
            isolates, Array.Empty<string>(), Array.Empty<string>());

    [Fact]
    public void Lines_AllPass()
    {
        var report = Report(Isolate("RM-01"), Isolate("FR-01", own: 0.99));

        Assert.All(report.Lines(), line => Assert.True(line.Pass));
        Assert.True(report.Passed);
        Assert.Equal(5, report.Lines().Count);
        Assert.Equal(new[] { "scan", "isolate RM-01", "isolate FR-01", "user views unchanged", "overrides cleared" },
            report.Lines().Select(line => line.Name));
        Assert.Equal("47 issues in 2.3 s, score 85", report.Lines()[0].Detail);
        Assert.Equal("unchanged", report.Lines()[3].Detail);
        Assert.Equal("none left", report.Lines()[4].Detail);
    }

    [Fact]
    public void Lines_SlowIsolateFails()
    {
        var report = Report(Isolate(own: 1.0));

        Assert.False(report.Lines()[1].Pass);
        Assert.False(report.Passed);
    }

    [Fact]
    public void Lines_ErrorFails()
    {
        var report = Report(Isolate(targets: 0, error: "boom"));

        Assert.False(report.Lines()[1].Pass);
        Assert.Equal("boom", report.Lines()[1].Detail);
        Assert.False(report.Passed);
    }

    [Fact]
    public void Lines_NothingToIsolatePasses()
    {
        var report = Report(Isolate(own: 3.0, targets: 0));

        Assert.True(report.Lines()[1].Pass);
        Assert.Equal("nothing to isolate", report.Lines()[1].Detail);
        Assert.True(report.Passed);
    }

    [Fact]
    public void Lines_ViewChangesAndLeftOverridesFail()
    {
        var report = Report() with { UserViewChanges = new[] { "View 1 changed" }, LeftOverrides = new[] { "Filter 1" } };

        Assert.False(report.Lines()[1].Pass);
        Assert.Equal("View 1 changed", report.Lines()[1].Detail);
        Assert.False(report.Lines()[2].Pass);
        Assert.Equal("Filter 1", report.Lines()[2].Detail);
        Assert.False(report.Passed);
    }

    [Fact]
    public void Lines_IsolateDetail()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var report = Report(Isolate() with { Selected = true, Skipped = 2 }) with { Score = null };

            Assert.Equal("47 elements, own work 0.40 s, total 12.3 s, selected: yes, 2 skipped",
                report.Lines()[1].Detail);
            Assert.Equal("47 issues in 2.3 s, score –", report.Lines()[0].Detail);
            Assert.Equal("47 elements, own work 0.40 s, total 12.3 s, selected: no",
                Report(Isolate()).Lines()[1].Detail);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void Json_HasShape()
    {
        var report = Report(Isolate());
        using var document = JsonDocument.Parse(report.ToJson());
        var root = document.RootElement;

        Assert.Equal(13, root.EnumerateObject().Count());
        Assert.Equal(report.Model, root.GetProperty("model").GetString());
        Assert.Equal(At, root.GetProperty("at").GetDateTimeOffset());
        Assert.EndsWith("+01:00", root.GetProperty("at").GetString());
        Assert.Equal(2.34, root.GetProperty("scan_seconds").GetDouble());
        Assert.Equal(85, root.GetProperty("score").GetInt32());
        Assert.Equal(47, root.GetProperty("issues").GetInt32());
        Assert.Equal(47, root.GetProperty("issues_per_check").GetProperty("CL-02").GetInt32());
        var isolate = root.GetProperty("isolates")[0];
        Assert.Equal(8, isolate.EnumerateObject().Count());
        Assert.Equal("CL-02", isolate.GetProperty("check_id").GetString());
        Assert.Equal(47, isolate.GetProperty("targets").GetInt32());
        Assert.Equal(0, isolate.GetProperty("skipped").GetInt32());
        Assert.False(isolate.GetProperty("selected").GetBoolean());
        Assert.Equal(0.4, isolate.GetProperty("own_work_seconds").GetDouble());
        Assert.Equal(12.34, isolate.GetProperty("total_seconds").GetDouble());
        Assert.Equal("Walls", isolate.GetProperty("filters")[0].GetString());
        Assert.Equal(JsonValueKind.Null, isolate.GetProperty("error").ValueKind);
        Assert.Equal(0, root.GetProperty("user_view_changes").GetArrayLength());
        Assert.Equal(0, root.GetProperty("left_overrides").GetArrayLength());
        Assert.True(root.GetProperty("passed").GetBoolean());
        var scan = root.GetProperty("lines")[0];
        Assert.Equal(3, scan.EnumerateObject().Count());
        Assert.Equal("scan", scan.GetProperty("name").GetString());
        Assert.True(scan.GetProperty("pass").GetBoolean());
        Assert.Equal(report.Lines()[0].Detail, scan.GetProperty("detail").GetString());
        using var nullScore = JsonDocument.Parse((report with { Score = null }).ToJson());
        Assert.Equal(JsonValueKind.Null, nullScore.RootElement.GetProperty("score").ValueKind);
    }

    // ---- the two fix-batch lines

    /// <summary>A fix-batch measurement that behaved exactly as it should.</summary>
    private static SelfTestFixBatch GoodBatch() =>
        new(CheckId: "CL-02", Planned: 48, Submitted: 46, StaleRows: 1, Applied: 45, Skipped: 1, Errors: 0,
            ReadBackOk: 45, UntickedUnchanged: 2, UntickedTotal: 2, RestoredOk: 45,
            StaleRowOutcome: "Skipped", StaleRowUnchanged: true, RolledBack: true, Seconds: 3.2, Problem: null);

    /// <summary>A full-size batch measurement that behaved exactly as it should.</summary>
    private static SelfTestBatchTiming GoodTiming() =>
        new(CheckId: "CL-02", Submitted: 2718, Applied: 2718, Skipped: 0, Errors: 0,
            RolledBack: true, Seconds: 41.0, Problem: null);

    private static SelfTestLine BatchLine(SelfTestFixBatch batch) =>
        (Report() with { FixBatch = batch }).Lines().Single(line => line.Name == "fix-batch CL-02");

    private static SelfTestLine TimingLine(SelfTestBatchTiming timing) =>
        (Report() with { FixBatchTiming = timing }).Lines().Single(line => line.Name == "fix-batch-size CL-02");

    [Fact]
    public void NoFixBatch_NoLine()
    {
        var report = Report(Isolate());

        Assert.DoesNotContain(report.Lines(), line => line.Name.StartsWith("fix-batch"));
        Assert.Equal(4, report.Lines().Count);
        Assert.True(report.Passed);
    }

    [Fact]
    public void FixBatch_AllGood_Passes()
    {
        var report = Report(Isolate()) with { FixBatch = GoodBatch() };

        SelfTestLine line = report.Lines().Single(l => l.Name == "fix-batch CL-02");
        Assert.True(line.Pass);
        Assert.True(report.Passed);
        Assert.Equal(
            "planned 48, submitted 46 (1 stale), applied 45, skipped 1, errors 0, read back 45/45, " +
            "unticked unchanged 2/2, restored 45/45, rolled back, 3.2 s", line.Detail);
    }

    [Fact]
    public void FixBatch_StaleRowApplied_Fails()
    {
        // The planted row must be skipped, not written.
        SelfTestLine line = BatchLine(GoodBatch() with { StaleRowOutcome = "Applied" });

        Assert.False(line.Pass);
    }

    [Fact]
    public void FixBatch_OtherRowSkippedInsteadOfStale_Fails()
    {
        // A different row being skipped must not count: the planted row's own outcome is what matters.
        SelfTestLine line = BatchLine(GoodBatch() with { StaleRowOutcome = "Applied", Skipped = 1 });

        Assert.False(line.Pass);
    }

    [Fact]
    public void FixBatch_StaleValueChanged_Fails()
    {
        // The stale row was skipped, but its value in the model was not the one the preview showed.
        SelfTestLine line = BatchLine(GoodBatch() with { StaleRowUnchanged = false });

        Assert.False(line.Pass);
    }

    [Fact]
    public void FixBatch_NotRestored_Fails()
    {
        // The rollback did not put the applied rows back.
        SelfTestLine line = BatchLine(GoodBatch() with { RestoredOk = 44 });

        Assert.False(line.Pass);
    }

    [Fact]
    public void FixBatch_NotRolledBack_Fails()
    {
        SelfTestLine line = BatchLine(GoodBatch() with { RolledBack = false });

        Assert.False(line.Pass);
        Assert.Contains("not rolled back", line.Detail);
    }

    [Fact]
    public void FixBatch_Problem_Fails()
    {
        SelfTestLine line = BatchLine(GoodBatch() with { Problem = "only 40 rows to work with" });

        Assert.False(line.Pass);
        Assert.Contains("only 40 rows to work with", line.Detail);
    }

    [Fact]
    public void FixBatch_ErrorsOrWrongCounts_Fail()
    {
        Assert.False(BatchLine(GoodBatch() with { Errors = 1 }).Pass);
        Assert.False(BatchLine(GoodBatch() with { Skipped = 2 }).Pass);
        Assert.False(BatchLine(GoodBatch() with { Applied = 44 }).Pass);
        Assert.False(BatchLine(GoodBatch() with { ReadBackOk = 44 }).Pass);
        Assert.False(BatchLine(GoodBatch() with { UntickedUnchanged = 1 }).Pass);
    }

    [Fact]
    public void BatchTiming_AllGood_Passes()
    {
        var report = Report(Isolate()) with { FixBatchTiming = GoodTiming() };

        SelfTestLine line = report.Lines().Single(l => l.Name == "fix-batch-size CL-02");
        Assert.True(line.Pass);
        Assert.True(report.Passed);
        Assert.Equal("2,718 of 2,718 rows applied in 41.0 s (rolled back)", line.Detail);
    }

    [Fact]
    public void BatchTiming_Over60s_Fails()
    {
        Assert.False(TimingLine(GoodTiming() with { Seconds = 60.1 }).Pass);
        Assert.True(TimingLine(GoodTiming() with { Seconds = 60.0 }).Pass);
    }

    [Fact]
    public void BatchTiming_Empty_Fails()
    {
        // An empty batch must not pass as a timing.
        Assert.False(TimingLine(GoodTiming() with { Submitted = 0, Applied = 0 }).Pass);
    }

    [Fact]
    public void BatchTiming_RowsSkipped_Fails()
    {
        Assert.False(TimingLine(GoodTiming() with { Skipped = 1 }).Pass);
        Assert.False(TimingLine(GoodTiming() with { Errors = 1 }).Pass);
        Assert.False(TimingLine(GoodTiming() with { Applied = 2717 }).Pass);
    }

    [Fact]
    public void BatchTiming_NotRolledBack_Fails()
    {
        Assert.False(TimingLine(GoodTiming() with { RolledBack = false }).Pass);
    }

    [Fact]
    public void BatchTiming_Problem_Fails()
    {
        Assert.False(TimingLine(GoodTiming() with { Problem = "the batch was refused" }).Pass);
    }

    [Fact]
    public void Json_CarriesTheFixBatchNumbers()
    {
        var report = Report(Isolate()) with { FixBatch = GoodBatch(), FixBatchTiming = GoodTiming() };

        using var document = JsonDocument.Parse(report.ToJson());
        var root = document.RootElement;

        var batch = root.GetProperty("fix_batch");
        Assert.Equal("CL-02", batch.GetProperty("check_id").GetString());
        Assert.Equal(48, batch.GetProperty("planned").GetInt32());
        Assert.Equal(46, batch.GetProperty("submitted").GetInt32());
        Assert.Equal(45, batch.GetProperty("applied").GetInt32());
        Assert.Equal("Skipped", batch.GetProperty("stale_row_outcome").GetString());
        Assert.True(batch.GetProperty("rolled_back").GetBoolean());
        Assert.Equal(JsonValueKind.Null, batch.GetProperty("problem").ValueKind);

        var timing = root.GetProperty("fix_batch_timing");
        Assert.Equal(2718, timing.GetProperty("submitted").GetInt32());
        Assert.Equal(41.0, timing.GetProperty("seconds").GetDouble());

        Assert.Contains(root.GetProperty("lines").EnumerateArray(),
            line => line.GetProperty("name").GetString() == "fix-batch CL-02");
    }

    [Fact]
    public void FileName_SanitizesAndFormats()
    {
        Assert.Equal("CD_ARK_1-20261027-1405.json", SelfTestReport.FileName("CD/ARK:1", At));
        Assert.StartsWith("model-", SelfTestReport.FileName("  ", At));
        Assert.StartsWith("model-", SelfTestReport.FileName("", At));
    }

    [Fact]
    public void ChecksFrom_ParsesAndDefaults()
    {
        Assert.Equal(new[] { "CL-02", "FR-01", "MM-01" },
            SelfTestReport.ChecksFrom("cl-02, FR-01\n# comment RM-01\nmm-01;CL-02"));
        Assert.Equal(new[] { "CL-02", "FR-01", "MM-01" },
            SelfTestReport.ChecksFrom(" \t# ignored\r\n cl-02\tFR-01\vmm-01;cl-02"));
        foreach (string? text in new string?[] { null, "", "# only a comment", " \t,;\n" })
            Assert.Equal(SelfTestReport.DefaultChecks, SelfTestReport.ChecksFrom(text));
    }
}
