using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class CheckTalliesTests
{
    private static RuleSummary Tfm(int count = 50) => new RuleSummary
    {
        RuleName = "TFM classification", ElementsChecked = count,
        Covers = new[] { "CL-01", "CL-02", "CL-03" }
    };

    [Fact]
    public void CoveredCheckWithNoIssues_PassesFully()
    {
        Assert.Equal(new[] { new CheckTally("CL-01", 50, 0), new("CL-02", 50, 0),
            new("CL-03", 50, 0), new("SET-01", 1, 0) }, CheckTallies.From([Tfm()], [], _ => true));
    }

    [Fact]
    public void SameElementTwiceInOneCheck_CountsOnce()
    {
        var tallies = CheckTallies.From([Tfm()], [new ModelIssue { CheckId = "CL-02", ElementId = 7 },
            new ModelIssue { CheckId = "CL-02", ElementId = 7 }], _ => true);
        Assert.Equal(new CheckTally("CL-02", 50, 1), Assert.Single(tallies, t => t.CheckId == "CL-02"));
    }

    [Fact]
    public void SameElementInTwoChecks_CountsInEach()
    {
        var tallies = CheckTallies.From([Tfm()], [new ModelIssue { CheckId = "CL-01", ElementId = 7 },
            new ModelIssue { CheckId = "CL-02", ElementId = 7 }], _ => true);
        Assert.Equal(new CheckTally("CL-01", 50, 1), Assert.Single(tallies, t => t.CheckId == "CL-01"));
        Assert.Equal(new CheckTally("CL-02", 50, 1), Assert.Single(tallies, t => t.CheckId == "CL-02"));
    }

    [Fact]
    public void FoldedIssue_CountsEveryElement()
    {
        var tallies = CheckTallies.From([], [new ModelIssue { CheckId = "CL-01", ElementCount = 300 }], _ => true);
        Assert.Equal(new CheckTally("CL-01", 300, 300), Assert.Single(tallies, t => t.CheckId == "CL-01"));
    }

    [Fact]
    public void FoldedAndSingleIssues_Add()
    {
        var tallies = CheckTallies.From([], [new ModelIssue { CheckId = "CL-01", ElementCount = 3 },
            new ModelIssue { CheckId = "CL-01", ElementId = 8 },
            new ModelIssue { CheckId = "CL-01", ElementId = 9 }], _ => true);
        Assert.Equal(new CheckTally("CL-01", 5, 5), Assert.Single(tallies, t => t.CheckId == "CL-01"));
    }

    [Fact]
    public void SetupIssue_ScoresAsFailedModelCheck()
    {
        Assert.Equal(new CheckTally("SET-01", 1, 1), Assert.Single(CheckTallies.From([],
            [new ModelIssue { CheckId = "SET-01", ElementCount = 120 }], _ => true)));
    }

    [Fact]
    public void SetupAlwaysPresent()
    {
        Assert.Equal(new CheckTally("SET-01", 1, 0), Assert.Single(CheckTallies.From([], [], _ => true)));
    }

    [Fact]
    public void DisabledCheck_IsLeftOut()
    {
        Assert.Equal(new[] { new CheckTally("CL-01", 50, 0), new("CL-02", 50, 0), new("SET-01", 1, 0) },
            CheckTallies.From([Tfm()], [], id => id != "CL-03"));
    }

    [Fact]
    public void DisabledSetup_IsLeftOut()
    {
        Assert.Empty(CheckTallies.From([], [], id => id != "SET-01"));
    }

    [Fact]
    public void UncoveredIssue_StillTallied()
    {
        var tallies = CheckTallies.From([], [new ModelIssue { CheckId = "MH-02", ElementId = 4 }], _ => true);
        Assert.Equal(new CheckTally("MH-02", 1, 1), Assert.Single(tallies, t => t.CheckId == "MH-02"));
    }

    [Fact]
    public void CoveredWithNothingChecked_HasZeroScope()
    {
        var summary = new RuleSummary { RuleName = "Revit warnings", ElementsChecked = 0, Covers = new[] { "MH-01", "MH-02" } };
        Assert.Equal(new[] { new CheckTally("MH-01", 0, 2), new("MH-02", 0, 0), new("SET-01", 1, 0) },
            CheckTallies.From([summary], [new ModelIssue { CheckId = "MH-01", ElementId = 1 },
                new ModelIssue { CheckId = "MH-01", ElementId = 2 }], _ => true));
    }

    [Fact]
    public void LargestCoveringSummaryWins()
    {
        var tallies = CheckTallies.From([
            new RuleSummary { ElementsChecked = 10, Covers = new[] { "CL-08" } },
            new RuleSummary { ElementsChecked = 40, Covers = new[] { "CL-08" } }], [], _ => true);
        Assert.Equal(new CheckTally("CL-08", 40, 0), Assert.Single(tallies, t => t.CheckId == "CL-08"));
    }

    [Fact]
    public void EmptyCheckId_IsIgnored()
    {
        Assert.Equal(new CheckTally("SET-01", 1, 0), Assert.Single(CheckTallies.From([],
            [new ModelIssue { CheckId = "" }], _ => true)));
    }

    [Fact]
    public void UnknownId_IsElementCheckSortedLast()
    {
        Assert.Equal(new[] { new CheckTally("CL-01", 1, 1), new("SET-01", 1, 0), new("ZZ-99", 1, 1) },
            CheckTallies.From([], [new ModelIssue { CheckId = "ZZ-99", ElementId = 1 },
                new ModelIssue { CheckId = "CL-01", ElementId = 2 }], _ => true));
    }

    [Fact]
    public void DeliveryCheck_IsModelLevel()
    {
        var tallies = CheckTallies.From([], [new ModelIssue { CheckId = "DL-04", ElementId = 1 },
            new ModelIssue { CheckId = "DL-04", ElementId = 2 }], _ => true);
        Assert.Equal(new CheckTally("DL-04", 1, 1), Assert.Single(tallies, t => t.CheckId == "DL-04"));
    }

    [Fact]
    public void Feeds_HealthScore()
    {
        var tallies = CheckTallies.From([Tfm(10)], [new ModelIssue { CheckId = "CL-02", ElementId = 7 }], _ => true);
        Assert.Equal(97, HealthScore.Compute(tallies, id => CheckCatalogue.Find(id)!.Severity, 90).Score);
    }
}
