using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class RequirementTableTests
{
    [Fact]
    public void Bom_comments_quotes_and_physical_lines_are_preserved()
    {
        var result = RequirementTable.Parse("\uFEFF # comment\r\n\n Rule ; Category ; Property ; Required ; AllowedValues ; Pattern ; Condition ; TypeNameContains ; Source\r\n\"A; \"\"B\"\"\";OST_Walls; Code ;NO; A | | B ;[A-Z]+;hAsVaLuE: Host ; Wall | Door ; matrix\n");
        Assert.Empty(result.Errors);
        var row = Assert.Single(result.Rows);
        Assert.Equal(4, row.Line); Assert.Equal("A; \"B\"", row.Rule); Assert.Equal("OST_Walls", row.Category);
        Assert.Equal("Code", row.Property); Assert.False(row.Required); Assert.Equal(new[] { "A", "B" }, row.AllowedValues);
        Assert.Equal("[A-Z]+", row.Pattern); Assert.Equal(new RequirementCondition(ConditionKind.HasValue, "Host"), row.Condition);
        Assert.Equal(new[] { "Wall", "Door" }, row.TypeNameContains); Assert.Equal("matrix", row.Source);
    }

    [Theory]
    [InlineData(",")] [InlineData("\t")] [InlineData(";")]
    public void Delimiters_short_rows_and_defaults(string delimiter)
    {
        var result = RequirementTable.Parse($"category{delimiter}PROPERTY{delimiter}Source\nOST_Doors{delimiter}Code");
        Assert.Empty(result.Errors); var row = Assert.Single(result.Rows);
        Assert.Equal("Code", row.Rule); Assert.True(row.Required); Assert.Null(row.Pattern);
        Assert.Empty(row.Source); Assert.Empty(row.AllowedValues); Assert.Empty(row.TypeNameContains);
        Assert.Equal(new RequirementCondition(ConditionKind.Always, ""), row.Condition);
    }

    [Theory]
    [InlineData("", true)] [InlineData("YES", true)] [InlineData("ja", true)] [InlineData("TrUe", true)] [InlineData("1", true)]
    [InlineData("no", false)] [InlineData("NEI", false)] [InlineData("false", false)] [InlineData("0", false)]
    public void Required_spellings(string value, bool expected) => Assert.Equal(expected, Assert.Single(RequirementTable.Parse("Category;Property;Required\nOST_Walls;P;" + value).Rows).Required);

    [Theory]
    [InlineData("Category;Property;Other\nOST_Walls;P;x", "Line 1: unknown column 'Other'.", 1)]
    [InlineData("Property\nP", "Line 1: the header needs a 'Category' column.", 0)]
    [InlineData("Category\nOST_Walls", "Line 1: the header needs a 'Property' column.", 0)]
    [InlineData("Category;Property;property\nOST_Walls;P;Q", "Line 1: column 'property' appears twice.", 0)]
    [InlineData("Category;Property\nOST_Walls;P;extra", "Line 2: 3 values, but the header has 2 columns.", 0)]
    public void Header_and_width_errors(string text, string expected, int rows)
    {
        var result = RequirementTable.Parse(text); Assert.Equal(new[] { expected }, result.Errors); Assert.Equal(rows, result.Rows.Count);
    }

    [Fact]
    public void Every_row_error_is_reported_in_specified_order()
    {
        var result = RequirementTable.Parse("Category;Property;Required;Pattern;Condition\nost_Walls;;maybe;[;HasValue: ");
        Assert.Empty(result.Rows);
        Assert.Equal(new[] {
            "Line 2: category 'ost_Walls' is not a Revit category name (they start with OST_, e.g. OST_Walls).",
            "Line 2: property name is empty.", "Line 2: Required must be yes or no, not 'maybe'.",
            "Line 2: pattern '[' is not a valid regular expression.",
            "Line 2: unknown condition 'HasValue:'. Use HasValue:<parameter> or HostHasValue:<parameter>." }, result.Errors);
    }

    [Theory]
    [InlineData("Other:P")] [InlineData("HasValue")] [InlineData("HostHasValue:")]
    public void Invalid_conditions(string condition) => Assert.Equal($"Line 2: unknown condition '{condition}'. Use HasValue:<parameter> or HostHasValue:<parameter>.", Assert.Single(RequirementTable.Parse("Category;Property;Condition\nOST_Walls;P;" + condition).Errors));

    [Fact]
    public void Duplicate_identity_ignores_case_and_other_columns_but_keeps_distinct_conditions_and_types()
    {
        var result = RequirementTable.Parse("Category;Property;Condition;TypeNameContains;Rule\nOST_Walls;P;HostHasValue: X;A|B;R\nOST_walls;p;hosthasvalue:x;a|b;Other\nOST_Walls;P;HasValue:X;A|B;R\nOST_Walls;P;HostHasValue:Y;A|B;R\nOST_Walls;P;HostHasValue:X;B|A;R");
        Assert.Equal(new[] { "Line 3: same requirement as line 2." }, result.Errors); Assert.Equal(4, result.Rows.Count);
        Assert.Equal(ConditionKind.HostHasValue, result.Rows[0].Condition.Kind);
    }

    [Theory]
    [InlineData("")] [InlineData("\uFEFF\n # comment\r\n \t")]
    public void Empty_content_has_no_errors(string text) { var result = RequirementTable.Parse(text); Assert.Empty(result.Rows); Assert.Empty(result.Errors); }

    [Fact]
    public void Malformed_quotes_do_not_throw() => Assert.NotNull(RequirementTable.Parse("Category;Property\n\"OST_Walls;unterminated"));
}
