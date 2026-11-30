using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ModelGuard2.Dashboard;

/// <summary>Open issue counts from one scan, for the trend chart.</summary>
public sealed record HistoryEntry(DateTimeOffset ScannedAt, int Affected, int Fire, int Tfm, int Mmi);

/// <summary>
/// The last scans of a model, in %APPDATA%\ModelGuard\history. Written only by ModelGuard 2.0. A convenience:
/// a missing or broken file means an empty trend, never a failed scan.
/// </summary>
public static class ScanHistory
{
    public const int MaxEntries = 30;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public static string PathFor(string modelTitle, string modelKey, string? root = null)
    {
        string title = new(modelTitle.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).Take(40).ToArray());
        if (title.Length == 0) title = "model";
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(modelKey.ToLowerInvariant())))[..8].ToLowerInvariant();
        return Path.Combine(root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModelGuard", "history"), $"{title}-{hash}.json");
    }

    public static List<HistoryEntry> Load(string path)
    {
        try
        {
            var entries = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(path), JsonOptions);
            return entries == null || entries.Any(e => e == null) ? new() : entries;
        }
        catch (Exception) { return new(); }
    }

    public static List<HistoryEntry> Append(string path, HistoryEntry entry)
    {
        List<HistoryEntry> entries = Load(path);
        entries.Add(entry);
        entries = entries.OrderBy(e => e.ScannedAt).TakeLast(MaxEntries).ToList();
        try
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, JsonSerializer.Serialize(entries, JsonOptions));
        }
        catch (Exception) { /* History must not prevent a scan from completing. */ }
        return entries;
    }
}
