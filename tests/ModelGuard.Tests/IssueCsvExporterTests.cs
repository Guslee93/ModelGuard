using System.Text;
using ModelGuard.Models;
using ModelGuard.Services;
using Xunit;

namespace ModelGuard.Tests;

public class IssueCsvExporterTests
{
    private static readonly ExportContext Context =
        new("GK_TEST_QA", @"C:\Projects\GK_TEST_QA.rvt", new DateTime(2026, 10, 12, 14, 30, 5), "Phase: New Construction", "All rules");

    private static ModelIssue Issue(string name = "Single-Flush: 0915 x 2134mm", string value = "") => new()
    {
        RuleName = "Door fire rating",
        Category = "Doors",
        ElementId = 353972,
        ElementUniqueId = "abc-123",
        ElementName = name,
        ParameterName = "Fire Rating",
        ParameterExists = true,
        IsTypeParameter = true,
        CurrentValue = value,
        Description = "Fire rating is empty.",
        SuggestedAction = "Set it on the door type."
    };

    [Theory]
    [InlineData("plain", ",", "plain")]
    [InlineData("a,b", ",", "\"a,b\"")]
    [InlineData("a,b", ";", "a,b")]
    [InlineData("a;b", ";", "\"a;b\"")]
    [InlineData("say \"EI 60\"", ",", "\"say \"\"EI 60\"\"\"")]
    [InlineData("line1\nline2", ",", "\"line1\nline2\"")]
    [InlineData("line1\r\nline2", ",", "\"line1\r\nline2\"")]
    [InlineData("", ",", "")]
    [InlineData(null, ",", "")]
    [InlineData(" padded ", ",", "\" padded \"")]
    [InlineData("Dør i brannvegg – Æ Ø Å", ",", "Dør i brannvegg – Æ Ø Å")]
    public void Fields_are_escaped(string? value, string delimiter, string expected) =>
        Assert.Equal(expected, IssueCsvExporter.Escape(value, delimiter));

    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+1", "'+1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("-30", "-30")]
    [InlineData("-2.5", "-2.5")]
    [InlineData("-1+2", "'-1+2")]
    [InlineData("-cmd|' /C calc'!A0", "'-cmd|' /C calc'!A0")]
    [InlineData("-", "'-")]
    [InlineData("-1.", "'-1.")]
    [InlineData("-1.2.3", "'-1.2.3")]
    public void Formula_like_values_cannot_run_in_excel(string value, string expected) =>
        Assert.Equal(expected, IssueCsvExporter.Escape(value, ","));

    [Fact]
    public void Csv_has_header_and_one_row_per_issue_with_every_field()
    {
        string csv = IssueCsvExporter.ToCsv(new[] { Issue(), Issue("Dør, EI60") }, Context, ";");
        string[] lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, lines.Length);
        Assert.Equal(string.Join(";", IssueCsvExporter.Header), lines[0]);
        Assert.Equal(new[] { "TFM location (part)", "TFM system (part)", "TFM component type (part)", "TFM suggestion" },
            IssueCsvExporter.Header[11..15]);
        Assert.Equal(
            "Door fire rating;Doors;353972;abc-123;Single-Flush: 0915 x 2134mm;Fire Rating;Type;;;Fire rating is empty.;" +
            @"Set it on the door type.;;;;;GK_TEST_QA;C:\Projects\GK_TEST_QA.rvt;2026-10-12 14:30:05;Phase: New Construction;All rules;",
            lines[1]);
        Assert.StartsWith("Door fire rating;Doors;353972;abc-123;Dør, EI60;", lines[2]);
    }

    [Fact]
    public void Tfm_parts_and_suggestion_are_exported()
    {
        string[] names = { "Plasserings-ID", "Systemforekomst-ID", "Komponenttype-ID" };
        var issue = new ModelIssue
        {
            Tfm = new TfmIssueDetails
            {
                Parts = new[]
                {
                    new TfmPartValue(names[0], "03", "Instance"),
                    new TfmPartValue(names[1], "2420.008", "Type"),
                    new TfmPartValue(names[2], "", "Type")
                },
                Diagnosis = TfmDiagnosis.Diagnose("++03=2420.008%AVD.008",
                    new[] { "03", "2420.008", "" }, names, new TfmFormat())
            }
        };

        string[] fields = IssueCsvExporter.ToCsv(new[] { issue }, Context, ";").Split("\r\n")[1].Split(';');

        Assert.Equal(new[] { "03 (instance)", "2420.008 (type)", "(empty) (type)", "Komponenttype-ID → AVD.008" },
            fields[11..15]);
    }

    [Fact]
    public void Allowed_values_are_listed_in_one_cell()
    {
        var issue = new ModelIssue { RuleName = "MMI", AllowedValues = new[] { "300", "400" } };
        string row = IssueCsvExporter.ToCsv(new[] { issue }, Context, ",").Split("\r\n")[1];
        Assert.Contains(",300 400,", row);
    }

    [Fact]
    public void File_is_utf8_with_bom_and_keeps_norwegian_characters()
    {
        string path = Path.Combine(Path.GetTempPath(), $"mg_test_{Guid.NewGuid():N}.csv");
        try
        {
            IssueCsvExporter.Write(path, new[] { Issue("Dør Æ Ø Å") }, Context, ";");
            byte[] bytes = File.ReadAllBytes(path);

            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            Assert.Contains("Dør Æ Ø Å", Encoding.UTF8.GetString(bytes));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Empty_export_still_has_a_header()
    {
        string csv = IssueCsvExporter.ToCsv(Array.Empty<ModelIssue>(), Context, ",");
        Assert.Equal(string.Join(",", IssueCsvExporter.Header) + "\r\n", csv);
    }

    [Theory]
    [InlineData("GK_TEST_QA", "ModelGuard_GK_TEST_QA_20261012-1430.csv")]
    [InlineData("Project.rvt", "ModelGuard_Project_20261012-1430.csv")]
    [InlineData("A/B:C*?", "ModelGuard_A_B_C___20261012-1430.csv")]
    [InlineData("", "ModelGuard_model_20261012-1430.csv")]
    public void Suggested_file_name_is_safe(string title, string expected) =>
        Assert.Equal(expected, IssueCsvExporter.SuggestedFileName(title, new DateTime(2026, 10, 12, 14, 30, 0)));
}
