using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>MG-13: approved TFM / NS 3451 code lists.</summary>
public class CodeListTests
{
    private const string File = """
        Kode;Beskrivelse
        # Bygning
        231;Bærende yttervegger
        232 ; Utvendig kledning
        "241";Bærende innervegger

        =244.001-RV01
        """;

    [Fact]
    public void Codes_are_the_first_field_of_each_line()
    {
        var list = CodeList.Parse(File, CodeMatch.Exact, "test");
        Assert.Equal(4, list.Count);
        Assert.True(list.Accepts("232"));
        Assert.True(list.Accepts("241"));
        Assert.True(list.Accepts("=244.001-RV01"));
    }

    [Fact]
    public void Header_and_comment_lines_are_not_codes()
    {
        var list = CodeList.Parse(File, CodeMatch.Exact, "test");
        Assert.False(list.Accepts("Kode"));
        Assert.False(list.Accepts("# Bygning"));
    }

    [Theory]
    [InlineData(" 231 ", true)]
    [InlineData("231.01", false)]
    [InlineData("239", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Exact_match_ignores_spaces_only(string? value, bool accepted) =>
        Assert.Equal(accepted, CodeList.Parse(File, CodeMatch.Exact, "test").Accepts(value));

    [Theory]
    [InlineData("231", true)]
    [InlineData("231.01", true)]
    [InlineData("231-RV01", true)]
    [InlineData("23", false)]
    [InlineData("239", false)]
    public void Prefix_match_accepts_values_that_start_with_an_approved_code(string value, bool accepted) =>
        Assert.Equal(accepted, CodeList.Parse(File, CodeMatch.Prefix, "test").Accepts(value));

    [Fact]
    public void Comma_and_tab_separated_lists_work() =>
        Assert.True(CodeList.Parse("Code,Description\r\n231,Walls\r\n232\tCladding", CodeMatch.Exact, "t").Accepts("232"));

    [Theory]
    [InlineData("", null, null)]
    [InlineData("codes.txt", @"C:\Projects\Skole", @"C:\Projects\Skole\codes.txt")]
    [InlineData(@"..\Felles\tfm.csv", @"C:\Projects\Skole", @"C:\Projects\Felles\tfm.csv")]
    [InlineData("codes.txt", null, @"C:\Addins\ModelGuard\codes.txt")]
    [InlineData(@"D:\Standards\ns3451.txt", @"C:\Projects\Skole", @"D:\Standards\ns3451.txt")]
    public void Relative_paths_start_from_the_model_folder(string file, string? modelFolder, string? expected) =>
        Assert.Equal(expected, CodeList.ResolvePath(file, modelFolder, @"C:\Addins\ModelGuard"));

    [Fact]
    public void Old_settings_files_have_no_code_list()
    {
        var s = ValidationSettings.Parse("""{ "Tfm": { "ParameterName": "TFM" } }""");
        Assert.Equal("", s.Tfm.ApprovedCodesFile);
        Assert.Equal(CodeMatch.Exact, s.Tfm.CodeMatch);
    }

    [Fact]
    public void Project_file_can_point_to_its_code_list()
    {
        var s = ValidationSettings.Parse("{}", """{ "Tfm": { "ApprovedCodesFile": "tfm-koder.csv", "CodeMatch": "Prefix" } }""");
        Assert.Equal("tfm-koder.csv", s.Tfm.ApprovedCodesFile);
        Assert.Equal(CodeMatch.Prefix, s.Tfm.CodeMatch);
    }

    [Fact]
    public void Unreadable_list_is_one_unverified_issue_not_invalid_values()
    {
        ModelIssue issue = ModelIssue.CodeListUnavailable("TFM classification", "TFM", @"C:\p\tfm.csv", "file not found", 12);
        Assert.True(issue.IsCategoryIssue);
        Assert.Equal("(not verified)", issue.CurrentValue);
        Assert.Equal("Not verified", issue.ParameterScope);
        Assert.False(issue.ParameterExists); // so it can't be "fixed"
        Assert.Contains("12 filled-in TFM value(s) were not verified", issue.Description);
    }
}
