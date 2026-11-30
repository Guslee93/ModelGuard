using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Q7 decisions in docs/OPEN-QUESTIONS.md.</summary>
public class OpenQuestionDecisionTests
{
    [Fact]
    public void Missing_parameter_becomes_one_category_issue()
    {
        ModelIssue issue = ModelIssue.MissingFromCategory("TFM classification", "Walls", "TFM", 1120);

        Assert.True(issue.IsCategoryIssue);
        Assert.False(issue.ParameterExists);
        Assert.Equal("", issue.ElementIdText);
        Assert.Equal("Missing", issue.ParameterScope);
        Assert.Contains("1120 Walls", issue.Description);
    }

    [Fact]
    public void Ordinary_issue_shows_its_element_id() =>
        Assert.Equal("353972", new ModelIssue { ElementId = 353972 }.ElementIdText);

    [Fact]
    public void Category_issue_exports_without_an_element_id()
    {
        var context = new ExportContext("M", @"C:\M.rvt", new DateTime(2026, 10, 13), "scope", "All rules");
        string csv = IssueCsvExporter.ToCsv(new[] { ModelIssue.MissingFromCategory("TFM classification", "Walls", "TFM", 3) }, context, ";");
        Assert.StartsWith("TFM classification;Walls;;;All 3 Walls element(s);TFM;Missing;", csv.Split("\r\n")[1]);
    }

    [Fact]
    public void No_door_families_are_excluded_by_default() =>
        Assert.False(new DoorFireRatingSettings().IsExcludedFamily("Door-Opening"));

    [Theory]
    [InlineData("Door-Opening", true)]
    [InlineData("M_Opening-Cased", true)]
    [InlineData("Door-Passage-Single-Flush", false)]
    public void Excluded_door_families_match_part_of_the_name_ignoring_case(string family, bool excluded)
    {
        var s = new DoorFireRatingSettings { ExcludeFamilyNameContains = new() { "opening", " " } };
        Assert.Equal(excluded, s.IsExcludedFamily(family));
    }
}
