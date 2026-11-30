using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class ScanDeltaTests
{
    private static CheckTally T(string id, int failing) => new(id, 100, failing);
    [Fact] public void Compare_FailingDropped()
    {
        var result = ScanDelta.Compare(new[] { T("CL-02", 47) }, new[] { T("CL-02", 2) }, 60, 95);
        var delta = Assert.Single(result.Checks); Assert.Equal(new CheckDelta("CL-02", 47, 2), delta);
        Assert.Equal(-45, delta.Change); Assert.Equal(60, result.ScoreBefore); Assert.Equal(95, result.ScoreAfter);
    }
    [Fact] public void Compare_CheckOnlyAfter() => Assert.Equal(new CheckDelta("FR-01", 0, 3),
        Assert.Single(ScanDelta.Compare(Array.Empty<CheckTally>(), new[] { T("FR-01", 3) }, null, null).Checks));
    [Fact] public void Compare_UnchangedLeftOut() => Assert.Empty(
        ScanDelta.Compare(new[] { T("CL-02", 2) }, new[] { T("CL-02", 2) }, 50, 50).Checks);
    [Fact] public void Compare_ScoreNull()
    {
        var result = ScanDelta.Compare(Array.Empty<CheckTally>(), Array.Empty<CheckTally>(), null, null);
        Assert.Null(result.ScoreBefore); Assert.Null(result.ScoreAfter);
    }
    [Fact] public void Compare_CatalogueOrder()
    {
        var result = ScanDelta.Compare(new[] { T("ZZ", 1), T("FR-01", 2), T("AA", 3), T("MM-01", 4), T("CL-02", 5) },
            Array.Empty<CheckTally>(), null, 100);
        Assert.Equal(new[] { "CL-02", "MM-01", "FR-01", "AA", "ZZ" }, result.Checks.Select(c => c.CheckId));
        Assert.All(result.Checks, c => Assert.Equal(0, c.FailingAfter));
    }
}
