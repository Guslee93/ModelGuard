using System.Text.Json;
using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>
/// The message the pane gets after a batch. It carries what happened (banner), what to undo, and the rows that did
/// not go through, so the user can see what was skipped and why.
/// </summary>
public class BatchMessageTests
{
    private static readonly DateTimeOffset At = new(2026, 10, 27, 14, 3, 0, TimeSpan.FromHours(1));

    private static BatchRowResult Row(int row, long element, string name, RowOutcome outcome, string message) =>
        new(row, element, name, outcome, message);

    private static BatchResult Result(params BatchRowResult[] rows) =>
        new("CL-02", "ModelGuard: CL-02 (45 changes)", rows, false);

    private static ScanDeltaResult Delta(params CheckDelta[] checks) =>
        new(checks, 76, 82);

    [Fact]
    public void Build_AllApplied_NoRows()
    {
        var result = Result(
            Row(0, 352114, "Door 105", RowOutcome.Applied, ""),
            Row(1, 352117, "Door 106", RowOutcome.Applied, ""));

        using JsonDocument document = JsonDocument.Parse(BatchMessage.Build(result, Delta(), At));
        JsonElement root = document.RootElement;

        Assert.Equal("batch", root.GetProperty("type").GetString());
        Assert.Equal("CL-02", root.GetProperty("check").GetString());
        Assert.Equal("ModelGuard: CL-02 (45 changes)", root.GetProperty("undo").GetString());
        Assert.Equal("2 changes applied · Ctrl+Z undoes all", root.GetProperty("banner").GetString());
        Assert.Equal(2, root.GetProperty("applied").GetInt32());
        Assert.Equal(0, root.GetProperty("skipped").GetInt32());
        Assert.Equal(0, root.GetProperty("failed").GetInt32());
        // Only the rows that did not go through are listed.
        Assert.Empty(root.GetProperty("rows").EnumerateArray());
    }

    [Fact]
    public void Build_SkippedAndError_Listed()
    {
        var result = Result(
            Row(0, 352114, "Door 105", RowOutcome.Applied, ""),
            Row(1, 352300, "Door 120", RowOutcome.Skipped, "changed since the preview (was '=360,001', now '=360.002')"),
            Row(2, 352400, "Door 130", RowOutcome.Error, "Revit rejected the value"));

        using JsonDocument document = JsonDocument.Parse(BatchMessage.Build(result, Delta(), At));
        JsonElement root = document.RootElement;

        Assert.Equal(1, root.GetProperty("applied").GetInt32());
        Assert.Equal(1, root.GetProperty("skipped").GetInt32());
        Assert.Equal(1, root.GetProperty("failed").GetInt32());
        Assert.Equal("1 change applied, 1 skipped, 1 failed · Ctrl+Z undoes all", root.GetProperty("banner").GetString());

        JsonElement[] rows = root.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(352300, rows[0].GetProperty("element").GetInt64());
        Assert.Equal("Door 120", rows[0].GetProperty("name").GetString());
        Assert.Equal("Skipped", rows[0].GetProperty("outcome").GetString());
        Assert.Equal("changed since the preview (was '=360,001', now '=360.002')", rows[0].GetProperty("message").GetString());
        Assert.Equal("Error", rows[1].GetProperty("outcome").GetString());
        Assert.Equal("Revit rejected the value", rows[1].GetProperty("message").GetString());
    }

    [Fact]
    public void Build_DeltaAndScores()
    {
        var result = Result(Row(0, 352114, "Door 105", RowOutcome.Applied, ""));

        using JsonDocument document = JsonDocument.Parse(BatchMessage.Build(result,
            Delta(new CheckDelta("CL-02", 47, 2), new CheckDelta("MM-01", 10, 10)), At));
        JsonElement root = document.RootElement;

        JsonElement delta = root.GetProperty("delta");
        Assert.Equal(76, delta.GetProperty("score_before").GetInt32());
        Assert.Equal(82, delta.GetProperty("score_after").GetInt32());
        JsonElement[] checks = delta.GetProperty("checks").EnumerateArray().ToArray();
        Assert.Equal(2, checks.Length);
        Assert.Equal("CL-02", checks[0].GetProperty("id").GetString());
        Assert.Equal(47, checks[0].GetProperty("before").GetInt32());
        Assert.Equal(2, checks[0].GetProperty("after").GetInt32());
        Assert.Equal(-45, checks[0].GetProperty("change").GetInt32());
        Assert.Equal("MM-01", checks[1].GetProperty("id").GetString());
        Assert.Equal(0, checks[1].GetProperty("change").GetInt32());
    }

    [Fact]
    public void Build_NoneApplied_EmptyDelta()
    {
        var result = Result(Row(0, 352300, "Door 120", RowOutcome.Skipped, "no longer the scanned element"));

        using JsonDocument document = JsonDocument.Parse(BatchMessage.Build(result, Delta(), At));
        JsonElement root = document.RootElement;

        Assert.Equal(0, root.GetProperty("applied").GetInt32());
        Assert.Equal(1, root.GetProperty("skipped").GetInt32());
        Assert.Equal("Nothing was changed: 1 skipped.", root.GetProperty("banner").GetString());
        Assert.Empty(root.GetProperty("delta").GetProperty("checks").EnumerateArray());
    }

    [Fact]
    public void Build_ValuesAreJsonEscaped()
    {
        // A reason can carry a value from the model, and a value can look like HTML. It must never reach the page
        // as markup.
        var result = Result(Row(0, 352300, "Door <script>alert(1)</script>", RowOutcome.Skipped,
            "changed since the preview (was '</script><b>x</b>', now '=360.002')"));

        string json = BatchMessage.Build(result, Delta(), At);

        Assert.DoesNotContain("</script>", json);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement row = document.RootElement.GetProperty("rows")[0];
        Assert.Equal("Door <script>alert(1)</script>", row.GetProperty("name").GetString());
        Assert.Equal("changed since the preview (was '</script><b>x</b>', now '=360.002')",
            row.GetProperty("message").GetString());
    }

    [Fact]
    public void Build_HasTheTime()
    {
        using JsonDocument document = JsonDocument.Parse(BatchMessage.Build(Result(), Delta(), At));

        Assert.Equal(At, document.RootElement.GetProperty("at").GetDateTimeOffset());
    }
}
