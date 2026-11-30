using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ModelGuard2.Dashboard;

/// <summary>One isolate the self-test ran. Error is set (and the rest may be 0) when it threw or was refused.</summary>
public sealed record SelfTestIsolate(string CheckId, int Targets, int Skipped, bool Selected,
    double OwnWorkSeconds, double TotalSeconds, IReadOnlyList<string> Filters, string? Error);

/// <summary>One PASS/FAIL line of the report.</summary>
public sealed record SelfTestLine(string Name, bool Pass, string Detail);

/// <summary>
/// What the fix-batch measurement did (plan decision D11): a real batch, applied and then rolled back. The planted
/// stale row is the one thing that must not be written, so the measurement says what happened to that row itself.
/// </summary>
public sealed record SelfTestFixBatch(string CheckId, int Planned, int Submitted, int StaleRows, int Applied,
    int Skipped, int Errors, int ReadBackOk, int UntickedUnchanged, int UntickedTotal, int RestoredOk,
    string StaleRowOutcome, bool StaleRowUnchanged,   // the planted row's own outcome ("Skipped") and value check
    bool RolledBack, double Seconds, string? Problem);

/// <summary>What the full-size batch measurement did: every ticked row, applied and then rolled back.</summary>
public sealed record SelfTestBatchTiming(string CheckId, int Submitted, int Applied, int Skipped, int Errors,
    bool RolledBack, double Seconds, string? Problem);

