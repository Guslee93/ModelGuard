using System.Text.Json;
using System.Text.Json.Nodes;
using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Findings from the v0.1.0..HEAD review (13 Oct 2026).</summary>
public class ReviewFixTests
{
    private const string Global = """{ "Tfm": { "ParameterName": "TFM" }, "Mmi": { "AllowedValues": [ "300", "400" ] } }""";

    [Fact]
    public void Project_keys_match_ignoring_case()
    {
        var s = ValidationSettings.Parse(Global, """{ "tfm": { "parametername": "NS 3451" } }""");
        Assert.Equal("NS 3451", s.Tfm.ParameterName);
    }

    [Fact]
    public void Misspelled_setting_is_an_error_not_ignored()
    {
        var ex = Assert.ThrowsAny<JsonException>(() =>
            ValidationSettings.Parse(Global, """{ "Tfm": { "ParamterName": "NS 3451" } }"""));
        Assert.Contains("ParamterName", ex.Message);
    }

    [Fact]
    public void Null_values_become_empty_instead_of_crashing_the_scan()
    {
        var s = ValidationSettings.Parse(Global, """{ "Mmi": { "AllowedValues": null, "Categories": null }, "Scope": null }""");
        Assert.Empty(s.Mmi.AllowedValues);
        Assert.Empty(s.Mmi.Categories);
        Assert.NotNull(s.Scope);
        Assert.Contains(s.Validate(), p => p.StartsWith("MMI: choose at least one category"));
    }

    [Fact]
    public void Values_pinned_in_the_project_file_are_kept_on_save()
    {
        var global = ValidationSettings.Parse(Global);
        const string existing = """{ "SchemaVersion": 1, "Mmi": { "AllowedValues": [ "300", "400" ] } }""";
        var edited = ValidationSettings.Parse(Global, existing);
        edited.Tfm.Enabled = false;

        JsonObject json = JsonNode.Parse(ValidationSettings.ProjectJson(global, edited, existing))!.AsObject();

        Assert.Equal(2, json["Mmi"]!["AllowedValues"]!.AsArray().Count);
        Assert.False((bool)json["Tfm"]!["Enabled"]!);
    }

    [Fact]
    public void Without_an_existing_file_values_equal_to_global_are_not_written()
    {
        var global = ValidationSettings.Parse(Global);
        JsonObject json = JsonNode.Parse(ValidationSettings.ProjectJson(global, ValidationSettings.Copy(global), null))!.AsObject();
        Assert.Null(json["Mmi"]);
    }

    [Fact]
    public void Missing_from_every_checked_element_folds_into_one_issue()
    {
        var issues = new List<ModelIssue>
        {
            new() { ElementId = 1, ParameterExists = false },
            new() { ElementId = 2, ParameterExists = false }
        };
        IReadOnlyList<ModelIssue> folded = ModelIssue.FoldMissing(issues, 2, "Door fire rating", "Doors", "Brannklasse");
        Assert.True(Assert.Single(folded).IsCategoryIssue);
    }

    [Fact]
    public void Missing_on_only_some_elements_keeps_one_row_each()
    {
        var issues = new List<ModelIssue>
        {
            new() { ElementId = 1, ParameterExists = false },
            new() { ElementId = 2, ParameterExists = true }
        };
        Assert.Equal(2, ModelIssue.FoldMissing(issues, 3, "TFM classification", "Walls", "TFM").Count);
    }
}
