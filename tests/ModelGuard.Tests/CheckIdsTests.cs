using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class CheckIdsTests
{
    [Fact]
    public void Covered_IgnoresUnrelatedFlags()
    {
        foreach (var flag in new[] { false, true })
        {
            Assert.Equal(CheckIds.Covered(ParameterRuleKind.Tfm, flag, false), CheckIds.Covered(ParameterRuleKind.Tfm, flag, true));
            Assert.Equal(CheckIds.Covered(ParameterRuleKind.Mmi, false, flag), CheckIds.Covered(ParameterRuleKind.Mmi, true, flag));
            Assert.Equal(new[] { "CL-08" }, CheckIds.Covered(ParameterRuleKind.Requirement, flag, !flag));
            Assert.Equal(new[] { "CL-05" }, CheckIds.Covered(ParameterRuleKind.RequirementWithCodeList, flag, !flag));
        }
    }
    [Theory]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.NotFound, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.Ambiguous, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Mmi, ParameterOutcome.NotFound, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Mmi, ParameterOutcome.Ambiguous, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.NotFound, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.Ambiguous, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.NotFound, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.Ambiguous, TfmProblem.None, "SET-01")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.Empty, TfmProblem.None, "CL-01")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.NotApproved, TfmProblem.None, "CL-10")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem, TfmProblem.Malformed, "CL-02")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem, TfmProblem.PartsMismatch, "CL-03")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem, TfmProblem.PartMissing, "CL-03")]
    [InlineData(ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem, TfmProblem.Empty, "CL-01")]
    [InlineData(ParameterRuleKind.Mmi, ParameterOutcome.Empty, TfmProblem.None, "MM-01")]
    [InlineData(ParameterRuleKind.Mmi, ParameterOutcome.NotAllowed, TfmProblem.None, "MM-01")]
    [InlineData(ParameterRuleKind.Mmi, ParameterOutcome.ValueProblem, TfmProblem.None, "MM-02")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.Empty, TfmProblem.None, "CL-08")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.NotAllowed, TfmProblem.None, "CL-08")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.NotApproved, TfmProblem.None, "CL-08")]
    [InlineData(ParameterRuleKind.Requirement, ParameterOutcome.ValueProblem, TfmProblem.None, "CL-08")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.Empty, TfmProblem.None, "CL-05")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.NotAllowed, TfmProblem.None, "CL-05")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.NotApproved, TfmProblem.None, "CL-05")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, ParameterOutcome.ValueProblem, TfmProblem.None, "CL-05")]
    public void ForParameter_MapsOutcome(ParameterRuleKind rule, ParameterOutcome outcome, TfmProblem tfm, string expected) =>
        Assert.Equal(expected, CheckIds.ForParameter(rule, outcome, tfm));

    [Fact]
    public void ForParameter_UnlistedFallsBackToMainCheck()
    {
        Assert.Equal("CL-02", CheckIds.ForParameter(ParameterRuleKind.Tfm, ParameterOutcome.NotAllowed));
        Assert.Equal("CL-02", CheckIds.ForParameter(ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem));
        Assert.Equal("MM-01", CheckIds.ForParameter(ParameterRuleKind.Mmi, ParameterOutcome.NotApproved));
    }

    [Theory]
    [InlineData(RoomProblemKind.NotPlaced, "RM-04")]
    [InlineData(RoomProblemKind.NotEnclosed, "RM-04")]
    [InlineData(RoomProblemKind.Redundant, "RM-04")]
    [InlineData(RoomProblemKind.NoNumber, "RM-01")]
    [InlineData(RoomProblemKind.DuplicateNumber, "RM-01")]
    [InlineData(RoomProblemKind.NoName, "RM-03")]
    public void ForRoom_MapsKind(RoomProblemKind kind, string expected) => Assert.Equal(expected, CheckIds.ForRoom(kind));

    [Theory]
    [InlineData(WarningKind.DuplicateInstances, "MH-02")]
    [InlineData(WarningKind.Overlap, "MH-01")]
    [InlineData(WarningKind.RoomBoundary, "MH-01")]
    [InlineData(WarningKind.Join, "MH-01")]
    [InlineData(WarningKind.Inaccurate, "MH-01")]
    [InlineData(WarningKind.Other, "MH-01")]
    public void ForWarning_MapsKind(WarningKind kind, string expected) => Assert.Equal(expected, CheckIds.ForWarning(kind));

    [Theory]
    [InlineData(ParameterRuleKind.Tfm, false, "CL-01,CL-02,CL-03,CL-11")]
    [InlineData(ParameterRuleKind.Tfm, true, "CL-01,CL-02,CL-03,CL-10,CL-11")]
    [InlineData(ParameterRuleKind.Mmi, false, "MM-01")]
    [InlineData(ParameterRuleKind.Mmi, true, "MM-01,MM-02")]
    [InlineData(ParameterRuleKind.Requirement, false, "CL-08")]
    [InlineData(ParameterRuleKind.Requirement, true, "CL-08")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, false, "CL-05")]
    [InlineData(ParameterRuleKind.RequirementWithCodeList, true, "CL-05")]
    public void Covered_ListsChecks(ParameterRuleKind rule, bool flag, string expected) =>
        Assert.Equal(expected.Split(','), CheckIds.Covered(rule, flag, flag));

    [Fact]
    public void EveryMappedId_IsInCatalogue()
    {
        foreach (var rule in Enum.GetValues<ParameterRuleKind>())
        {
            foreach (var outcome in Enum.GetValues<ParameterOutcome>())
            foreach (var tfm in Enum.GetValues<TfmProblem>())
                Assert.NotNull(CheckCatalogue.Find(CheckIds.ForParameter(rule, outcome, tfm)));
            foreach (var hasCodeList in new[] { false, true })
            foreach (var hasTarget in new[] { false, true })
                Assert.All(CheckIds.Covered(rule, hasCodeList, hasTarget), id => Assert.NotNull(CheckCatalogue.Find(id)));
        }
        foreach (var kind in Enum.GetValues<RoomProblemKind>()) Assert.NotNull(CheckCatalogue.Find(CheckIds.ForRoom(kind)));
        foreach (var kind in Enum.GetValues<WarningKind>()) Assert.NotNull(CheckCatalogue.Find(CheckIds.ForWarning(kind)));
        Assert.Equal("FR-01", CheckIds.DoorFireRating);
        Assert.Equal("SET-01", CheckIds.Setup);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(999)]
    public void UndefinedEnums_Throw(int value)
    {
        foreach (var outcome in Enum.GetValues<ParameterOutcome>())
            Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.ForParameter((ParameterRuleKind)value, outcome));
        foreach (var rule in Enum.GetValues<ParameterRuleKind>())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.ForParameter(rule, (ParameterOutcome)value));
            foreach (var outcome in Enum.GetValues<ParameterOutcome>())
                Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.ForParameter(rule, outcome, (TfmProblem)value));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.ForRoom((RoomProblemKind)value));
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.ForWarning((WarningKind)value));
        Assert.Throws<ArgumentOutOfRangeException>(() => CheckIds.Covered((ParameterRuleKind)value, false, false));
    }
}
