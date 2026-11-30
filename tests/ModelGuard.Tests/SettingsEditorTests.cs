using System.Text.Json.Nodes;
using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

public class SettingsEditorTests
{
    [Fact]
    public void Unchanged_settings_give_a_project_file_with_only_the_version()
    {
        var global = new ValidationSettings();
        JsonObject json = JsonNode.Parse(ValidationSettings.ProjectJson(global, ValidationSettings.Copy(global)))!.AsObject();
        Assert.Single(json);
        Assert.Equal(ValidationSettings.CurrentSchemaVersion, (int)json["SchemaVersion"]!);
    }

    [Fact]
    public void Project_file_holds_only_the_changed_values()
    {
        var global = new ValidationSettings();
        var edited = ValidationSettings.Copy(global);
        edited.Tfm.ParameterName = "NS 3451";
        edited.Mmi.AllowedValues = new() { "200", "300" };
        edited.Scope.IncludeExisting = false;

        JsonObject json = JsonNode.Parse(ValidationSettings.ProjectJson(global, edited))!.AsObject();

        Assert.Equal("NS 3451", (string)json["Tfm"]!["ParameterName"]!);
        Assert.Single(json["Tfm"]!.AsObject());
        Assert.Single(json["Mmi"]!.AsObject());
        Assert.False((bool)json["Scope"]!["IncludeExisting"]!);
        Assert.Null(json["DoorFireRating"]);
    }

    [Fact]
    public void Saved_project_file_reproduces_the_edited_settings()
    {
        var global = new ValidationSettings();
        global.Tfm.Categories = new() { "OST_Walls" };
        var edited = ValidationSettings.Copy(global);
        edited.Tfm.Categories = new() { "OST_Walls", "OST_Doors" };
        edited.DoorFireRating.Scope = FireRatingScope.AllDoors;
        edited.Mmi.Enabled = false;

        string projectJson = ValidationSettings.ProjectJson(global, edited);
        var reloaded = ValidationSettings.Parse(ValidationSettings.Serialize(global), projectJson);

        Assert.Equal(ValidationSettings.Serialize(edited), ValidationSettings.Serialize(reloaded));
    }

    [Fact]
    public void Default_settings_are_valid() => Assert.Empty(new ValidationSettings().Validate());

    [Fact]
    public void Validation_reports_settings_that_would_check_nothing()
    {
        var s = new ValidationSettings();
        s.Tfm.ParameterName = " ";
        s.Mmi.Categories = new();
        s.Mmi.AllowedValues = new() { "300", "300" };
        s.DoorFireRating.Scope = FireRatingScope.TypeNameContains;
        s.DoorFireRating.TypeNameContains = new();

        List<string> problems = s.Validate();

        Assert.Contains(problems, p => p.StartsWith("TFM: enter the parameter name"));
        Assert.Contains(problems, p => p.StartsWith("MMI: choose at least one category"));
        Assert.Contains(problems, p => p.Contains("'300' is listed more than once"));
        Assert.Contains(problems, p => p.Contains("type name keyword"));
    }

    [Fact]
    public void Disabled_rules_are_not_validated()
    {
        var s = new ValidationSettings();
        s.Tfm.Enabled = false;
        s.Tfm.ParameterName = "";
        Assert.Empty(s.Validate());
    }

    [Fact]
    public void Category_names_must_be_Revit_names()
    {
        var s = new ValidationSettings();
        s.Tfm.Categories = new() { "Walls" };
        Assert.Contains(s.Validate(), p => p.Contains("'Walls' is not a Revit category name"));
    }

    [Theory]
    // sampled, capped, instance, type, missing, ambiguous, problem?, text starts with
    [InlineData(0, false, 0, 0, 0, 0, false, "No elements")]
    [InlineData(5, false, 0, 0, 5, 0, true, "Not found on any of 5 element(s)")]
    [InlineData(200, true, 200, 0, 0, 0, false, "Instance parameter on all 200 sampled elements")]
    [InlineData(3, false, 0, 3, 0, 0, false, "Type parameter on all 3")]
    [InlineData(10, false, 7, 0, 3, 0, true, "Mixed across 10 element(s): instance parameter on 7, missing on 3")]
    [InlineData(4, false, 2, 2, 0, 0, true, "Mixed across 4 element(s): instance parameter on 2, type parameter on 2")]
    [InlineData(4, false, 3, 0, 0, 1, true, "Mixed across 4 element(s): instance parameter on 3, more than one")]
    public void Parameter_check_wording(int sampled, bool capped, int instance, int type, int missing, int ambiguous,
        bool problem, string startsWith)
    {
        (string text, bool isProblem) = ParameterCheckText.Describe(sampled, capped, instance, type, missing, ambiguous);
        Assert.Equal(problem, isProblem);
        Assert.StartsWith(startsWith, text);
    }
}
