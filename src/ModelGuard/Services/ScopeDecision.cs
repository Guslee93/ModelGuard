using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>An element's status in the scanned phase. Mirrors Revit's ElementOnPhaseStatus, plus NotPhased.</summary>
public enum PhaseStatus
{
    /// <summary>The element has no phase properties (e.g. some system elements).</summary>
    NotPhased,
    /// <summary>Revit reports no status (ElementOnPhaseStatus.None).</summary>
    Unknown,
    /// <summary>Demolished in an earlier phase.</summary>
    Past,
    Existing,
    /// <summary>Demolished in this phase.</summary>
    Demolished,
    New,
    /// <summary>Created and demolished in this phase.</summary>
    Temporary,
    /// <summary>Created in a later phase.</summary>
    Future
}

public enum OptionMembership
{
    MainModel,
    PrimaryOption,
    SecondaryOption
}

/// <summary>
/// Decides whether an element is in the scan scope. Pure logic with no Revit types, so it can be unit-tested.
/// The decision table is documented in docs/SCAN-SCOPE.md; keep the two in sync.
/// </summary>
public static class ScopeDecision
{
    /// <summary>
    /// True if Revit's phase status should be read for the element. HasPhases() alone is not enough: the infill
    /// walls Revit adds when a hosted door is demolished report HasPhases() == false but have a created phase,
    /// and are Future in earlier phases.
    /// </summary>
    public static bool HasPhaseStatus(bool hasPhases, bool hasCreatedPhase) => hasPhases || hasCreatedPhase;

    /// <summary>Returns null if the element is in scope, otherwise a short reason it was skipped.</summary>
    public static string? ExclusionReason(PhaseStatus phase, OptionMembership option, ScanScopeSettings settings)
    {
        string? phaseReason = phase switch
        {
            PhaseStatus.Past => "demolished in an earlier phase",
            PhaseStatus.Future => "created in a later phase",
            PhaseStatus.Existing when !settings.IncludeExisting => "existing",
            PhaseStatus.Demolished when !settings.IncludeDemolished => "demolished",
            PhaseStatus.Temporary when !settings.IncludeTemporary => "temporary",
            _ => null // New, NotPhased, Unknown, or an included status
        };
        if (phaseReason != null)
            return phaseReason;

        return option switch
        {
            OptionMembership.PrimaryOption when settings.DesignOptions == DesignOptionScope.MainModelOnly => "in a design option",
            OptionMembership.SecondaryOption when settings.DesignOptions != DesignOptionScope.All => "in a secondary design option",
            _ => null
        };
    }
}
