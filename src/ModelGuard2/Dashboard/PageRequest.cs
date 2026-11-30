using System.Text.Json;

namespace ModelGuard2.Dashboard;

/// <summary>
/// A request from the dashboard page, e.g. {"cmd":"fix","scan":3,"key":12,"value":"+0001=..."}.
/// The page is not trusted to be right: missing or wrongly typed fields get safe defaults, and the window checks
/// Scan and Key against its own scan before acting. "check" names the check a bulk fix was asked for, so the window
/// knows which plan to build.
/// </summary>
public sealed record PageRequest(string Command, int Scan, int Key, string Value, IReadOnlyList<int> Keys, string Filter, string Check)
{
    /// <exception cref="JsonException">The message is not a JSON object.</exception>
    public static PageRequest Parse(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object.");
        return new PageRequest(
            Text(root, "cmd"), Number(root, "scan"), Number(root, "key", -1), Text(root, "value"),
            root.TryGetProperty("keys", out JsonElement keys) && keys.ValueKind == JsonValueKind.Array
                ? keys.EnumerateArray().Where(k => k.ValueKind == JsonValueKind.Number && k.TryGetInt32(out _)).Select(k => k.GetInt32()).ToList()
                : new List<int>(),
            Text(root, "filter"), Text(root, "check"));
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static int Number(JsonElement root, string name, int fallback = 0) =>
        root.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : fallback;
}
