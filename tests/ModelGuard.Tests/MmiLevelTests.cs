using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

public class MmiLevelTests
{
    [Theory]
    [InlineData("350", 350)]
    [InlineData(" 050 ", 50)]
    [InlineData("0", 0)]
    [InlineData("9999", 9999)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("10000", null)]
    [InlineData("٣٥٠", null)]
    [InlineData("+50", null)]
    [InlineData("3.5", null)]
    [InlineData("3 50", null)]
    public void Parses_only_one_to_four_ascii_digits(string? value, int? expected) => Assert.Equal(expected, MmiLevel.Parse(value));

    [Theory]
    [InlineData(" 050 ", " 350 ", "MMI 050 is below the delivery target 350.")]
    [InlineData("350", "350", null)]
    [InlineData("400", "350", null)]
    [InlineData(null, "350", null)]
    [InlineData("100", "", null)]
    [InlineData("100", "bad", null)]
    [InlineData("bad", "350", null)]
    public void Reports_only_parseable_values_below_target(string? value, string? target, string? expected) => Assert.Equal(expected, MmiLevel.BelowTarget(value, target));
}
