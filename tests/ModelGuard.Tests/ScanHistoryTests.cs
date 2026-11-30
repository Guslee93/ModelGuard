using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class ScanHistoryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "ModelGuardTests-" + Guid.NewGuid());

    [Fact]
    public void Paths_are_safe_stable_case_insensitive_and_key_specific()
    {
        string path = ScanHistory.PathFor("A:B/C", "KEY", root);
        Assert.Equal(path, ScanHistory.PathFor("A:B/C", "key", root));
        Assert.NotEqual(path, ScanHistory.PathFor("A:B/C", "another", root));
        Assert.StartsWith("A_B_C-", Path.GetFileName(path));
        Assert.StartsWith("model-", Path.GetFileName(ScanHistory.PathFor("", "key", root)));
        Assert.Equal(54, Path.GetFileName(ScanHistory.PathFor(new string('a', 50), "key", root)).Length);
    }

    [Fact]
    public void Append_keeps_the_newest_thirty_in_time_order_and_writes_snake_case()
    {
        string path = Path.Combine(root, "nested", "history.json");
        Assert.Empty(ScanHistory.Load(path));
        var now = DateTimeOffset.UtcNow;
        for (int i = 34; i >= 0; i--)
            ScanHistory.Append(path, new(now.AddDays(i), i, 1, 2, 3));
        var entries = ScanHistory.Load(path);
        Assert.Equal(30, entries.Count);
        Assert.Equal(Enumerable.Range(5, 30), entries.Select(e => e.Affected));
        Assert.Contains("\"scanned_at\":", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("invalid json")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void Corrupt_history_can_be_replaced_by_a_new_entry(string content)
    {
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "history.json");
        File.WriteAllText(path, content);
        Assert.Empty(ScanHistory.Load(path));
        var entry = new HistoryEntry(DateTimeOffset.UtcNow, 4, 1, 2, 1);
        Assert.Equal(entry, Assert.Single(ScanHistory.Append(path, entry)));
        Assert.Equal(entry, Assert.Single(ScanHistory.Load(path)));
    }

    [Fact]
    public void Unreadable_paths_and_failed_saves_do_not_interrupt_scanning()
    {
        Directory.CreateDirectory(root);
        Assert.Empty(ScanHistory.Load(root));
        Assert.Single(ScanHistory.Append(root, new(DateTimeOffset.UtcNow, 0, 0, 0, 0)));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
