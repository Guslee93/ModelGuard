using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Settings and fix rules for the checks added from the BIM execution plan (21 Oct 2026).</summary>
public class BepSettingsTests
{
    private const string Global = """{ "Tfm": { "ParameterName": "TFM" } }""";

    [Fact]
    public void New_checks_are_off_by_default_so_existing_projects_are_unchanged()
    {
        var s = ValidationSettings.Parse(Global, null);
        Assert.False(s.Warnings.Enabled);
        Assert.False(s.Rooms.Enabled);
        Assert.False(s.Requirements.Enabled);
        Assert.Equal("", s.Requirements.File);
        Assert.Equal("", s.Mmi.TargetLevel);
        Assert.Equal("", s.Delivery.FileNamePattern);
        Assert.Null(s.Delivery.BasePointNorthM);
        Assert.Empty(s.Validate());
    }

    [Fact]
    public void Old_settings_file_without_the_new_sections_still_loads()
    {
        var s = ValidationSettings.Parse("""{ "SchemaVersion": 1, "Mmi": { "AllowedValues": [ "300", "400" ] } }""", null);
        Assert.NotNull(s.Warnings);
        Assert.NotNull(s.Delivery);
        Assert.Equal(0.01, s.Delivery.ToleranceM);
    }

    [Fact]
    public void Null_sections_and_list_entries_become_empty()
    {
        var s = ValidationSettings.Parse(Global, """{ "Warnings": null, "Requirements": { "File": null, "EmptyValues": [ null, "-" ] }, "Delivery": { "BuildingIds": [ null, "01" ] } }""");
        Assert.NotNull(s.Warnings);
        Assert.Equal("", s.Requirements.File);
        Assert.Equal(new[] { "-" }, s.Requirements.EmptyValues);
        Assert.Equal(new[] { "01" }, s.Delivery.BuildingIds);
    }

    [Theory]
    [InlineData("400", null)]
    [InlineData("", null)]
    [InlineData("4OO", "MMI: the delivery target '4OO' is not a level number, e.g. 400.")]
    [InlineData("425", "MMI: the delivery target '425' is not one of the allowed values.")]
    public void Mmi_target_must_be_an_allowed_level(string target, string? problem)
    {
        var s = ValidationSettings.Parse(Global, $$"""{ "Mmi": { "TargetLevel": "{{target}}" } }""");
        if (problem == null)
            Assert.Empty(s.Validate());
        else
            Assert.Contains(problem, s.Validate());
    }

    [Fact]
    public void Requirements_switched_on_need_a_file()
    {
        var s = ValidationSettings.Parse(Global, """{ "Requirements": { "Enabled": true } }""");
        Assert.Contains("Requirements: choose the requirements file, or switch the check off.", s.Validate());
    }

    [Fact]
    public void Delivery_patterns_and_tolerance_are_validated()
    {
        var s = ValidationSettings.Parse(Global, """{ "Delivery": { "FileNamePattern": "(", "SheetNumberPattern": "^\\d{2}$", "ToleranceM": 0 } }""");
        List<string> problems = s.Validate();
        Assert.Contains("Before delivery: the file name pattern is not a valid regular expression.", problems);
        Assert.DoesNotContain("Before delivery: the sheet number pattern is not a valid regular expression.", problems);
        Assert.Contains("Before delivery: the coordinate tolerance must be more than 0 m.", problems);
    }

    [Fact]
    public void ExampleProject_example_project_file_is_valid()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "examples", "example-project.modelguard.json");
        var s = ValidationSettings.Parse(Global, File.ReadAllText(path));
        Assert.Empty(s.Validate());
        Assert.Equal("400", s.Mmi.TargetLevel);
        Assert.Contains("09", s.Delivery.BuildingIds);
    }

    [Fact]
    public void Example_requirements_file_parses_without_errors()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "examples", "requirements-example.csv");
        RequirementTableResult table = RequirementTable.Parse(File.ReadAllText(path));
        Assert.Empty(table.Errors);
        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(ConditionKind.HostHasValue, table.Rows[1].Condition.Kind);
        Assert.True(RequirementCheck.PatternMatches(table.Rows[0].Pattern!, "R'w 44 dB"));
    }

    [Fact]
    public void Fix_must_match_the_requirement_pattern()
    {
        var issue = new ModelIssue { ParameterName = "Lydklasse", ValuePattern = @"R'w \d{2} dB" };
        Assert.Null(FixDecision.InputProblem(issue, "R'w 44 dB", "Text"));
        Assert.Equal("'44' does not have the required Lydklasse format (R'w \\d{2} dB).", FixDecision.InputProblem(issue, "44", "Text"));
    }

    [Fact]
    public void Requirement_fix_follows_the_scan_rules()
    {
        var issue = new ModelIssue
        {
            ParameterName = "Brannmotstand", AllowedValues = new[] { "EI 60" }, AllowedValuesIgnoreCase = true,
            EmptyValues = new[] { "NR", "-" }
        };
        Assert.Null(FixDecision.InputProblem(issue, "ei 60", "Text"));
        Assert.Equal("'NR' counts as not filled in for Brannmotstand. Enter the actual value.", FixDecision.InputProblem(issue, "NR", "Text"));
        // MMI and other rules keep comparing exactly.
        var mmi = new ModelIssue { ParameterName = "MMI", AllowedValues = new[] { "EI 60" } };
        Assert.NotNull(FixDecision.InputProblem(mmi, "ei 60", "Text"));
    }

    [Fact]
    public void Passing_counts_elements_not_issue_rows()
    {
        var summary = new RuleSummary
        {
            RuleName = "Rooms", ElementsChecked = 3,
            Checked = new[] { new CheckedElement(1, "Rooms", true, "101"), new CheckedElement(2, "Rooms", false, "102"), new CheckedElement(3, "Rooms", true, "103") }
        };
        var issues = new[] { new ModelIssue { RuleName = "Rooms", ElementId = 2 }, new ModelIssue { RuleName = "Rooms", ElementId = 2 } };
        Assert.Equal(2, CheckedElement.Passing(summary, issues));
        Assert.Contains("<td>2 (67%)</td>", SelfCheckReport.Html(new ReportInput("M", "", "", DateTimeOffset.UnixEpoch, "", new[] { summary },
            issues, Array.Empty<string>(), null, null)));
    }

    [Fact]
    public void Issues_without_a_parameter_have_model_scope()
    {
        Assert.Equal("Model", new ModelIssue { ParameterExists = true, IsModelCheck = true }.ParameterScope);
        Assert.Equal("Instance", new ModelIssue { ParameterExists = true, ParameterName = "MMI" }.ParameterScope);
        Assert.Equal("Missing", new ModelIssue { ParameterExists = false }.ParameterScope);
    }

    [Fact]
    public void Every_warning_kind_has_a_label_reason_and_action()
    {
        foreach (WarningKind kind in Enum.GetValues<WarningKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(WarningKinds.Label(kind)));
            Assert.False(string.IsNullOrWhiteSpace(WarningKinds.Why(kind)));
            Assert.False(string.IsNullOrWhiteSpace(WarningKinds.Action(kind)));
        }
        Assert.Contains("BEP 14.3", WarningKinds.Why(WarningKind.DuplicateInstances));
    }
}
