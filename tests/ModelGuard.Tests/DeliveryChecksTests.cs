using System.Globalization;
using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class DeliveryChecksTests
{
    [Theory]
    [InlineData("A_x", " ", "", CheckStatus.Skipped, "No file name pattern set in settings.")]
    [InlineData("A_x", "[", "", CheckStatus.Fail, "The file name pattern in settings is not valid: [")]
    [InlineData("xA", "A", "", CheckStatus.Fail, "'xA' does not match the pattern A.")]
    [InlineData("A_x", ".*", " A |B ", CheckStatus.Pass, "'A_x' matches the naming rule.")]
    [InlineData("a_x", ".*", " A |B ", CheckStatus.Fail, "Bygg-ID 'a' is not one of A, B.")]
    [InlineData("A", "A", "A", CheckStatus.Pass, "'A' matches the naming rule.")]
    public void File_name_text_and_building_ids(string name, string pattern, string ids, CheckStatus status, string detail) =>
        Assert.Equal(new DeliveryCheckResult("File name", status, detail, "BEP 14.1"), DeliveryChecks.FileName(name, pattern, ids.Length == 0 ? Array.Empty<string>() : ids.Split('|')));

    [Theory]
    [InlineData(true, CheckStatus.Pass, "Length unit: mm.")]
    [InlineData(false, CheckStatus.Fail, "Length unit is mm. The project models in metric SI units.")]
    public void Units_text(bool metric, CheckStatus status, string detail) => Assert.Equal(new DeliveryCheckResult("Units", status, detail, "BEP 14.9"), DeliveryChecks.Units("mm", metric));

    [Fact]
    public void Coordinates_compare_only_given_axes_and_include_tolerance_boundary()
    {
        Assert.Equal(new DeliveryCheckResult("Coordinates", CheckStatus.Skipped, "No project coordinates set in settings.", "BEP 4"), DeliveryChecks.Coordinates(null, null, null, 0, 0, 0, 0));
        var pass = DeliveryChecks.Coordinates(1, null, null, 1.5, 20, 30, .5);
        Assert.Equal(CheckStatus.Pass, pass.Status);
        Assert.Equal("Project base point N 1.500 m, E 20.000 m, Z 30.000 m (within 0.5 m of the BEP).", pass.Detail);
        var fail = DeliveryChecks.Coordinates(1, 2, 3, 2, 3, 4, .5);
        Assert.Equal(CheckStatus.Fail, fail.Status);
        Assert.Equal("Project base point differs from the BEP: N 2.000 m, expected 1.000 m; E 3.000 m, expected 2.000 m; Z 4.000 m, expected 3.000 m.", fail.Detail);
        Assert.Equal(CheckStatus.Fail, DeliveryChecks.Coordinates(1, null, null, 1.50001, 0, 0, .5).Status);
        Assert.Equal(CheckStatus.Pass, DeliveryChecks.Coordinates(1, 2, 3, 1, 2, 3, 0).Status);
    }

    [Fact]
    public void Links_list_all_nonzero_items_in_order()
    {
        Assert.Equal(new DeliveryCheckResult("Links and imports", CheckStatus.Pass, "No links or imports.", "BEP 12.2"), DeliveryChecks.Links(0, 0, 0, 0));
        Assert.Equal(new DeliveryCheckResult("Links and imports", CheckStatus.Warn, "1 Revit link(s), 2 CAD link(s), 3 CAD import(s), 4 image import(s). The final delivery must be cleaned of links and imports.", "BEP 12.2"), DeliveryChecks.Links(1, 2, 3, 4));
        Assert.Equal("2 CAD import(s). The final delivery must be cleaned of links and imports.", DeliveryChecks.Links(0, 0, 2, 0).Detail);
    }

    [Theory]
    [InlineData(" ", CheckStatus.Skipped, "No sheet number pattern set in settings.")]
    [InlineData("[", CheckStatus.Fail, "The sheet number pattern in settings is not valid: [")]
    [InlineData(".*", CheckStatus.Skipped, "The model has no sheets.")]
    public void Sheet_prechecks(string pattern, CheckStatus status, string detail) => Assert.Equal(new DeliveryCheckResult("Sheet numbers", status, detail, "BEP 14.2 / DAK manual"), DeliveryChecks.SheetNumbers(Array.Empty<string>(), pattern));

    [Fact]
    public void Sheet_failures_preserve_order_and_limit_listing()
    {
        Assert.Equal("3 of 4 sheet numbers don't match A: z, y and 1 more.", DeliveryChecks.SheetNumbers(new[] { "z", "A", "y", "x" }, "A", 2).Detail);
        Assert.Equal("2 of 2 sheet numbers don't match A: z, y.", DeliveryChecks.SheetNumbers(new[] { "z", "y" }, "A").Detail);
        Assert.Equal("All 2 sheet numbers match.", DeliveryChecks.SheetNumbers(new[] { "A", "B" }, "A|B").Detail);
        Assert.Equal(CheckStatus.Fail, DeliveryChecks.SheetNumbers(new[] { "xA" }, "A").Status);
        Assert.Contains(" and 1 more.", DeliveryChecks.SheetNumbers(Enumerable.Repeat("x", 11).ToArray(), "A").Detail);
    }

    [Fact]
    public void Formatting_uses_invariant_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO"); Assert.Contains("N 1.500", DeliveryChecks.Coordinates(1.5, null, null, 1.5, 0, 0, .01).Detail); }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
