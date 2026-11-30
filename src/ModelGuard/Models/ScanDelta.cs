namespace ModelGuard.Models;

/// <summary>The change in failing elements for one check.</summary>
public sealed record CheckDelta(string CheckId, int FailingBefore, int FailingAfter)
{
    /// <summary>Negative means fewer failing elements after the rescan.</summary>
    public int Change => FailingAfter - FailingBefore;
}
/// <summary>Changed checks and the original nullable scores.</summary>
public sealed record ScanDeltaResult(IReadOnlyList<CheckDelta> Checks, int? ScoreBefore, int? ScoreAfter);
/// <summary>Compares full scans without accessing model objects.</summary>
public static class ScanDelta
{
    /// <summary>Reports changed failing counts in catalogue order, then unknown IDs.</summary>
    public static ScanDeltaResult Compare(IReadOnlyList<CheckTally> before, IReadOnlyList<CheckTally> after,
        int? scoreBefore, int? scoreAfter)
    {
        var previous = before.ToDictionary(tally => tally.CheckId, tally => tally.Failing, StringComparer.Ordinal);
        var current = after.ToDictionary(tally => tally.CheckId, tally => tally.Failing, StringComparer.Ordinal);
        var ids = previous.Keys.Concat(current.Keys).ToHashSet(StringComparer.Ordinal);
        var known = CheckCatalogue.All.Select(check => check.Id).ToHashSet(StringComparer.Ordinal);
        var ordered = CheckCatalogue.All.Select(check => check.Id).Where(ids.Contains)
            .Concat(ids.Where(id => !known.Contains(id)).OrderBy(id => id, StringComparer.Ordinal));
        var checks = ordered.Select(id => new CheckDelta(id, previous.GetValueOrDefault(id), current.GetValueOrDefault(id)))
            .Where(delta => delta.Change != 0).ToArray();
        return new(checks, scoreBefore, scoreAfter);
    }
}
