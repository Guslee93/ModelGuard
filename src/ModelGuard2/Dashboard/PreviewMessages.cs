using System.Text.Json;
using System.Text.Json.Serialization;
using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>One ticked row of an Apply request: the row number and the value to write.</summary>
public sealed record RowChoice(int Row, string Value);

/// <summary>
/// A message from the preview page: {"cmd":"apply","plan":"<token>","rows":[{"row":0,"value":"..."}]},
/// {"cmd":"cancel","plan":"<token>"} or {"cmd":"ready"}. The page is not trusted to be right: a wrongly typed field
/// gets a safe default, and a row entry that cannot be read makes the whole message Malformed, so ApprovalGate
/// refuses it instead of quietly applying the rows it did understand.
/// </summary>
public sealed record PreviewRequest(string Command, string Plan, IReadOnlyList<RowChoice> Rows, bool Malformed)
{
    /// <exception cref="JsonException">The message is not a JSON object.</exception>
    public static PreviewRequest Parse(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object.");
        var rows = new List<RowChoice>();
        bool malformed = false;
        if (root.TryGetProperty("rows", out JsonElement rowsElement) && rowsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in rowsElement.EnumerateArray())
            {
                // A row that cannot be read is dropped, but the message is marked malformed, so the gate refuses
                // the whole submission rather than applying the rows it did understand.
                if (entry.ValueKind != JsonValueKind.Object) { malformed = true; continue; }
                if (!entry.TryGetProperty("row", out JsonElement rowElement) ||
                    rowElement.ValueKind != JsonValueKind.Number || !rowElement.TryGetInt32(out int row))
                { malformed = true; continue; }
                if (!entry.TryGetProperty("value", out JsonElement valueElement) ||
                    valueElement.ValueKind != JsonValueKind.String)
                { malformed = true; continue; }
                rows.Add(new RowChoice(row, valueElement.GetString() ?? ""));
            }
        }
        return new PreviewRequest(Text(root, "cmd"), Text(root, "plan"), rows, malformed);
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

/// <summary>The answer to an Apply: approved with the plan to write, or refused with the reason the user reads.</summary>
public sealed record Approval(bool Ok, string Problem, ApprovedBatch? Approved);

/// <summary>The JSON message preview.html renders.</summary>
public static class PreviewData
{
    /// <summary>
    /// The message for the page: the plan, one entry per proposed change and one per skipped element. Every value is
    /// a plain JSON string, so a parameter value that looks like HTML reaches the page as text.
    /// </summary>
    public static string Build(BatchPlan plan, string token)
    {
        var ticked = plan.Ticked.Select(change => change.Row).ToHashSet();
        var rows = plan.Changes.Select(change => new PreviewRow(
            change.Row, change.ElementId, change.ElementName, change.Category, Scope(change), change.Parameter,
            change.OldValue, change.NewValue, Level(change), change.Reason, ticked.Contains(change.Row))).ToList();
        var skipped = plan.Skipped.Select(item => new SkippedRow(item.ElementId, item.ElementName, item.Reason)).ToList();
        return JsonSerializer.Serialize(new PreviewMessage("preview", token, plan.CheckId, plan.CheckName, rows, skipped));
    }

    /// <summary>A type row writes every element of the type, so it says how many that is.</summary>
    private static string Scope(ProposedChange change) =>
        change.IsTypeParameter ? $"Type \u00b7 affects {change.AffectedCount} elements" : "Instance";

    /// <summary>The page knows two kinds of row: one the rule decides, and one the user fills in.</summary>
    private static string Level(ProposedChange change) => change.Level == FixLevel.Auto ? "Auto" : "Suggested";

    // The names below are the field names the page reads, so they are written out instead of relying on a policy.
    private sealed record PreviewMessage(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("plan")] string Plan,
        [property: JsonPropertyName("check")] string Check,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("rows")] IReadOnlyList<PreviewRow> Rows,
        [property: JsonPropertyName("skipped")] IReadOnlyList<SkippedRow> Skipped);

    private sealed record PreviewRow(
        [property: JsonPropertyName("row")] int Row,
        [property: JsonPropertyName("element")] long Element,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("scope")] string Scope,
        [property: JsonPropertyName("parameter")] string Parameter,
        [property: JsonPropertyName("old")] string Old,
        [property: JsonPropertyName("new")] string New,
        [property: JsonPropertyName("level")] string Level,
        [property: JsonPropertyName("reason")] string Reason,
        [property: JsonPropertyName("ticked")] bool Ticked);

    private sealed record SkippedRow(
        [property: JsonPropertyName("element")] long Element,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("reason")] string Reason);
}
