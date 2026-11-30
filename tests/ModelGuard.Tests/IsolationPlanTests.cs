using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class IsolationPlanTests
{
    private static Severity SeverityOf(string checkId) => checkId == "CL-02" ? Severity.Critical : Severity.Warning;

    [Fact]
    public void Elements_IncludeRelated_NoCategoryIssues()
    {
        var issues = new[]
        {
            new ModelIssue { ElementId = 7, RelatedElementIds = new long[] { 8, 9, 0, -1 }, CheckId = "CL-03" },
            ModelIssue.MissingFromCategory("MMI", "Walls", "MMI", 12),
            new ModelIssue { ElementId = 100, RelatedElementIds = new long[] { 101 }, ElementCount = 2 },
            new ModelIssue { ElementId = -2 },
            new ModelIssue { ElementId = 0 }
        };

        Assert.Equal(new long[] { 7, 8, 9 }, IsolationPlanner.Elements(issues, SeverityOf).Select(e => e.ElementId));
    }

    [Fact]
    public void Elements_HighestSeverityWins()
    {
        var issues = new[]
        {
            new ModelIssue { ElementId = 7, CheckId = "CL-03" },
            new ModelIssue { ElementId = 7, CheckId = "CL-02", RelatedElementIds = new long[] { 7 } },
            new ModelIssue { ElementId = 7, CheckId = "CL-03" }
        };

        Assert.Equal((7L, Severity.Critical), Assert.Single(IsolationPlanner.Elements(issues, SeverityOf)));
    }

    [Fact]
    public void Elements_SortedCriticalFirst()
    {
        var issues = new[]
        {
            new ModelIssue { ElementId = 9, CheckId = "CL-03" },
            new ModelIssue { ElementId = 3, CheckId = "CL-02" },
            new ModelIssue { ElementId = 5, CheckId = "CL-02" }
        };

        Assert.Equal(new[] { (3L, Severity.Critical), (5L, Severity.Critical), (9L, Severity.Warning) },
            IsolationPlanner.Elements(issues, SeverityOf));
    }

    [Fact]
    public void Plan_SectionBoxIsPaddedUnion()
    {
        var targets = new[]
        {
            new IsolationTarget(7, Severity.Warning, new Box(0, 0, 0, 1, 1, 1)),
            new IsolationTarget(8, Severity.Critical, new Box(5, 5, 5, 6, 6, 6))
        };

        Box box = Assert.IsType<Box>(IsolationPlanner.Plan(targets, 0).SectionBox);
        AssertBox(new Box(-3.28084, -3.28084, -3.28084, 9.28084, 9.28084, 9.28084), box);
    }

    [Fact]
    public void Plan_TargetsWithoutBoxDontCountForTheBox()
    {
        var targets = new[]
        {
            new IsolationTarget(9, Severity.Warning, null),
            new IsolationTarget(7, Severity.Critical, new Box(5, 5, 5, 6, 6, 6))
        };

        IsolationPlan plan = IsolationPlanner.Plan(targets, 0);
        Assert.Equal(targets, plan.Targets);
        AssertBox(new Box(1.71916, 1.71916, 1.71916, 9.28084, 9.28084, 9.28084), Assert.IsType<Box>(plan.SectionBox));
    }

    [Fact]
    public void Plan_NoBoxes_NullSectionBox()
    {
        Assert.Null(IsolationPlanner.Plan(new[] { new IsolationTarget(7, Severity.Info, null) }, 0).SectionBox);
        Assert.Null(IsolationPlanner.Plan(Array.Empty<IsolationTarget>(), 0).SectionBox);
    }

    [Fact]
    public void Plan_SelectsOnlySmallSets()
    {
        var targets = Enumerable.Range(1, 51).Select(id => new IsolationTarget(id, Severity.Warning, null)).ToArray();
        var fifty = targets.Take(50).ToArray();
        IsolationPlan small = IsolationPlanner.Plan(fifty, 0);
        IsolationPlan large = IsolationPlanner.Plan(targets, 0);

        Assert.True(small.SelectElements);
        Assert.False(large.SelectElements);
        Assert.Equal(fifty, small.Targets);
        Assert.Equal(targets, large.Targets);
    }

    [Fact]
    public void Targets_SkipMissingElements()
    {
        Assert.Equal(2, IsolationPlanner.Plan(new[] { new IsolationTarget(7, Severity.Warning, null) }, skipped: 2).Skipped);
    }

    [Fact]
    public void Next_Wraps()
    {
        Assert.Equal(1, IsolationPlanner.Next(0, 3));
        Assert.Equal(0, IsolationPlanner.Next(2, 3));
        Assert.Equal(0, IsolationPlanner.Next(5, 0));
    }

    [Fact]
    public void ForOwnership_OtherUser_SelectOnly()
    {
        Assert.Equal((IsolationMode.SelectOnly, "The ModelGuard view is borrowed by anna. Showing the elements by selection instead."),
            IsolationPlanner.ForOwnership("anna", "gustav"));
        foreach (string? owner in new string?[] { null, "", "  ", "gustav", "GUSTAV" })
        {
            var result = IsolationPlanner.ForOwnership(owner, "gustav");
            Assert.Equal(IsolationMode.View, result.Mode);
            Assert.Null(result.Message);
        }
    }

    private static void AssertBox(Box expected, Box actual)
    {
        Assert.Equal(expected.MinX, actual.MinX, 1e-9);
        Assert.Equal(expected.MinY, actual.MinY, 1e-9);
        Assert.Equal(expected.MinZ, actual.MinZ, 1e-9);
        Assert.Equal(expected.MaxX, actual.MaxX, 1e-9);
        Assert.Equal(expected.MaxY, actual.MaxY, 1e-9);
        Assert.Equal(expected.MaxZ, actual.MaxZ, 1e-9);
    }
}
