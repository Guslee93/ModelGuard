using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Findings from the health check after removing the test-data add-in (20 Oct 2026).</summary>
public class HealthCheckFixTests
{
    private const string Global = """{ "Tfm": { "ParameterName": "TFM" }, "Mmi": { "AllowedValues": [ "300", "400" ] } }""";

    [Theory]
    [InlineData("""{ "Scope": { "DesignOptions": 99 } }""", "Scope.DesignOptions")]
    [InlineData("""{ "DoorFireRating": { "Scope": 99 } }""", "DoorFireRating.Scope")]
    [InlineData("""{ "Tfm": { "CodeMatch": 99 } }""", "Tfm.CodeMatch")]
    public void Undefined_enum_number_is_a_settings_error(string project, string name)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ValidationSettings.Parse(Global, project));
        Assert.Contains(name, ex.Message);
    }

    [Fact]
    public void Defined_enum_number_is_still_accepted()
    {
        var s = ValidationSettings.Parse(Global, """{ "Tfm": { "CodeMatch": 1 } }""");
        Assert.Equal(CodeMatch.Prefix, s.Tfm.CodeMatch);
    }

    [Fact]
    public void Null_list_entries_are_dropped_instead_of_crashing_validate()
    {
        var s = ValidationSettings.Parse(Global, """{ "Mmi": { "AllowedValues": [ null, "300" ], "Categories": [ null, "OST_Walls" ] } }""");
        Assert.Equal(new[] { "300" }, s.Mmi.AllowedValues);
        Assert.Equal(new[] { "OST_Walls" }, s.Mmi.Categories);
        Assert.Empty(s.Validate());
    }

    [Fact]
    public void Schema_version_check_ignores_case()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ValidationSettings.Parse(Global, """{ "schemaVersion": 99 }"""));
        Assert.Contains("SchemaVersion 99", ex.Message);
    }

    [Fact]
    public void Section_pinned_to_null_stays_pinned_on_save()
    {
        const string project = """{ "Scope": null }""";
        var global = ValidationSettings.Parse(Global, null);
        var edited = ValidationSettings.Parse(Global, project);
        edited.Mmi.Enabled = !edited.Mmi.Enabled; // an unrelated change

        string json = ValidationSettings.ProjectJson(global, edited, project);

        // Global settings with a different scope must not reach this project after the save.
        var laterGlobal = """{ "Tfm": { "ParameterName": "TFM" }, "Scope": { "Phase": "Existing" } }""";
        var reloaded = ValidationSettings.Parse(laterGlobal, json);
        Assert.Equal("", reloaded.Scope.Phase);
    }

    private static ModelIssue Issue(IReadOnlyList<string>? allowed = null, string? blocked = null) => new()
    {
        StorageType = "Text",
        AllowedValues = allowed,
        FixBlockedReason = blocked
    };

    [Fact]
    public void Fix_is_refused_when_blocked()
    {
        string? problem = FixDecision.InputProblem(Issue(blocked: "The approved TFM code list could not be read"), "++03=2420.001", "Text");
        Assert.Equal("The approved TFM code list could not be read", problem);
    }

    [Fact]
    public void Empty_input_is_refused_first()
    {
        Assert.StartsWith("Enter a value", FixDecision.InputProblem(Issue(blocked: "blocked"), "", "Text"));
    }

    [Fact]
    public void Integer_parameter_cannot_store_leading_zeros()
    {
        string? problem = FixDecision.InputProblem(Issue(new[] { "000", "300" }), "000", "Integer");
        Assert.NotNull(problem);
        Assert.Contains("saved as '0'", problem);
    }

    [Fact]
    public void Integer_parameter_compares_the_stored_number()
    {
        Assert.Null(FixDecision.InputProblem(Issue(new[] { "0", "300" }), "000", "Integer"));
        Assert.Null(FixDecision.InputProblem(Issue(new[] { "0", "300" }), "300", "Integer"));
        Assert.Contains("not an allowed value", FixDecision.InputProblem(Issue(new[] { "0", "300" }), "250", "Integer"));
    }

    [Fact]
    public void Storage_of_the_parameter_being_written_wins_over_the_scanned_one()
    {
        // Scanned as Text, but the type was changed to one with an integer parameter before the fix.
        Assert.Contains("saved as '0'", FixDecision.InputProblem(Issue(new[] { "000", "300" }), "000", "Integer"));
    }

    [Fact]
    public void Text_parameter_keeps_leading_zeros()
    {
        Assert.Null(FixDecision.InputProblem(Issue(new[] { "000", "300" }), "000", "Text"));
        Assert.Contains("not an allowed value", FixDecision.InputProblem(Issue(new[] { "000", "300" }), "0", "Text"));
    }
}
