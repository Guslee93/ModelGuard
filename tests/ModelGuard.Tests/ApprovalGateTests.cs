using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>
/// The gate between the preview page and the model: a message from a page is never enough on its own. It must name
/// a plan this gate issued and still holds, and every row is checked again before anything is approved.
/// </summary>
public class ApprovalGateTests
{
    private const string DocKey = "doc-1";
    private const int ScanId = 7;

    // ---- the plan, built by hand so the tests do not depend on what a rule happens to produce

    private static long ElementId(int row) => 1000 + row;
    private static string Name(int row) => "Door " + (100 + row);

    /// <summary>One row of a plan: what would be written, and why.</summary>
    private static ProposedChange Row(int row, FixLevel level = FixLevel.Auto, string oldValue = "=360,001-DR001",
        string newValue = "=360.001-DR001", bool selected = true, bool typeParameter = false, int affected = 1,
        ChangeKind kind = ChangeKind.SetParameter) =>
        new(row, ElementId(row), "uid-" + row, Name(row), "Doors",
            typeParameter ? 500 + row : ElementId(row), typeParameter ? "Type " + row : Name(row),
            typeParameter, affected, "TFM", 300000 + row, oldValue, newValue, level,
            "the project pattern uses a period", selected, kind);

    /// <summary>The model facts behind a row, as FixCandidates would gather them.</summary>
    private static FixCandidate Candidate(int row, bool typeParameter = false) =>
        new(new ModelIssue
        {
            ElementId = ElementId(row),
            ElementName = Name(row),
            Category = "Doors",
            ParameterName = "TFM",
            ParameterExists = true,
            StorageType = "String",
            CurrentValue = "=360,001-DR001"
        },
        typeParameter ? 500 + row : ElementId(row),
        typeParameter ? "Type " + row : Name(row),
        300000 + row, "String", typeParameter ? 12 : 1, null);

    /// <summary>Stands in for a real provider: it refuses one value, so the value check can be tested.</summary>
    private sealed class FakeProvider : IFixProvider
    {
        public string CheckId => "CL-02";
        public BatchPlan Plan(IReadOnlyList<FixCandidate> candidates, FixSettings settings) =>
            throw new NotSupportedException("The tests build their plans by hand.");
        public string? ValueProblem(ProposedChange change, FixCandidate candidate, string newValue) =>
            newValue == "not-allowed" ? "that value is not allowed" : null;
    }

    private static BatchPlan Plan(int rows = 3, IReadOnlyList<SkippedChange>? skipped = null) =>
        new("CL-02", "TFM format", Enumerable.Range(0, rows).Select(i => Row(i)).ToList(),
            skipped ?? Array.Empty<SkippedChange>());

    /// <summary>Opens a plan and hands back the gate and the token that names it.</summary>
    private static (ApprovalGate Gate, string Token) Open(BatchPlan plan, string docKey = DocKey, int scanId = ScanId)
    {
        var gate = new ApprovalGate();
        IReadOnlyList<FixCandidate> candidates = plan.Changes
            .Select(c => Candidate(c.Row, c.IsTypeParameter)).ToList();
        return (gate, gate.Open(plan, candidates, new FakeProvider(), docKey, scanId));
    }

    private static PreviewRequest Apply(string plan, params (int Row, string Value)[] rows) =>
        new("apply", plan, rows.Select(r => new RowChoice(r.Row, r.Value)).ToList(), false);

    // ---- a submission that is allowed

