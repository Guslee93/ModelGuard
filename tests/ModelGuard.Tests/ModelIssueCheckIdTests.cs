using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

public class ModelIssueCheckIdTests
{
    private static ModelIssue Missing(long id) => new() { RuleName = "TFM classification", ElementId = id, ParameterExists = false, CheckId = CheckIds.Setup };
    private static ModelIssue Malformed(long id) => new() { RuleName = "TFM classification", ElementId = id, ParameterExists = true, CheckId = "CL-02" };

    [Fact]
    public void FoldMissing_SetsSetupCheckId()
    {
        IReadOnlyList<ModelIssue> folded = ModelIssue.FoldMissing(new[] { Missing(1), Missing(2), Missing(3) }, 3, "TFM classification", "Doors", "TFM");

        ModelIssue issue = Assert.Single(folded);
        Assert.Equal(CheckIds.Setup, issue.CheckId);
        Assert.Equal(3, issue.ElementCount);
    }

    [Fact]
    public void FoldMissing_KeepsEachIssuesCheckIdWhenNotFolded()
    {
        IReadOnlyList<ModelIssue> kept = ModelIssue.FoldMissing(new[] { Missing(1), Malformed(2) }, 2, "TFM classification", "Doors", "TFM");

        Assert.Equal(new[] { CheckIds.Setup, "CL-02" }, kept.Select(i => i.CheckId));
    }

    [Fact]
    public void MissingFromCategory_IsSetup() =>
        Assert.Equal(CheckIds.Setup, ModelIssue.MissingFromCategory("MMI level", "Walls", "MMI", 12).CheckId);

    [Fact]
    public void CodeListUnavailable_IsSetup() =>
        Assert.Equal(CheckIds.Setup, ModelIssue.CodeListUnavailable("TFM classification", "TFM", "x.csv", "file not found", 3).CheckId);

    [Fact]
    public void CheckId_DefaultsToEmpty() => Assert.Equal("", new ModelIssue().CheckId);

    [Fact]
    public void RuleSummary_CoversDefaultsToEmpty() => Assert.Empty(new RuleSummary().Covers);

    [Fact]
    public void CsvExport_LastColumnIsCheck()
    {
        var context = new ExportContext("M", "", new DateTime(2026, 10, 26), "", "All rules");
        string[] lines = IssueCsvExporter.ToCsv(new[] { Malformed(7) }, context, ";").Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.EndsWith(";Check", lines[0]);
        Assert.EndsWith(";CL-02", lines[1]);
    }
}
