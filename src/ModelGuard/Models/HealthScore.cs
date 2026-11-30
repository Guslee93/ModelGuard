namespace ModelGuard.Models;

/// <summary>The scope, failures and accepted findings for a check.</summary>
public sealed record CheckTally(string CheckId, int InScope, int Failing, int Accepted = 0);

/// <summary>The health score, threshold outcome and open finding counts.</summary>
public sealed record ScoreResult(int? Score, int Threshold, bool Passes, int Critical, int Warning, int Info);

/// <summary>Calculates model health from check tallies and their severities.</summary>
public static class HealthScore
{
    /// <summary>The score weight for a severity.</summary>
    public static int Weight(Severity severity) => severity switch
    {
        Severity.Critical => 5,
        Severity.Warning => 2,
        _ => 0
    };

    /// <summary>
    /// Calculates a weighted score and counts unaccepted findings. Decimal arithmetic, so a score of exactly 99.5 isn't
    /// read as 99.4999… and rounded down. 100 means no Critical or Warning finding is open: any open one caps it at 99,
    /// also from a check without an element scope (Revit warnings are counted, not scored).
    /// </summary>
    public static ScoreResult Compute(IReadOnlyList<CheckTally> tallies, Func<string, Severity> severityOf, int threshold)
    {
        decimal weightedPassing = 0;
        decimal totalWeight = 0;
        bool weightedOpen = false;
        int critical = 0, warning = 0, info = 0;

        foreach (var tally in tallies)
        {
            var severity = severityOf(tally.CheckId);
            var open = Math.Max(tally.Failing - tally.Accepted, 0);
            switch (severity)
            {
                case Severity.Critical: critical += open; break;
                case Severity.Warning: warning += open; break;
                case Severity.Info: info += open; break;
            }

            var weight = Weight(severity);
            weightedOpen |= weight > 0 && open > 0;
            if (tally.InScope <= 0 || weight == 0)
                continue;

            var passing = Math.Clamp(((decimal)tally.InScope - tally.Failing + tally.Accepted) / tally.InScope, 0m, 1m);
            weightedPassing += weight * (100 * passing);
            totalWeight += weight;
        }

        int? score = totalWeight == 0
            ? null
            : (int)Math.Round(weightedPassing / totalWeight, MidpointRounding.AwayFromZero);
        if (score == 100 && weightedOpen)
            score = 99;
        return new ScoreResult(score, threshold, score.HasValue && score.Value >= threshold, critical, warning, info);
    }
}
