using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>Settings for what a valid TFM looks like.</summary>
public sealed class TfmFormat
{
    public IReadOnlyList<int> LocationDigits { get; init; } = new[] { 2, 6 };
    public IReadOnlyList<string> AllowedLocations { get; init; } = Array.Empty<string>();

    /// <summary>
    /// PA 0805 2.2.1.2: identical building parts (system codes 2xxx) share one system number, normally .001.
    /// When on, other numbers get a warning unless they are in <see cref="ApprovedSystemNumbers"/>.
    /// </summary>
    public bool CheckSystemNumber { get; init; }

    /// <summary>System numbers the project has decided on, e.g. "2330.002" (glass facade 2). Matched exactly.</summary>
    public IReadOnlyList<string> ApprovedSystemNumbers { get; init; } = Array.Empty<string>();
}

/// <summary>The three parts, bare (no ++ = % prefixes).</summary>
public sealed record TfmParts(string Location, string System, string ComponentType);

/// <summary>Pure parsing and formatting of TFM codes.</summary>
public static class TfmCode
{
    private static readonly Regex Pattern = new(@"^\+\+(?<loc>\d+)=(?<sys>\d{4}\.\d{3}(?:\.\d{2,3})?)(?:-(?:[A-Z]{3}\d{3})?)?%(?<comp>[A-Z]{3}\.\d{3}(?:\.\d{3})?)$");

    /// <summary>Parses a trimmed full TFM, or returns null when its pattern or location is invalid.</summary>
    public static TfmParts? Parse(string? tfm, TfmFormat format)
    {
        Match match = Pattern.Match(tfm?.Trim() ?? "");
        if (!match.Success)
            return null;
        string location = match.Groups["loc"].Value;
        if (!format.LocationDigits.Contains(location.Length) ||
            (format.AllowedLocations.Count > 0 && !format.AllowedLocations.Contains(location)))
            return null;
        return new TfmParts(location, match.Groups["sys"].Value, match.Groups["comp"].Value);
    }

    /// <summary>Combines trimmed, bare parts with their TFM prefixes.</summary>
    public static string Combine(TfmParts parts) =>
        "++" + Bare(0, parts.Location) + "=" + Bare(1, parts.System) + "%" + Bare(2, parts.ComponentType);

    /// <summary>Trims a part and removes leading '+', '=' or '%' for index 0, 1 or 2.</summary>
    public static string Bare(int index, string? part)
    {
        char prefix = index switch
        {
            0 => '+',
            1 => '=',
            2 => '%',
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        return (part?.Trim() ?? "").TrimStart(prefix).Trim();
    }
}