/// <summary>
/// What the Self-test command measured and read back, with its PASS/FAIL rules and the JSON it writes. Revit-free,
/// so the rules are unit-tested; the command fills it in Revit.
/// </summary>
public sealed record SelfTestReport(
    string Model, DateTimeOffset At, double ScanSeconds, int? Score, int Issues,
    IReadOnlyDictionary<string, int> IssuesPerCheck,
    IReadOnlyList<SelfTestIsolate> Isolates,
    IReadOnlyList<string> UserViewChanges,
    IReadOnlyList<string> LeftOverrides,
    SelfTestFixBatch? FixBatch = null,
    SelfTestBatchTiming? FixBatchTiming = null)
{
    public const double OwnWorkLimitSeconds = 1.0;
    /// <summary>How long the full-size batch may take before the measurement counts as failed.</summary>
    public const double BatchSecondsLimit = 60.0;
    public static readonly IReadOnlyList<string> DefaultChecks = new[] { "RM-01", "FR-01", "MM-01", "CL-02" };

    public IReadOnlyList<SelfTestLine> Lines()
    {
        var lines = new List<SelfTestLine>
        {
            new("scan", true, string.Format(CultureInfo.InvariantCulture,
                "{0} issues in {1:0.0} s, score {2}", Issues, ScanSeconds,
                Score?.ToString(CultureInfo.InvariantCulture) ?? "–"))
        };
        foreach (var isolate in Isolates)
        {
            string name = $"isolate {isolate.CheckId}";
            if (isolate.Error != null)
                lines.Add(new(name, false, isolate.Error));
            else if (isolate.Targets == 0)
                lines.Add(new(name, true, "nothing to isolate"));
            else
            {
                string detail = string.Format(CultureInfo.InvariantCulture,
                    "{0} elements, own work {1:0.00} s, total {2:0.0} s, selected: {3}",
                    isolate.Targets, isolate.OwnWorkSeconds, isolate.TotalSeconds, isolate.Selected ? "yes" : "no");
                if (isolate.Skipped > 0)
                    detail += string.Format(CultureInfo.InvariantCulture, ", {0} skipped", isolate.Skipped);
                lines.Add(new(name, isolate.OwnWorkSeconds < OwnWorkLimitSeconds, detail));
            }
        }
        lines.Add(new("user views unchanged", UserViewChanges.Count == 0,
            UserViewChanges.Count == 0 ? "unchanged" : string.Join("; ", UserViewChanges)));
        lines.Add(new("overrides cleared", LeftOverrides.Count == 0,
            LeftOverrides.Count == 0 ? "none left" : string.Join("; ", LeftOverrides)));
        if (FixBatch is { } batch)
            lines.Add(FixBatchLine(batch));
        if (FixBatchTiming is { } timing)
            lines.Add(FixBatchTimingLine(timing));
        return lines;
    }

    /// <summary>
    /// The fix-batch line. It passes only when the batch behaved exactly as it should: every row but the planted
    /// stale one was written, the stale one was skipped and left alone, the unticked rows were not touched, the
    /// values read back as written, and the whole thing was rolled back.
    /// </summary>
    private static SelfTestLine FixBatchLine(SelfTestFixBatch batch)
    {
        bool pass = batch.Problem == null
            && batch.Errors == 0
            && batch.Skipped == batch.StaleRows
            && batch.Applied == batch.Submitted - batch.StaleRows
            && batch.ReadBackOk == batch.Applied
            && batch.UntickedUnchanged == batch.UntickedTotal
            && batch.RestoredOk == batch.Applied
            && batch.StaleRowOutcome == "Skipped"
            && batch.StaleRowUnchanged
            && batch.RolledBack;
        string detail = string.Format(CultureInfo.InvariantCulture,
            "planned {0:N0}, submitted {1:N0} ({2:N0} stale), applied {3:N0}, skipped {4:N0}, errors {5:N0}, " +
            "read back {6:N0}/{3:N0}, unticked unchanged {7:N0}/{8:N0}, restored {9:N0}/{3:N0}, {10}, {11:0.0} s",
            batch.Planned, batch.Submitted, batch.StaleRows, batch.Applied, batch.Skipped, batch.Errors,
            batch.ReadBackOk, batch.UntickedUnchanged, batch.UntickedTotal, batch.RestoredOk,
            batch.RolledBack ? "rolled back" : "not rolled back", batch.Seconds);
        if (batch.Problem != null)
            detail += " (" + batch.Problem + ")";
        return new($"fix-batch {batch.CheckId}", pass, detail);
    }

    /// <summary>
    /// The fix-batch-size line: how long the whole batch takes. It passes only when every row was written and the
    /// batch was rolled back, and it fails when the batch took longer than the limit.
    /// </summary>
    private static SelfTestLine FixBatchTimingLine(SelfTestBatchTiming timing)
    {
        bool pass = timing.Problem == null
            && timing.Submitted > 0
            && timing.Applied == timing.Submitted
            && timing.Skipped == 0
            && timing.Errors == 0
            && timing.RolledBack
            && timing.Seconds <= BatchSecondsLimit;
        string detail = string.Format(CultureInfo.InvariantCulture, "{0:N0} of {1:N0} rows applied in {2:0.0} s ({3})",
            timing.Applied, timing.Submitted, timing.Seconds, timing.RolledBack ? "rolled back" : "not rolled back");
        if (timing.Problem != null)
            detail += " (" + timing.Problem + ")";
        return new($"fix-batch-size {timing.CheckId}", pass, detail);
    }

    public bool Passed => Lines().All(line => line.Pass);

    public string ToJson() => JsonSerializer.Serialize(new
    {
        Model, At, ScanSeconds, Score, Issues, IssuesPerCheck, Isolates, UserViewChanges, LeftOverrides,
        FixBatch, FixBatchTiming,
        Passed, Lines = Lines()
    }, new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    });

    public static string FileName(string model, DateTimeOffset at)
    {
        string name = string.IsNullOrWhiteSpace(model) ? "model" : new string(model.Select(
            character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character).ToArray());
        return name + "-" + at.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".json";
    }

    public static IReadOnlyList<string> ChecksFrom(string? selftestOnText)
    {
        var checks = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        using var reader = new StringReader(selftestOnText ?? "");
        while (reader.ReadLine() is { } line)
        {
            if (line.TrimStart().StartsWith('#'))
                continue;
            foreach (string token in Regex.Split(line, @"[,;\s]+"))
            {
                string id = token.Trim().ToUpperInvariant();
                if (id.Length > 0 && seen.Add(id))
                    checks.Add(id);
            }
        }
        return checks.Count == 0 ? DefaultChecks : checks;
    }
}
