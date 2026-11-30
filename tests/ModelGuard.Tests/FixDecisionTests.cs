using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

public class FixDecisionTests
{
    [Theory]
    // type parameter, in group, varies by group instance, placed instances of the group type, blocked?
    [InlineData(false, true,  false, 2, true)]   // Revit error: changes only in group edit mode
    [InlineData(false, true,  false, 1, false)]  // Revit warning only: allowed, one instance of the type
    [InlineData(false, true,  true,  2, false)]  // 'Values can vary by group instance'
    [InlineData(true,  true,  false, 2, false)]  // type parameter: written on the type, not the grouped instance
    [InlineData(false, false, false, 0, false)]  // not in a group
    public void Grouped_instance_parameter_is_blocked_only_when_the_group_is_placed_more_than_once(
        bool isTypeParameter, bool inGroup, bool variesAcrossGroups, int groupInstances, bool expected) =>
        Assert.Equal(expected, FixDecision.GroupBlocksEdit(isTypeParameter, inGroup, variesAcrossGroups, groupInstances));

    private static ModelIssue TfmIssue(TfmFormat format) => new()
    {
        ParameterName = "TFM",
        ParameterExists = true,
        Tfm = new TfmIssueDetails
        {
            Format = format,
            Diagnosis = new TfmDiagnosisResult(TfmProblem.Empty, "TFM is empty.", null, SuggestionSource.None,
                Array.Empty<PartChange>())
        }
    };

    [Fact]
    public void With_the_structure_check_a_fix_must_be_a_valid_TFM()
    {
        ModelIssue issue = TfmIssue(new TfmFormat());
        Assert.Null(FixDecision.InputProblem(issue, "++03=2420.008%AVD.008", "Text"));
        Assert.Equal("'++03=2420,008%AVD.008' is not a valid TFM: Comma instead of full stop.",
            FixDecision.InputProblem(issue, "++03=2420,008%AVD.008", "Text"));
    }

    [Fact]
    public void A_fix_uses_the_same_location_rules_as_the_scan()
    {
        ModelIssue issue = TfmIssue(new TfmFormat { LocationDigits = new[] { 2 }, AllowedLocations = new[] { "01", "02", "03" } });
        Assert.Equal("'++12=2420.008%AVD.008' is not a valid TFM: Location ++12 is not an allowed location.",
            FixDecision.InputProblem(issue, "++12=2420.008%AVD.008", "Text"));
    }

    [Fact]
    public void Without_the_structure_check_any_value_is_accepted() =>
        Assert.Null(FixDecision.InputProblem(new ModelIssue { ParameterName = "TFM", ParameterExists = true }, "anything", "Text"));
}
