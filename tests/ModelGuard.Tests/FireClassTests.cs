using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>FR-02: reading fire classes as people type them, and comparing a door with its host wall.</summary>
public class FireClassTests
{
    [Theory]
    [InlineData("EI30", 30)]
    [InlineData("EI60", 60)]
    [InlineData("EI120", 120)]
    public void Parse_ProjectFormat(string text, int minutes)
    {
        FireClass? parsed = FireClass.Parse(text);

        Assert.NotNull(parsed);
        Assert.Equal(FireCriteria.EI, parsed.Criteria);
        Assert.Equal(minutes, parsed.Minutes);
    }

    [Theory]
    [InlineData("EI 30", 30)]
    [InlineData(" ei 60 ", 60)]
    public void Parse_WithSpaces(string text, int minutes)
    {
        FireClass? parsed = FireClass.Parse(text);

        Assert.NotNull(parsed);
        Assert.Equal(FireCriteria.EI, parsed.Criteria);
        Assert.Equal(minutes, parsed.Minutes);
    }

    [Theory]
    [InlineData("EI2 30", 30)]
    [InlineData("EI1 60", 60)]
    [InlineData("EI2 30-Sa", 30)]
    [InlineData("EI230-C5-Sa", 30)]
    public void Parse_SubClass(string text, int minutes)
    {
        FireClass? parsed = FireClass.Parse(text);

        Assert.NotNull(parsed);
        Assert.Equal(FireCriteria.EI, parsed.Criteria);
        Assert.Equal(minutes, parsed.Minutes);
    }

    [Fact]
    public void Parse_TwoDigitMinutesPreferred()
    {
        FireClass? parsed = FireClass.Parse("EI120");

        Assert.NotNull(parsed);
        // 120 minutes, not a sub-class 1 followed by 20.
        Assert.Equal(120, parsed.Minutes);
    }

    [Theory]
    [InlineData("E30", FireCriteria.E, 30)]
    [InlineData("EW60", FireCriteria.EW, 60)]
    [InlineData("REI60", FireCriteria.EI, 60)]
    public void Parse_OtherCriteria(string text, FireCriteria criteria, int minutes)
    {
        FireClass? parsed = FireClass.Parse(text);

        Assert.NotNull(parsed);
        Assert.Equal(criteria, parsed.Criteria);
        Assert.Equal(minutes, parsed.Minutes);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("NR")]
    [InlineData("-")]
    [InlineData("Ingen")]
    [InlineData("EI")]
    [InlineData("EI25")]
    [InlineData("EI999")]
    [InlineData("60")]
    [InlineData("B-s1,d0")]
    [InlineData("EI 30 min")]
    public void Parse_NotAFireClass_Null(string? text) => Assert.Null(FireClass.Parse(text));

    // A space after the sub-class digit says it is a sub-class: "EI1 20" is 20 minutes, "EI120" and "EI 120" are 120.
    [Theory]
    [InlineData("EI1 20", 20)]
    [InlineData("EI 2 30", 30)]
    [InlineData("EI1 20-Sa", 20)]
    [InlineData("EI 120", 120)]
    public void Parse_SubClassWrittenWithSpace(string text, int minutes) =>
        Assert.Equal(minutes, FireClass.Parse(text)!.Minutes);

    // The EN 13501-2 add-on classes are often written without a dash.
    [Theory]
    [InlineData("EI30 CSa", 30)]
    [InlineData("EI2 30 Sa", 30)]
    [InlineData("EI60 C5", 60)]
    [InlineData("EI60S200", 60)]
    [InlineData("EI30 M", 30)]
    public void Parse_SuffixWithoutDash(string text, int minutes) =>
        Assert.Equal(minutes, FireClass.Parse(text)!.Minutes);

    // Values pasted from Excel or a PDF can carry a non-breaking space or a tab.
    [Theory]
    [InlineData("EI 60", 60)]
    [InlineData("EI\t30", 30)]
    public void Parse_OtherWhitespace(string text, int minutes) =>
        Assert.Equal(minutes, FireClass.Parse(text)!.Minutes);

    [Fact]
    public void Compare_SubClassWithSpace_Below() =>
        Assert.Equal(DoorVersusWall.DoorBelowWall, FireRatingComparison.Compare("EI1 20", "EI60"));

    [Fact]
    public void ProjectFormat_NoSpace() => Assert.Equal("EI30", FireClass.Parse("EI2 30-Sa")!.ProjectFormat);

    [Fact]
    public void Compare_LowerMinutes_Below() =>
        Assert.Equal(DoorVersusWall.DoorBelowWall, FireRatingComparison.Compare("EI30", "EI60"));

    [Theory]
    [InlineData("EI60", "EI60")]
    [InlineData("EI90", "EI60")]
    [InlineData("EI2 60-Sa", "EI60")]
    public void Compare_EqualOrHigher_Meets(string door, string wall) =>
        Assert.Equal(DoorVersusWall.DoorMeetsWall, FireRatingComparison.Compare(door, wall));

    [Theory]
    [InlineData("E60", "EI60", DoorVersusWall.DoorBelowWall)]
    [InlineData("EI60", "E60", DoorVersusWall.DoorMeetsWall)]
    public void Compare_WeakerCriteria_Below(string door, string wall, DoorVersusWall expected) =>
        Assert.Equal(expected, FireRatingComparison.Compare(door, wall));

    [Theory]
    [InlineData("NR", "EI60")]
    [InlineData("EI30", "REI 60 something")]
    [InlineData("EI30", "")]
    public void Compare_Unreadable_NotComparable(string door, string wall) =>
        Assert.Equal(DoorVersusWall.NotComparable, FireRatingComparison.Compare(door, wall));

    [Fact]
    public void Explain_UsesProjectFormat() =>
        Assert.Equal("Door is EI30, its host wall is EI60: the door needs at least EI60.",
            FireRatingComparison.Explain(FireClass.Parse("EI 30")!, FireClass.Parse("EI2 60-Sa")!));
}
