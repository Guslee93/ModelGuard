using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>The decision table in docs/SCAN-SCOPE.md, as tests.</summary>
public class ScopeDecisionTests
{
    private static readonly ScanScopeSettings Defaults = new();

    [Theory]
    [InlineData(PhaseStatus.New)]
    [InlineData(PhaseStatus.Existing)]
    [InlineData(PhaseStatus.NotPhased)]
    [InlineData(PhaseStatus.Unknown)]
    public void Defaults_include_current_elements(PhaseStatus phase) =>
        Assert.Null(ScopeDecision.ExclusionReason(phase, OptionMembership.MainModel, Defaults));

    [Theory]
    [InlineData(PhaseStatus.Demolished, "demolished")]
    [InlineData(PhaseStatus.Temporary, "temporary")]
    [InlineData(PhaseStatus.Past, "demolished in an earlier phase")]
    [InlineData(PhaseStatus.Future, "created in a later phase")]
    public void Defaults_exclude_out_of_phase_elements(PhaseStatus phase, string reason) =>
        Assert.Equal(reason, ScopeDecision.ExclusionReason(phase, OptionMembership.MainModel, Defaults));

    [Theory]
    // HasPhases(), has created phase, read phase status?
    [InlineData(true,  true,  true)]
    [InlineData(false, true,  true)]  // Revit infill wall in a demolished door's opening
    [InlineData(true,  false, true)]
    [InlineData(false, false, false)]
    public void Phase_status_is_read_when_the_element_has_a_created_phase(bool hasPhases, bool hasCreatedPhase, bool expected) =>
        Assert.Equal(expected, ScopeDecision.HasPhaseStatus(hasPhases, hasCreatedPhase));

    [Fact]
    public void Include_flags_bring_statuses_back_into_scope()
    {
        var all = new ScanScopeSettings { IncludeDemolished = true, IncludeTemporary = true };
        Assert.Null(ScopeDecision.ExclusionReason(PhaseStatus.Demolished, OptionMembership.MainModel, all));
        Assert.Null(ScopeDecision.ExclusionReason(PhaseStatus.Temporary, OptionMembership.MainModel, all));
    }

    [Fact]
    public void Existing_can_be_excluded()
    {
        var newOnly = new ScanScopeSettings { IncludeExisting = false };
        Assert.Equal("existing", ScopeDecision.ExclusionReason(PhaseStatus.Existing, OptionMembership.MainModel, newOnly));
        Assert.Null(ScopeDecision.ExclusionReason(PhaseStatus.New, OptionMembership.MainModel, newOnly));
    }

    [Theory]
    [InlineData(PhaseStatus.Past)]
    [InlineData(PhaseStatus.Future)]
    public void Past_and_future_are_never_in_scope(PhaseStatus phase)
    {
        var everything = new ScanScopeSettings { IncludeDemolished = true, IncludeTemporary = true, DesignOptions = DesignOptionScope.All };
        Assert.NotNull(ScopeDecision.ExclusionReason(phase, OptionMembership.MainModel, everything));
    }

    [Theory]
    // option membership,               scope,                              included?
    [InlineData(OptionMembership.MainModel,       DesignOptionScope.MainModelOnly,  true)]
    [InlineData(OptionMembership.PrimaryOption,   DesignOptionScope.MainModelOnly,  false)]
    [InlineData(OptionMembership.SecondaryOption, DesignOptionScope.MainModelOnly,  false)]
    [InlineData(OptionMembership.MainModel,       DesignOptionScope.MainAndPrimary, true)]
    [InlineData(OptionMembership.PrimaryOption,   DesignOptionScope.MainAndPrimary, true)]
    [InlineData(OptionMembership.SecondaryOption, DesignOptionScope.MainAndPrimary, false)]
    [InlineData(OptionMembership.MainModel,       DesignOptionScope.All,            true)]
    [InlineData(OptionMembership.PrimaryOption,   DesignOptionScope.All,            true)]
    [InlineData(OptionMembership.SecondaryOption, DesignOptionScope.All,            true)]
    public void Design_option_scope(OptionMembership option, DesignOptionScope scope, bool included)
    {
        var settings = new ScanScopeSettings { DesignOptions = scope };
        Assert.Equal(included, ScopeDecision.ExclusionReason(PhaseStatus.New, option, settings) == null);
    }

    [Fact]
    public void Phase_reason_wins_over_option_reason()
    {
        // A demolished element in a secondary option is reported once, by its phase.
        Assert.Equal("demolished",
            ScopeDecision.ExclusionReason(PhaseStatus.Demolished, OptionMembership.SecondaryOption, Defaults));
    }
}
