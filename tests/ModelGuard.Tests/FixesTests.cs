using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class FixesTests
{
    private const string Valid = "++03=2420.008%AVD.008";
    private static FixSettings Settings(string target = "350", DoorFireRatingSettings? fire = null) => new(target, fire ?? new());
    private static FixCandidate Candidate(long id = 1, bool type = false, string value = "++03 =2420,008%AVD.008",
        bool parts = false, string storage = "String", bool tfm = true, IReadOnlyList<string>? allowed = null) => new(
        new ModelIssue { ElementId = id, ElementUniqueId = $"unique-{id}", ElementName = $"Door {id}", Category = "Doors",
            ParameterName = "Value", ParameterExists = true, IsTypeParameter = type, CurrentValue = value,
            Description = "The value needs correction.", AllowedValues = allowed,
            Tfm = tfm ? new TfmIssueDetails { Diagnosis = TfmDiagnosis.Diagnose(value,
                parts ? new string?[] { "03", "2420.008", "AVD.008" } : null,
                new[] { "Location", "System", "Component" }, new TfmFormat()) } : null },
        type ? 100 : id, type ? "Door type" : $"Door {id}", 10, storage, type ? 12 : 1, null);
    private static IFixProvider Provider(string id = "CL-02") => FixProviders.For(id)!;
    private static BatchPlan Plan(params FixCandidate[] candidates) => Provider().Plan(candidates, Settings());
    private static ProposedChange Row() => Assert.Single(Plan(Candidate()).Changes);

    [Fact] public void Cl02_Repair_IsAutoRow()
    {
        var candidate = Candidate(); var plan = Plan(candidate); var row = Assert.Single(plan.Changes);
        Assert.Equal(SuggestionSource.Repair, candidate.Issue.Tfm!.Diagnosis.Source);
        Assert.Equal(FixLevel.Auto, row.Level); Assert.Equal(Valid, row.NewValue);
        Assert.Equal(candidate.Issue.Tfm.Diagnosis.Why, row.Reason);
        Assert.Equal(CheckCatalogue.Find("CL-02")!.Name, plan.CheckName);
        Assert.Equal(candidate.Issue.ElementUniqueId, row.ElementUniqueId);
        Assert.Equal(candidate.Issue.CurrentValue, row.OldValue);
        Assert.Equal(candidate.ParameterId, row.ParameterId);
    }
    [Fact] public void Cl02_FromParts_IsSuggestedRow()
    {
        var candidate = Candidate(parts: true); var row = Assert.Single(Plan(candidate).Changes);
        Assert.Equal(SuggestionSource.Parts, candidate.Issue.Tfm!.Diagnosis.Source);
        Assert.Equal(FixLevel.Suggested, row.Level); Assert.Equal(Valid, row.NewValue);
    }
    [Fact] public void Cl02_NoSuggestion_IsSkippedWithDiagnosis()
    {
        var candidate = Candidate(value: "bad"); var plan = Plan(candidate);
        Assert.Empty(plan.Changes); Assert.Equal(candidate.Issue.Tfm!.Diagnosis.Why, Assert.Single(plan.Skipped).Reason);
    }
    [Fact] public void Prd_47Rows_2Unticked_45Ticked()
    {
        var plan = Plan(Enumerable.Range(1, 47).Select(id => Candidate(id)).ToArray());
        plan = plan with { Changes = plan.Changes.Select(r => r with { Selected = r.Row != 3 && r.Row != 40 }).ToArray() };
        Assert.Equal(Enumerable.Range(0, 47), plan.Changes.Select(r => r.Row));
        Assert.Equal(45, plan.Ticked.Count); Assert.Equal("ModelGuard: CL-02 (45 changes)", plan.UndoName(45));
    }
    [Fact] public void UndoName_One_IsSingular() => Assert.Equal("ModelGuard: CL-02 (1 change)", Plan().UndoName(1));
    [Fact] public void TypeParameter_TwoFindingsSameType_OneRow()
    {
        var row = Assert.Single(Plan(Candidate(type: true), Candidate(2, type: true)).Changes);
        Assert.Equal(1, row.ElementId); Assert.Equal(100, row.TargetId); Assert.Equal("Door type", row.TargetName);
        Assert.Equal(12, row.AffectedCount); Assert.True(row.IsTypeParameter);
    }
    [Fact] public void TypeParameter_DifferentValues_Skipped()
    {
        var plan = Plan(Candidate(type: true), Candidate(2, type: true, value: "++04 =2420,008%AVD.008"));
        Assert.Empty(plan.Changes); Assert.Equal(2, plan.Skipped.Count);
        Assert.All(plan.Skipped, r => Assert.Equal("elements of this type need different values; fix the type by hand", r.Reason));
    }
    [Theory]
    [InlineData("read-only", 10)] [InlineData("in a group", 10)] [InlineData("in a linked model", 10)]
    [InlineData("owned by another user", 10)] [InlineData(null, 0)]
    public void Blocked_IsSkippedWithReason(string? reason, long parameter)
    {
        var plan = Plan(Candidate() with { BlockedReason = reason, ParameterId = parameter });
        Assert.Empty(plan.Changes); Assert.Equal(reason ?? "the parameter is missing", Assert.Single(plan.Skipped).Reason);
    }
    [Fact] public void Mm01_TargetSet_ProposesTarget()
    {
        var candidate = Candidate(tfm: false);
        var plan = Provider("MM-01").Plan(new[] { candidate }, Settings(" 350 "));
        var row = Assert.Single(plan.Changes); Assert.Equal("350", row.NewValue); Assert.True(row.Selected);
        Assert.Equal(FixLevel.Suggested, row.Level); Assert.Equal(candidate.Issue.Description, row.Reason);
    }
    [Fact] public void Mm01_NoTarget_EmptyAndUnticked()
    {
        var plan = Provider("MM-01").Plan(new[] { Candidate(tfm: false) }, Settings(" "));
        Assert.Equal("", Assert.Single(plan.Changes).NewValue); Assert.False(plan.Changes[0].Selected); Assert.Empty(plan.Ticked);
    }
    [Fact] public void Mm01_ValueNotAllowed_ProblemNamed()
    {
        var candidate = Candidate(tfm: false, allowed: new[] { "300", "350", "400" }); var provider = Provider("MM-01");
        var row = Assert.Single(provider.Plan(new[] { candidate }, Settings()).Changes);
        Assert.Equal("'325' is not an allowed value. Allowed: 300, 350, 400.", provider.ValueProblem(row, candidate, "325"));
    }
    [Fact] public void Fr01_ProposesNothing_Unticked()
    {
        var row = Assert.Single(Provider("FR-01").Plan(new[] { Candidate(tfm: false) }, Settings()).Changes);
        Assert.Equal("", row.NewValue); Assert.False(row.Selected); Assert.Equal(FixLevel.Suggested, row.Level);
    }
    private static string? FireProblem(string input, string storage = "String", DoorFireRatingSettings? settings = null)
    {
        var candidate = Candidate(tfm: false, storage: storage); Assert.Empty(candidate.Issue.EmptyValues);
        var provider = Provider("FR-01"); var row = Assert.Single(provider.Plan(new[] { candidate }, Settings(fire: settings)).Changes);
        return provider.ValueProblem(row, candidate, input);
    }
    [Theory] [InlineData("NR")] [InlineData("nr ")] [InlineData("Ingen")] [InlineData("ikke klassifisert")]
    public void Fr01_NotRatedValue_ProblemNamed(string input) => Assert.Equal(
        $"'{input.Trim()}' counts as not rated. Enter the door's fire rating.", FireProblem(input, settings:
        input == "ikke klassifisert" ? new DoorFireRatingSettings { NotRatedValues = new() { input } } : null));
    [Fact] public void Fr01_IntegerParameter_StoredZero_Refused() => Assert.Equal(
        "'000' counts as not rated. Enter the door's fire rating.", FireProblem("000", "Integer"));
    [Fact] public void Fr01_RealRating_Accepted() => Assert.Null(FireProblem("EI2 30"));
    [Fact] public void AutoRow_EditedValue_Refused() => Assert.Equal(
        "This row's value is fixed by the rule and cannot be edited.", Provider().ValueProblem(Row(), Candidate(), "++04=2420.008%AVD.008"));
    [Theory] [InlineData("")] [InlineData("   ")]
    public void EmptyNewValue_NeverTicked(string value) => Assert.Empty((Plan(Candidate()) with
        { Changes = new[] { Row() with { NewValue = value, Selected = true } } }).Ticked);
    private static BatchPlan Deletes(int count) => Plan() with { Changes = Enumerable.Range(0, count)
        .Select(i => Row() with { Row = i, Kind = ChangeKind.Delete }).ToArray() };
    [Fact] public void Delete_MoreThan50_NoneTicked() => Assert.Empty(Deletes(51).Ticked);
    [Fact] public void Delete_50_AllTicked() => Assert.Equal(50, Deletes(50).Ticked.Count);
    private static BatchResult Result(int applied, int skipped = 0, int failed = 0) => new("CL-02", "undo",
        Enumerable.Repeat(RowOutcome.Applied, applied).Concat(Enumerable.Repeat(RowOutcome.Skipped, skipped))
            .Concat(Enumerable.Repeat(RowOutcome.Error, failed)).Select((o, i) => new BatchRowResult(i, i, "Door", o, "")).ToArray(), false);
    [Fact] public void Banner_AllApplied()
    { Assert.Equal(45, Result(45).Applied); Assert.Equal("45 changes applied \u00b7 Ctrl+Z undoes all", Result(45).Banner); }
    [Fact] public void Banner_SomeSkippedAndFailed() => Assert.Equal(
        "43 changes applied, 1 skipped, 1 failed \u00b7 Ctrl+Z undoes all", Result(43, 1, 1).Banner);
    [Fact] public void Banner_NoneApplied()
    { Assert.Equal("Nothing was changed: 2 skipped, 1 failed.", Result(0, 2, 1).Banner); Assert.Equal("Nothing was changed.", Result(0).Banner); }
    [Fact] public void Banner_OneChange() => Assert.Equal("1 change applied \u00b7 Ctrl+Z undoes all", Result(1).Banner);
    [Fact] public void Providers_OnlyThree()
    {
        foreach (var id in new[] { "CL-02", "MM-01", "FR-01" }) Assert.Equal(id, Provider(id).CheckId);
        foreach (var id in new[] { "CL-03", "cl-02", "" }) Assert.Null(FixProviders.For(id));
    }
    [Fact] public void InstanceDuplicate_SkippedAndRowsRemainSequential()
    {
        var plan = Plan(Candidate(), Candidate(), Candidate(2));
        Assert.Equal(new long[] { 1, 2 }, plan.Changes.Select(row => row.TargetId));
        Assert.Equal(new[] { 0, 1 }, plan.Changes.Select(row => row.Row));
        Assert.Equal("this element already has a proposed change", Assert.Single(plan.Skipped).Reason);
    }
    [Fact] public void Delete_OverLimit_StillAllowsParameterRows()
    {
        var plan = Deletes(51);
        plan = plan with { Changes = plan.Changes.Append(Row() with { Row = 51 }).ToArray() };
        Assert.Equal(ChangeKind.SetParameter, Assert.Single(plan.Ticked).Kind);
        plan = Deletes(50) with { Changes = Deletes(50).Changes.Select(row => row with { Selected = row.Row != 0 }).ToArray() };
        Assert.Equal(49, plan.Ticked.Count);
    }
    [Fact] public void Banner_OmitsZeroParts()
    {
        Assert.Equal("1 change applied, 2 skipped \u00b7 Ctrl+Z undoes all", Result(1, 2).Banner);
        Assert.Equal("Nothing was changed: 1 failed.", Result(0, failed: 1).Banner);
    }
}
