using System.Globalization;

namespace ModelGuard.Models;

/// <summary>Parses and compares delivery MMI levels.</summary>
public static class MmiLevel
{
    public static int? Parse(string? value)
    {
        string v = value?.Trim() ?? "";
        return v.Length is >= 1 and <= 4 && v.All(c => c is >= '0' and <= '9')
            ? int.Parse(v, CultureInfo.InvariantCulture) : null;
    }

    public static string? BelowTarget(string? value, string? target) =>
        Parse(value) is int v && Parse(target) is int t && v < t
            ? $"MMI {value!.Trim()} is below the delivery target {target!.Trim()}." : null;
}
