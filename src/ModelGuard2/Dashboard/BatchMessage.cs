using System.Text.Json;
using System.Text.Json.Serialization;
using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>
/// The message the pane gets after a batch: what happened, what can be undone, which rows did not go through and
/// why, and what changed in the scan. Revit-free, so the shape is unit-tested.
/// </summary>
public static class BatchMessage
{
    /// <summary>Builds the message for the pane.</summary>
    /// <param name="result">What the executor did.</param>
    /// <param name="delta">How the failing counts changed between the two scans.</param>
    /// <param name="at">When the batch finished.</param>
    public static string Build(BatchResult result, ScanDeltaResult delta, DateTimeOffset at)
    {
        // Only the rows that did not go through are listed: the applied ones are in the banner.
        var rows = result.Rows
            .Where(row => row.Outcome == RowOutcome.Skipped || row.Outcome == RowOutcome.Error)
            .Select(row => new BatchRow(row.ElementId, row.ElementName, row.Outcome.ToString(), row.Message))
            .ToList();
        var checks = delta.Checks
            .Select(check => new BatchCheck(check.CheckId, check.FailingBefore, check.FailingAfter, check.Change))
            .ToList();

        var body = new BatchBody(
            "batch", at, result.CheckId, result.UndoName, result.Banner, result.Applied,
            result.Rows.Count(row => row.Outcome == RowOutcome.Skipped),
            result.Rows.Count(row => row.Outcome == RowOutcome.Error),
            rows, new BatchDelta(checks, delta.ScoreBefore, delta.ScoreAfter));
        return JsonSerializer.Serialize(body);
    }

    // The names below are the field names the page reads, so they are written out instead of relying on a policy.
    private sealed record BatchBody(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("at")] DateTimeOffset At,
        [property: JsonPropertyName("check")] string Check,
        [property: JsonPropertyName("undo")] string Undo,
        [property: JsonPropertyName("banner")] string Banner,
        [property: JsonPropertyName("applied")] int Applied,
        [property: JsonPropertyName("skipped")] int Skipped,
        [property: JsonPropertyName("failed")] int Failed,
        [property: JsonPropertyName("rows")] IReadOnlyList<BatchRow> Rows,
        [property: JsonPropertyName("delta")] BatchDelta Delta);

    private sealed record BatchRow(
        [property: JsonPropertyName("element")] long Element,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("outcome")] string Outcome,
        [property: JsonPropertyName("message")] string Message);

    private sealed record BatchCheck(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("before")] int Before,
        [property: JsonPropertyName("after")] int After,
        [property: JsonPropertyName("change")] int Change);

    private sealed record BatchDelta(
        [property: JsonPropertyName("checks")] IReadOnlyList<BatchCheck> Checks,
        [property: JsonPropertyName("score_before")] int? ScoreBefore,
        [property: JsonPropertyName("score_after")] int? ScoreAfter);
}
