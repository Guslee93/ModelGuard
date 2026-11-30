using System.Text.RegularExpressions;
using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class RequirementCheckTests
{
    private static RequirementRow Row(string? pattern = null, string[]? allowed = null, string[]? types = null) => new(2, "R", "OST_Walls", "Code", true, allowed ?? Array.Empty<string>(), pattern, new(ConditionKind.Always, ""), types ?? Array.Empty<string>(), "");

    [Theory]
    [InlineData(null, false)] [InlineData("  ", false)] [InlineData(" n/A ", false)] [InlineData("valid", true)]
    public void Empty_markers_are_trimmed_and_case_insensitive(string? value, bool expected) => Assert.Equal(expected, RequirementCheck.IsSet(value, new[] { " N/a " }));

    [Fact]
    public void Allowed_values_precede_pattern_and_use_exact_text()
    {
        Assert.Equal("'x' is not an allowed Code value. Allowed: A, B.", RequirementCheck.ValueProblem(Row("[", new[] { "A", "B" }), " x "));
        Assert.Null(RequirementCheck.ValueProblem(Row(null, new[] { "A" }), " a "));
        Assert.Equal("'x' does not have the required Code format ([0-9]+).", RequirementCheck.ValueProblem(Row("[0-9]+"), " x "));
        Assert.Null(RequirementCheck.ValueProblem(Row("[0-9]+"), " 123 "));
        Assert.Null(RequirementCheck.ValueProblem(Row(), "anything"));
        Assert.False(RequirementCheck.PatternMatches("a|b", "xa"));
        Assert.True(RequirementCheck.PatternMatches("a|b", "b"));
    }

    [Fact]
    public void Timeout_is_exposed_or_reported_as_specified()
    {
        string value = new('a', 10000); value += "!";
        Assert.Throws<RegexMatchTimeoutException>(() => RequirementCheck.PatternMatches("(a+)+$", value));
        Assert.Equal($"'{value}' could not be checked against the Code format ((a+)+$).", RequirementCheck.ValueProblem(Row("(a+)+$"), value));
    }

    [Theory]
    [InlineData("FireRating", "firerating")] [InlineData("FireRating", "Fire_Rating")]
    [InlineData("FireRating", "Fire Rating")] [InlineData("FireRating", "Fire-Rating")]
    [InlineData("FireRating", "Fire.Rating")]
    public void Near_miss_normalises_only_specified_characters(string required, string name) => Assert.Equal(name, RequirementCheck.NearMiss(required, new[] { "other", name, "FIRE RATING" }));

    [Fact]
    public void Exact_name_is_not_a_near_miss_and_type_filters_are_alternatives()
    {
        Assert.Null(RequirementCheck.NearMiss("Code", new[] { "Code", "Codes" }));
        Assert.True(RequirementCheck.MatchesTypeName(Row(), ""));
        Assert.True(RequirementCheck.MatchesTypeName(Row(types: new[] { "steel", "wood" }), "Family WOOD type"));
        Assert.False(RequirementCheck.MatchesTypeName(Row(types: new[] { "steel" }), "wood"));
    }
}
