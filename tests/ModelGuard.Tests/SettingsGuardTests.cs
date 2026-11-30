using ModelGuard.Models;
using ModelGuard2.Dashboard;
using Xunit;

namespace ModelGuard.Tests;

public class SettingsGuardTests
{
    private const string ModelA = @"C:\P\A.rvt", ModelB = @"C:\P\B.rvt";

    private static LoadedSettings Loaded(Action<ValidationSettings>? change = null)
    {
        var s = new ValidationSettings();
        change?.Invoke(s);
        return new LoadedSettings(s, new ValidationSettings(), "global.json", null, null);
    }

    private static Func<string?, LoadedSettings> Returns(LoadedSettings loaded) => _ => loaded;
    private static readonly Func<string?, LoadedSettings> Broken =
        _ => throw new InvalidOperationException("Settings file is not valid JSON: LineNumber: 3");

    [Fact]
    public void ValidSettings_AreUsed()
    {
        LoadedSettings good = Loaded();
        GuardedSettings result = new SettingsGuard().Load(ModelA, Returns(good));

        Assert.Same(good, result.Settings);
        Assert.Null(result.Problem);
        Assert.False(result.UsingLastValid);
    }

    [Fact]
    public void BrokenFile_AfterValid_UsesLastValid()
    {
        var guard = new SettingsGuard();
        LoadedSettings good = Loaded(s => s.Ruleset.ScoreThreshold = 80);
        guard.Load(ModelA, Returns(good));

        GuardedSettings result = guard.Load(ModelA, Broken);

        Assert.Same(good, result.Settings);
        Assert.True(result.UsingLastValid);
        Assert.Contains("LineNumber: 3", result.Problem);
    }

    [Fact]
    public void BrokenFile_WithoutLastValid_Throws() =>
        Assert.Throws<InvalidOperationException>(() => new SettingsGuard().Load(ModelA, Broken));

    [Fact]
    public void BrokenFile_ForAnotherModel_Throws()
    {
        var guard = new SettingsGuard();
        guard.Load(ModelA, Returns(Loaded()));

        Assert.Throws<InvalidOperationException>(() => guard.Load(ModelB, Broken));
    }

    [Fact]
    public void RulesetProblem_AfterValid_UsesLastValid()
    {
        var guard = new SettingsGuard();
        LoadedSettings good = Loaded();
        guard.Load(ModelA, Returns(good));

        GuardedSettings result = guard.Load(ModelA, Returns(Loaded(s => s.Ruleset.ScoreThreshold = 120)));

        Assert.Same(good, result.Settings);
        Assert.True(result.UsingLastValid);
        Assert.Equal("Ruleset.ScoreThreshold: must be 0–100, was 120.", result.Problem);
    }

    [Fact]
    public void RulesetProblem_WithoutLastValid_UsesCatalogueDefaults()
    {
        GuardedSettings result = new SettingsGuard().Load(ModelA, Returns(Loaded(s =>
            s.Ruleset.Checks["CL02"] = new CheckOverride { Enabled = false })));

        Assert.False(result.UsingLastValid);
        Assert.Equal("Ruleset.Checks.CL02: unknown check ID.", result.Problem);
        Assert.Empty(result.Settings.Settings.Ruleset.Checks);
        Assert.Equal(90, result.Settings.Settings.Ruleset.ScoreThreshold);
    }

    [Fact]
    public void RulesetProblem_IsNotRememberedAsValid()
    {
        var guard = new SettingsGuard();
        guard.Load(ModelA, Returns(Loaded(s => s.Ruleset.ScoreThreshold = 120)));

        Assert.Throws<InvalidOperationException>(() => guard.Load(ModelA, Broken));
    }

    [Fact]
    public void OtherSettingsProblems_DoNotBlockTheRuleset()
    {
        // Problems outside the Ruleset are the settings editor's to report, as before: the scan uses the file.
        LoadedSettings loaded = Loaded(s => { s.Tfm.Enabled = true; s.Tfm.Categories.Clear(); });
        Assert.NotEmpty(loaded.Settings.Validate());

        GuardedSettings result = new SettingsGuard().Load(ModelA, Returns(loaded));

        Assert.Same(loaded, result.Settings);
        Assert.Null(result.Problem);
    }

    [Fact]
    public void FixedFile_ReplacesLastValid()
    {
        var guard = new SettingsGuard();
        guard.Load(ModelA, Returns(Loaded(s => s.Ruleset.ScoreThreshold = 80)));
        LoadedSettings fixedFile = Loaded(s => s.Ruleset.ScoreThreshold = 70);
        guard.Load(ModelA, Returns(fixedFile));

        Assert.Same(fixedFile, guard.Load(ModelA, Broken).Settings);
    }
}
