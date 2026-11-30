using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

public class IssueFilterTests
{
    private static ScanResult Scan()
    {
        var scan = new ScanResult();
        scan.Summaries.Add(new RuleSummary { RuleName = "Door fire rating", IssueCount = 2 });
        scan.Summaries.Add(new RuleSummary { RuleName = "TFM", IssueCount = 0 });
        scan.Summaries.Add(new RuleSummary { RuleName = "MMI", IssueCount = 1 });
        scan.Issues.Add(new ModelIssue { RuleName = "Door fire rating", ElementId = 1 });
        scan.Issues.Add(new ModelIssue { RuleName = "Door fire rating", ElementId = 2 });
        scan.Issues.Add(new ModelIssue { RuleName = "MMI", ElementId = 3 });
        return scan;
    }

    [Fact]
    public void Choices_list_every_rule_that_ran_including_rules_without_issues()
    {
        Assert.Equal(new[] { "All rules", "Door fire rating", "TFM", "MMI" }, IssueFilter.Choices(Scan()));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("All rules", 3)]
    [InlineData("Door fire rating", 2)]
    [InlineData("MMI", 1)]
    [InlineData("TFM", 0)]
    public void Apply_keeps_only_the_chosen_rule(string? rule, int expected) =>
        Assert.Equal(expected, IssueFilter.Apply(Scan().Issues, rule).Count);

    [Fact]
    public void Filtered_rows_are_the_scanned_objects_so_select_and_fix_hit_the_same_element()
    {
        ScanResult scan = Scan();
        ModelIssue row = IssueFilter.Apply(scan.Issues, "MMI").Single();
        Assert.Same(scan.Issues[2], row);
    }

    [Theory]
    [InlineData(3, 3, null, "3 issue(s)")]
    [InlineData(0, 0, "All rules", "No issues")]
    [InlineData(2, 3, "Door fire rating", "2 of 3 issue(s)")]
    [InlineData(0, 3, "TFM", "0 of 3 issue(s)")]
    public void Count_label_distinguishes_filtered_from_overall(int visible, int total, string? rule, string expected) =>
        Assert.Equal(expected, IssueFilter.CountLabel(visible, total, rule));

    [Fact]
    public void Filter_is_kept_after_rescan_only_if_the_rule_still_ran()
    {
        var choices = IssueFilter.Choices(Scan());
        Assert.Equal("MMI", IssueFilter.Keep("MMI", choices));
        Assert.Equal("All rules", IssueFilter.Keep("Acoustics", choices));
        Assert.Equal("All rules", IssueFilter.Keep(null, choices));
    }
}
