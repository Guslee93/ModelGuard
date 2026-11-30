using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class ProjectSettingsTests
{
    private const string Global = """
        {
          "DoorFireRating": { "ParameterName": "Fire Rating", "NotRatedValues": [ "NR" ] },
          "Tfm": { "ParameterName": "TFM" },
          "Mmi": { "ParameterName": "MMI", "AllowedValues": [ "300", "400" ] }
        }
        """;

    [Fact]
    public void Without_a_project_file_the_global_settings_apply()
    {
        var s = ValidationSettings.Parse(Global, null);
        Assert.Equal("TFM", s.Tfm.ParameterName);
        Assert.Equal(new[] { "300", "400" }, s.Mmi.AllowedValues);
    }

    [Fact]
    public void Project_file_overrides_only_the_values_it_names()
    {
        var s = ValidationSettings.Parse(Global, """{ "Tfm": { "ParameterName": "NS 3451" } }""");
        Assert.Equal("NS 3451", s.Tfm.ParameterName);
        Assert.Equal("Fire Rating", s.DoorFireRating.ParameterName);
        Assert.Equal(new[] { "300", "400" }, s.Mmi.AllowedValues);
    }

    [Fact]
    public void Project_list_replaces_the_global_list()
    {
        var s = ValidationSettings.Parse(Global, """{ "Mmi": { "AllowedValues": [ "200" ] } }""");
        Assert.Equal(new[] { "200" }, s.Mmi.AllowedValues);
        Assert.Equal("MMI", s.Mmi.ParameterName);
    }

    [Fact]
    public void Two_projects_do_not_affect_each_other()
    {
        var a = ValidationSettings.Parse(Global, """{ "Tfm": { "Enabled": false } }""");
        var b = ValidationSettings.Parse(Global, """{ "Mmi": { "Enabled": false } }""");
        Assert.False(a.Tfm.Enabled);
        Assert.True(a.Mmi.Enabled);
        Assert.True(b.Tfm.Enabled);
        Assert.False(b.Mmi.Enabled);
    }

    [Fact]
    public void Comments_and_trailing_commas_are_allowed_in_project_files()
    {
        var s = ValidationSettings.Parse(Global, """
            {
              // this project uses its own TFM parameter
              "Tfm": { "ParameterName": "TFM-kode", },
            }
            """);
        Assert.Equal("TFM-kode", s.Tfm.ParameterName);
    }

    [Fact]
    public void File_from_a_newer_ModelGuard_is_refused()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ValidationSettings.Parse(Global, """{ "SchemaVersion": 2 }""", "global", @"C:\p\A.modelguard.json"));
        Assert.Contains("SchemaVersion 2", ex.Message);
        Assert.Contains(@"C:\p\A.modelguard.json", ex.Message);
    }

    [Fact]
    public void Invalid_project_json_names_the_file()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ValidationSettings.Parse(Global, "{ not json", "global", @"C:\p\A.modelguard.json"));
        Assert.Contains(@"C:\p\A.modelguard.json", ex.Message);
    }

    [Theory]
    [InlineData(@"C:\Projects\Skole\Skole_ARK.rvt", @"C:\Projects\Skole\Skole_ARK.modelguard.json")]
    [InlineData(@"\\server\share\Bygg A.rvt", @"\\server\share\Bygg A.modelguard.json")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("RSN://server/Project/Model.rvt", null)]
    [InlineData("Autodesk Docs://Project/Model.rvt", null)]
    [InlineData("Model.rvt", null)]
    public void Project_file_sits_next_to_the_model(string? modelPath, string? expected) =>
        Assert.Equal(expected, ValidationSettings.ProjectFilePath(modelPath));
}
