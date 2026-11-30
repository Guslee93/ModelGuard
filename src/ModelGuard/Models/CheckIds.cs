namespace ModelGuard.Models;

/// <summary>The kind of parameter rule being checked.</summary>
public enum ParameterRuleKind { Tfm, Mmi, Requirement, RequirementWithCodeList }
/// <summary>The result of checking a parameter.</summary>
public enum ParameterOutcome { NotFound, Ambiguous, Empty, NotAllowed, NotApproved, ValueProblem, NeedsDecision }

/// <summary>Maps check results and rule coverage to catalogue IDs.</summary>
public static class CheckIds
{
    /// <summary>The missing door fire rating check.</summary>
    public const string DoorFireRating = "FR-01";
    /// <summary>The door fire rating below its host wall's check.</summary>
    public const string DoorBelowWall = "FR-02";
    /// <summary>The model setup check.</summary>
    public const string Setup = "SET-01";

    /// <summary>Returns the check for a parameter result.</summary>
    public static string ForParameter(ParameterRuleKind rule, ParameterOutcome outcome, TfmProblem tfm = TfmProblem.None)
    {
        if (!Enum.IsDefined(rule)) throw new ArgumentOutOfRangeException(nameof(rule));
        if (!Enum.IsDefined(outcome)) throw new ArgumentOutOfRangeException(nameof(outcome));
        if (!Enum.IsDefined(tfm)) throw new ArgumentOutOfRangeException(nameof(tfm));

        return (rule, outcome) switch
        {
            (_, ParameterOutcome.NotFound or ParameterOutcome.Ambiguous) => Setup,
            (ParameterRuleKind.Tfm, ParameterOutcome.Empty) => "CL-01",
            (ParameterRuleKind.Tfm, ParameterOutcome.NotApproved) => "CL-10",
            // A valid TFM whose system number needs a documented project decision (PA 0805 2.2.1.2): not a format error.
            (ParameterRuleKind.Tfm, ParameterOutcome.NeedsDecision) => "CL-11",
            (ParameterRuleKind.Tfm, ParameterOutcome.ValueProblem) => tfm switch
            {
                TfmProblem.Empty => "CL-01",
                TfmProblem.PartsMismatch or TfmProblem.PartMissing => "CL-03",
                _ => "CL-02"
            },
            (ParameterRuleKind.Tfm, _) => "CL-02",
            (ParameterRuleKind.Mmi, ParameterOutcome.ValueProblem) => "MM-02",
            (ParameterRuleKind.Mmi, _) => "MM-01",
            (ParameterRuleKind.Requirement, _) => "CL-08",
            (ParameterRuleKind.RequirementWithCodeList, _) => "CL-05",
            _ => throw new ArgumentOutOfRangeException(nameof(rule))
        };
    }

    /// <summary>Returns the check for a room problem.</summary>
    public static string ForRoom(RoomProblemKind kind) => kind switch
    {
        RoomProblemKind.NotPlaced or RoomProblemKind.NotEnclosed or RoomProblemKind.Redundant => "RM-04",
        RoomProblemKind.NoNumber or RoomProblemKind.DuplicateNumber => "RM-01",
        RoomProblemKind.NoName => "RM-03",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Returns the check for a warning kind.</summary>
    public static string ForWarning(WarningKind kind) => kind switch
    {
        WarningKind.DuplicateInstances => "MH-02",
        WarningKind.Overlap or WarningKind.RoomBoundary or WarningKind.Join or WarningKind.Inaccurate or WarningKind.Other => "MH-01",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Every check the room rule can report, derived from <see cref="ForRoom"/> so the two can't drift apart.</summary>
    public static IReadOnlyList<string> RoomChecks { get; } = Enum.GetValues<RoomProblemKind>().Select(ForRoom).Distinct().ToArray();

    /// <summary>Every check the Revit warnings rule can report, derived from <see cref="ForWarning"/>.</summary>
    public static IReadOnlyList<string> WarningChecks { get; } = Enum.GetValues<WarningKind>().Select(ForWarning).Distinct().ToArray();

    /// <summary>
    /// The TFM checks that actually run with these settings: format only with the structure check on, parts only when
    /// part parameters are named too, the system number only with that check on, the code list only when one was read.
    /// A check that didn't run must not count as passed.
    /// </summary>
    public static IReadOnlyList<string> CoveredTfm(bool checkStructure, bool comparesParts, bool checkSystemNumber, bool hasCodeList)
    {
        var ids = new List<string> { "CL-01" };
        if (checkStructure)
            ids.Add("CL-02");
        if (checkStructure && comparesParts)
            ids.Add("CL-03");
        if (hasCodeList)
            ids.Add("CL-10");
        if (checkStructure && checkSystemNumber)
            ids.Add("CL-11");
        return ids;
    }

    /// <summary>Lists the checks covered by a rule in reporting order.</summary>
    public static IReadOnlyList<string> Covered(ParameterRuleKind rule, bool hasCodeList, bool hasTarget) => rule switch
    {
        ParameterRuleKind.Tfm => hasCodeList ? new[] { "CL-01", "CL-02", "CL-03", "CL-10", "CL-11" } : new[] { "CL-01", "CL-02", "CL-03", "CL-11" },
        ParameterRuleKind.Mmi => hasTarget ? new[] { "MM-01", "MM-02" } : new[] { "MM-01" },
        ParameterRuleKind.Requirement => new[] { "CL-08" },
        ParameterRuleKind.RequirementWithCodeList => new[] { "CL-05" },
        _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };
}
