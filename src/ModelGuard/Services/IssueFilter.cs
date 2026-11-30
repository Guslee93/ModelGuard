using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>Dashboard filtering. Pure logic with no Revit types, so it can be unit-tested.</summary>
public static class IssueFilter
{
    public const string AllRules = "All rules";

    /// <summary>Filter choices: "All rules", then each rule that ran, in scan order (including rules with 0 issues).</summary>
    public static List<string> Choices(ScanResult scan) =>
        new[] { AllRules }.Concat(scan.Summaries.Select(s => s.RuleName).Distinct()).ToList();

    public static List<ModelIssue> Apply(IEnumerable<ModelIssue> issues, string? rule) =>
        IsAll(rule) ? issues.ToList() : issues.Where(i => i.RuleName == rule).ToList();

    /// <summary>"No issues", "9 issue(s)", or "3 of 9 issue(s)" when a filter hides some.</summary>
    public static string CountLabel(int visible, int total, string? rule)
    {
        if (IsAll(rule))
            return total == 0 ? "No issues" : $"{total} issue(s)";
        return $"{visible} of {total} issue(s)";
    }

    /// <summary>Keeps the previous filter after a rescan if that rule still ran, otherwise falls back to all rules.</summary>
    public static string Keep(string? previous, IReadOnlyList<string> choices) =>
        previous != null && choices.Contains(previous) ? previous : AllRules;

    private static bool IsAll(string? rule) => string.IsNullOrEmpty(rule) || rule == AllRules;
}
