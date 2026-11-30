using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class HealthScoreTests
{
    [Fact]
    public void Weight_IsFiveTwoZero()
    {
        Assert.Equal(5, HealthScore.Weight(Severity.Critical));
        Assert.Equal(2, HealthScore.Weight(Severity.Warning));
        Assert.Equal(0, HealthScore.Weight(Severity.Info));
    }

    [Fact]
    public void OneCriticalCheck_TenPercentFailing_Is90()
    {
        var result = HealthScore.Compute([new("CL-02", 100, 10)], _ => Severity.Critical, 90);
        Assert.Equal(new ScoreResult(90, 90, true, 10, 0, 0), result);
    }

    [Fact]
    public void WeightsBySeverity()
    {
        var result = HealthScore.Compute([new("A", 10, 5), new("B", 10, 0)],
            id => id == "A" ? Severity.Critical : Severity.Warning, 90);
        Assert.Equal(64, result.Score);
    }

    [Fact]
    public void InfoIsCountedNotScored()
    {
        var result = HealthScore.Compute([new("I", 10, 10), new("C", 10, 0)],
            id => id == "I" ? Severity.Info : Severity.Critical, 90);
        Assert.Equal(100, result.Score);
        Assert.Equal(10, result.Info);
    }

    [Fact]
    public void EmptyScope_IsLeftOut()
    {
        var result = HealthScore.Compute([new("C", 0, 0), new("W", 10, 5)],
            id => id == "C" ? Severity.Critical : Severity.Warning, 90);
        Assert.Equal(50, result.Score);
        Assert.Equal(5, result.Warning);
    }

    [Fact]
    public void Accepted_CountsAsPassing()
    {
        var result = HealthScore.Compute([new("C", 10, 4, 4)], _ => Severity.Critical, 90);
        Assert.Equal(100, result.Score);
        Assert.Equal(0, result.Critical);
    }

    [Fact]
    public void MoreFailingThanScope_ClampsToZero()
    {
        var result = HealthScore.Compute([new("C", 10, 12)], _ => Severity.Critical, 90);
        Assert.Equal(0, result.Score);
        Assert.Equal(12, result.Critical);
    }

    [Fact]
    public void NothingScored_ScoreIsNull()
    {
        Assert.Equal(new ScoreResult(null, 90, false, 0, 0, 0),
            HealthScore.Compute([], _ => Severity.Critical, 90));
        Assert.Equal(new ScoreResult(null, 90, false, 0, 0, 10),
            HealthScore.Compute([new("I", 10, 10)], _ => Severity.Info, 90));
    }

    [Theory]
    [InlineData(89, false)]
    [InlineData(90, true)]
    public void Threshold_Decides(int score, bool passes)
    {
        var result = HealthScore.Compute([new("C", 100, 100 - score)], _ => Severity.Critical, 90);
        Assert.Equal(score, result.Score);
        Assert.Equal(passes, result.Passes);
    }

    [Theory]
    [InlineData(3, 99)]    // 98.5 → 99
    [InlineData(5, 98)]    // 97.5 → 98
    public void Rounding_IsAwayFromZero(int failing, int expected)
    {
        var result = HealthScore.Compute([new("C", 200, failing)], _ => Severity.Critical, 90);
        Assert.Equal(expected, result.Score);
    }

    [Theory]
    [InlineData(200, 1)]   // 99.5 would round to 100
    [InlineData(1000, 1)]  // 99.9
    public void OpenScoredFinding_IsNever100(int inScope, int failing)
    {
        var result = HealthScore.Compute([new("C", inScope, failing)], _ => Severity.Critical, 90);
        Assert.Equal(99, result.Score);
    }

    [Fact]
    public void AcceptedFindings_CanReach100() =>
        Assert.Equal(100, HealthScore.Compute([new("C", 1000, 1, 1)], _ => Severity.Critical, 90).Score);

    [Fact]
    public void Threshold_IsEchoed()
    {
        Assert.Equal(75, HealthScore.Compute([new("C", 10, 0)], _ => Severity.Critical, 75).Threshold);
    }

    [Fact]
    public void ExcludedScopes_StillCountFindings_AndResolveSeverityOncePerTally()
    {
        var calls = new List<string>();
        var result = HealthScore.Compute([new("C", 0, 3, 1), new("W", -1, 5, 2), new("I", 0, 4, 1)],
            id =>
            {
                calls.Add(id);
                return id == "C" ? Severity.Critical : id == "W" ? Severity.Warning : Severity.Info;
            }, 90);
        Assert.Equal(new[] { "C", "W", "I" }, calls);
        Assert.Equal(new ScoreResult(null, 90, false, 2, 3, 3), result);
    }

    [Fact]
    public void ExcessAccepted_ClampsScoreAndOpenFindings()
    {
        var result = HealthScore.Compute([new("C", 10, 2, 4)], _ => Severity.Critical, 90);
        Assert.Equal(new ScoreResult(100, 90, true, 0, 0, 0), result);
    }
}
