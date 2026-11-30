using System.Text.Json;
using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class RulesetSettingsTests
{
    [Fact]
    public void Defaults_AreThreshold90_AllEnabled()
    {
        var ruleset = new ValidationSettings().Ruleset;
        Assert.Equal(90, ruleset.ScoreThreshold);
        Assert.Equal("", ruleset.Name);
        Assert.True(ruleset.IsEnabled("CL-02"));
        Assert.Equal(Severity.Critical, ruleset.SeverityOf("CL-02"));
        Assert.Equal(Severity.Info, ruleset.SeverityOf("MH-04"));
    }

    [Fact]
    public void UnknownIdWithoutOverride_IsWarning() =>
        Assert.Equal(Severity.Warning, new ValidationSettings().Ruleset.SeverityOf("ZZ-99"));

    [Fact]
    public void Override_ChangesSeverity()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "MH-04": { "Severity": "Critical" } } } }""");
        Assert.Equal(Severity.Critical, s.Ruleset.SeverityOf("MH-04"));
    }

    [Fact]
    public void LowercaseSeverity_Parses()
    {
        var s = ValidationSettings.Parse("""{ "ruleset": { "checks": { "MH-04": { "severity": "warning" } } } }""");
        Assert.Equal(Severity.Warning, s.Ruleset.SeverityOf("MH-04"));
    }

    [Fact]
    public void Disable_TurnsCheckOff()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "CL-03": { "Enabled": false } } } }""");
        Assert.False(s.Ruleset.IsEnabled("CL-03"));
        Assert.True(s.Ruleset.IsEnabled("CL-02"));
        Assert.True(s.Ruleset.IsEnabled("cl-03"));
    }

    [Fact]
    public void UnknownCheckId_IsNamedProblem()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "CL02": {} } } }""");
        Assert.Contains("Ruleset.Checks.CL02: unknown check ID.", s.Validate());
    }

    [Fact]
    public void LowercaseCheckId_IsNamedProblem()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "cl-02": {} } } }""");
        Assert.Contains("Ruleset.Checks.cl-02: unknown check ID.", s.Validate());
    }

    [Theory]
    [InlineData(120)]
    [InlineData(-1)]
    public void ThresholdOutOfRange_IsNamedProblem(int threshold)
    {
        var s = new ValidationSettings();
        s.Ruleset.ScoreThreshold = threshold;
        Assert.Contains($"Ruleset.ScoreThreshold: must be 0–100, was {threshold}.", s.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void ThresholdAtLimits_IsValid(int threshold)
    {
        var s = new ValidationSettings();
        s.Ruleset.ScoreThreshold = threshold;
        Assert.DoesNotContain(s.Validate(), p => p.StartsWith("Ruleset."));
    }

    [Fact]
    public void MisspelledOverrideKey_IsError() =>
        Assert.ThrowsAny<JsonException>(() => ValidationSettings.Parse(
            """{ "Ruleset": { "Checks": { "MH-04": { "Severty": "Info" } } } }"""));

    [Fact]
    public void NullChecks_Normalized()
    {
        var s = ValidationSettings.Parse("""{ "Ruleset": { "Name": null, "Checks": null } }""");
        Assert.Equal("", s.Ruleset.Name);
        Assert.Empty(s.Ruleset.Checks);
        var entries = ValidationSettings.Parse("""{ "Ruleset": { "Checks": { "MH-04": null } } }""");
        Assert.Empty(entries.Ruleset.Checks);
        var section = ValidationSettings.Parse("""{ "Ruleset": null }""");
        Assert.Equal(90, section.Ruleset.ScoreThreshold);
    }

    [Fact]
    public void ProjectOverride_MergesWithGlobalChecks()
    {
        var s = ValidationSettings.Parse(
            """{ "Ruleset": { "ScoreThreshold": 80, "Checks": { "CL-03": { "Enabled": false } } } }""",
            """{ "Ruleset": { "Checks": { "MH-04": { "Severity": "Critical" } } } }""");
        Assert.Equal(80, s.Ruleset.ScoreThreshold);
        Assert.False(s.Ruleset.IsEnabled("CL-03"));
        Assert.Equal(Severity.Critical, s.Ruleset.SeverityOf("MH-04"));
    }

    [Fact]
    public void ProjectOverride_ReplacesSameCheck()
    {
        var s = ValidationSettings.Parse(
            """{ "Ruleset": { "Checks": { "CL-03": { "Enabled": false } } } }""",
            """{ "Ruleset": { "Checks": { "CL-03": { "Severity": "Info" } } } }""");
        Assert.False(s.Ruleset.IsEnabled("CL-03"));
        Assert.Equal(Severity.Info, s.Ruleset.SeverityOf("CL-03"));
    }

    [Fact]
    public void MissingRulesetSection_KeepsOldFilesValid()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "examples", "example-project.modelguard.json");
        var s = ValidationSettings.Parse("{}", File.ReadAllText(path));
        Assert.DoesNotContain(s.Validate(), p => p.StartsWith("Ruleset."));
        Assert.Equal(90, s.Ruleset.ScoreThreshold);
    }

    [Fact]
    public void Serialize_RoundTrips()
    {
        var original = new ValidationSettings();
        original.Ruleset.Name = "X";
        original.Ruleset.ScoreThreshold = 85;
        original.Ruleset.Checks["CL-03"] = new CheckOverride { Enabled = false };
        original.Ruleset.Checks["MH-04"] = new CheckOverride { Severity = Severity.Critical };
        var s = ValidationSettings.Parse(ValidationSettings.Serialize(original));
        Assert.Equal("X", s.Ruleset.Name);
        Assert.Equal(85, s.Ruleset.ScoreThreshold);
        Assert.False(s.Ruleset.IsEnabled("CL-03"));
        Assert.Equal(Severity.Critical, s.Ruleset.SeverityOf("MH-04"));
    }
}