    [Fact]
    public void Approve_ValidSubmission_ReturnsOnlySubmittedRows()
    {
        BatchPlan plan = Plan(47);
        (ApprovalGate gate, string token) = Open(plan);
        var rows = Enumerable.Range(0, 45)
            .Select(i => (i, i == 0 ? "  =360.001-DR001  " : plan.Changes[i].NewValue)).ToArray();

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, rows));

        Assert.True(approval.Ok);
        Assert.Equal("", approval.Problem);
        Assert.NotNull(approval.Approved);
        Assert.Equal(45, approval.Approved.Plan.Changes.Count);
        Assert.All(approval.Approved.Plan.Changes, change => Assert.True(change.Selected));
        // The value is stored trimmed, and only for the rows that were submitted.
        Assert.Equal("=360.001-DR001", approval.Approved.Plan.Changes[0].NewValue);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, approval.Approved.Plan.Changes.Take(5).Select(c => c.Row));
        Assert.Equal(45, approval.Approved.Plan.Changes.Select(c => c.Row).Distinct().Count());
    }

    [Fact]
    public void Approved_CarriesDocKeyAndScan()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan, "doc-42", 99);

        Approval approval = gate.Approve(token, "doc-42", 99, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.True(approval.Ok);
        Assert.NotNull(approval.Approved);
        Assert.Equal("doc-42", approval.Approved.DocKey);
        Assert.Equal(99, approval.Approved.ScanId);
    }

    [Fact]
    public void Approved_KeepsTheSkippedElements()
    {
        BatchPlan plan = Plan(2, new[] { new SkippedChange(352300, "Door 120", "this element is in a group placed 4 times.") });
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.True(approval.Ok);
        Assert.Equal("this element is in a group placed 4 times.", Assert.Single(approval.Approved!.Plan.Skipped).Reason);
    }

    // ---- the token itself

    [Fact]
    public void UnknownToken_Refused()
    {
        (ApprovalGate gate, string token) = Open(Plan(3));
        string unknown = "0123456789abcdef0123456789abcdef";

        Approval approval = gate.Approve(unknown, DocKey, ScanId, Apply(unknown, (0, "=360.001-DR001")));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("This preview is no longer valid. Nothing was changed. Open the preview again.", approval.Problem);
    }

    [Fact]
    public void TokenUsedTwice_SecondRefused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);
        PreviewRequest request = Apply(token, (0, plan.Changes[0].NewValue));
        Assert.True(gate.Approve(token, DocKey, ScanId, request).Ok);

        Approval second = gate.Approve(token, DocKey, ScanId, request);

        Assert.False(second.Ok);
        Assert.Null(second.Approved);
        Assert.Equal("This preview is no longer valid. Nothing was changed. Open the preview again.", second.Problem);
    }

    [Fact]
    public void ClosedToken_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);
        gate.Close(token);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Equal("This preview is no longer valid. Nothing was changed. Open the preview again.", approval.Problem);
    }

    [Fact]
    public void CloseAll_RefusesEveryToken()
    {
        BatchPlan plan = Plan(3);
        var gate = new ApprovalGate();
        IReadOnlyList<FixCandidate> candidates = plan.Changes.Select(c => Candidate(c.Row)).ToList();
        string first = gate.Open(plan, candidates, new FakeProvider(), DocKey, ScanId);
        string second = gate.Open(plan, candidates, new FakeProvider(), DocKey, ScanId);
        gate.CloseAll();

        Assert.False(gate.Approve(first, DocKey, ScanId, Apply(first, (0, plan.Changes[0].NewValue))).Ok);
        Assert.False(gate.Approve(second, DocKey, ScanId, Apply(second, (0, plan.Changes[0].NewValue))).Ok);
    }

    [Fact]
    public void TwoOpenTokens_AreIndependent()
    {
        BatchPlan first = Plan(3);
        BatchPlan second = Plan(3);
        var gate = new ApprovalGate();
        string firstToken = gate.Open(first, first.Changes.Select(c => Candidate(c.Row)).ToList(), new FakeProvider(), DocKey, ScanId);
        string secondToken = gate.Open(second, second.Changes.Select(c => Candidate(c.Row)).ToList(), new FakeProvider(), DocKey, ScanId);
        Assert.NotEqual(firstToken, secondToken);

        Assert.True(gate.Approve(firstToken, DocKey, ScanId, Apply(firstToken, (0, first.Changes[0].NewValue))).Ok);
        // The second plan is untouched by the first one being applied.
        Approval secondApproval = gate.Approve(secondToken, DocKey, ScanId, Apply(secondToken, (0, second.Changes[0].NewValue)));
        Assert.True(secondApproval.Ok);
        Assert.NotNull(secondApproval.Approved);
    }

    [Fact]
    public void TokensAreUniqueAnd32Hex()
    {
        var gate = new ApprovalGate();
        BatchPlan plan = Plan(1);
        var tokens = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < 1000; i++)
        {
            string token = gate.Open(plan, new[] { Candidate(0) }, new FakeProvider(), DocKey, ScanId);
            Assert.Matches("^[0-9a-f]{32}$", token);
            Assert.True(tokens.Add(token), "the same token was issued twice");
        }
    }

    // ---- the document and the scan

    [Fact]
    public void OtherDocument_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, "doc-2", ScanId, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("The model or the scan changed since this preview. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void OtherScan_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId + 1, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Equal("The model or the scan changed since this preview. Nothing was changed.", approval.Problem);
    }

    // ---- the message itself

    [Fact]
    public void PlanFieldDiffersFromToken_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token + "0", (0, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("The preview message was not understood. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void CommandNotApply_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);
        var request = new PreviewRequest("cancel", token, Array.Empty<RowChoice>(), false);

        Approval approval = gate.Approve(token, DocKey, ScanId, request);

        Assert.False(approval.Ok);
        Assert.Equal("The preview message was not understood. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void MalformedRequest_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);
        var request = new PreviewRequest("apply", token, new[] { new RowChoice(0, plan.Changes[0].NewValue) }, true);

        Approval approval = gate.Approve(token, DocKey, ScanId, request);

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("The preview message was not understood. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void NoRows_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("No rows are ticked. Nothing was changed.", approval.Problem);
    }

    // ---- the rows

    [Fact]
    public void RowNotInPlan_RefusesWhole()
    {
        BatchPlan plan = Plan(45);
        (ApprovalGate gate, string token) = Open(plan);
        var rows = Enumerable.Range(0, 44).Select(i => (i, plan.Changes[i].NewValue)).Append((99, "x")).ToArray();

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, rows));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 99 is not in this preview. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void DuplicateRow_RefusesWhole()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId,
            Apply(token, (0, plan.Changes[0].NewValue), (0, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 0 is not in this preview. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void NegativeRow_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (-1, plan.Changes[0].NewValue)));

        Assert.False(approval.Ok);
        Assert.Equal("Row -1 is not in this preview. Nothing was changed.", approval.Problem);
    }

    [Fact]
    public void SkippedElementSubmitted_Refused()
    {
        // A skipped element has no row number in the plan, so the page cannot send one for it.
        BatchPlan plan = Plan(1, new[] { new SkippedChange(352300, "Door 120", "this element is in a group placed 4 times.") });
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (1, "=360.001-DR001")));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 1 is not in this preview. Nothing was changed.", approval.Problem);
    }

    // ---- the values

    [Fact]
    public void AutoRowValueChanged_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, "=999.999-OTHER")));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 0 (Door 100): this value is set by the rule and cannot be edited.", approval.Problem);
    }

    [Fact]
    public void SuggestedRowInvalidValue_RefusedNamingRow()
    {
        BatchPlan plan = new("MM-01", "MMI level",
            new[] { Row(0, FixLevel.Suggested, "", ""), Row(1, FixLevel.Suggested, "", "") },
            Array.Empty<SkippedChange>());
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId,
            Apply(token, (0, "300"), (1, "not-allowed")));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 1 (Door 101): that value is not allowed", approval.Problem);
    }

    [Fact]
    public void SuggestedRowValueAccepted()
    {
        BatchPlan plan = new("MM-01", "MMI level",
            new[] { Row(0, FixLevel.Suggested, "", ""), Row(1, FixLevel.Suggested, "", "") },
            Array.Empty<SkippedChange>());
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, "300"), (1, "400")));

        Assert.True(approval.Ok);
        Assert.Equal(new[] { "300", "400" }, approval.Approved!.Plan.Changes.Select(c => c.NewValue));
    }

    [Fact]
    public void EmptyValue_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, "")));

        Assert.False(approval.Ok);
        Assert.Null(approval.Approved);
        Assert.Equal("Row 0 (Door 100) has no value.", approval.Problem);
    }

    [Fact]
    public void WhitespaceValue_Refused()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, "   ")));

        Assert.False(approval.Ok);
        Assert.Equal("Row 0 (Door 100) has no value.", approval.Problem);
    }

    [Fact]
    public void TypeRowIsCheckedAgainstItsType()
    {
        // A type row is one row for the type, so its value is checked once for the whole type.
        BatchPlan plan = new("CL-02", "TFM format",
            new[] { Row(0, typeParameter: true, affected: 12) }, Array.Empty<SkippedChange>());
        (ApprovalGate gate, string token) = Open(plan);

        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.True(approval.Ok);
        ProposedChange approved = Assert.Single(approval.Approved!.Plan.Changes);
        Assert.Equal(12, approved.AffectedCount);
    }

    [Fact]
    public void Refusal_KeepsTokenOpen()
    {
        BatchPlan plan = Plan(3);
        (ApprovalGate gate, string token) = Open(plan);

        Assert.False(gate.Approve(token, DocKey, ScanId, Apply(token, (0, "=999.999-OTHER"))).Ok);
        // The user corrects the value and presses Apply again: the same token still works.
        Approval approval = gate.Approve(token, DocKey, ScanId, Apply(token, (0, plan.Changes[0].NewValue)));

        Assert.True(approval.Ok);
        Assert.NotNull(approval.Approved);
    }
}
