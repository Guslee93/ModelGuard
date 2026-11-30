namespace ModelGuard.Models;

/// <summary>Builds check tallies from scan coverage and findings.</summary>
public static class CheckTallies
{
    /// <summary>Returns one tally per enabled check, for HealthScore.Compute.</summary>
    public static IReadOnlyList<CheckTally> From(IReadOnlyList<RuleSummary> summaries,
        IReadOnlyList<ModelIssue> issues, Func<string, bool> isEnabled)
    {
        var scope = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var summary in summaries)
        {
            // Elements whose parameter is missing or ambiguous could not be checked: out of scope, not passing.
            int inScope = Math.Max(summary.ElementsChecked - Unchecked(summary.RuleName, issues), 0);
            foreach (var id in summary.Covers)
            {
                scope[id] = scope.TryGetValue(id, out var previous)
                    ? Math.Max(previous, inScope)
                    : inScope;
            }
        }

        var findings = issues.Where(i => i.CheckId.Length > 0).ToLookup(i => i.CheckId, StringComparer.Ordinal);
        var ids = new HashSet<string>(scope.Keys, StringComparer.Ordinal) { CheckIds.Setup };
        ids.UnionWith(findings.Select(g => g.Key));
        var knownIds = CheckCatalogue.All.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var orderedIds = CheckCatalogue.All.Select(c => c.Id).Where(ids.Contains)
            .Concat(ids.Where(id => !knownIds.Contains(id)).OrderBy(id => id, StringComparer.Ordinal));

        var tallies = new List<CheckTally>();
        foreach (var id in orderedIds)
        {
            if (!isEnabled(id))
                continue;

            var checkIssues = findings[id];
            if (CheckCatalogue.Find(id)?.Level == CheckLevel.Model)
            {
                tallies.Add(new CheckTally(id, 1, checkIssues.Any() ? 1 : 0));
                continue;
            }

            var failing = checkIssues.Where(i => !i.IsCategoryIssue).Select(i => i.ElementId).Distinct().Count()
                + checkIssues.Where(i => i.IsCategoryIssue).Sum(i => i.ElementCount);
            tallies.Add(new CheckTally(id, scope.TryGetValue(id, out var inScope) ? inScope : failing, failing));
        }

        return tallies;
    }

    /// <summary>
    /// Elements of a rule that its checks couldn't look at: setup issues about the parameter itself (missing, or several
    /// with the same name). Not unverified values (they were checked, only not against the code list) and not model-level
    /// setup notes such as a duplicated condition parameter (the element was still checked).
    /// </summary>
    private static int Unchecked(string ruleName, IReadOnlyList<ModelIssue> issues)
    {
        var setup = issues.Where(i => i.CheckId == CheckIds.Setup && i.RuleName == ruleName && !i.IsUnverified && !i.IsModelCheck).ToList();
        return setup.Where(i => !i.IsCategoryIssue).Select(i => i.ElementId).Distinct().Count()
               + setup.Where(i => i.IsCategoryIssue).Sum(i => i.ElementCount);
    }
}
