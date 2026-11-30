using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>Compares property values with project requirements.</summary>
public static class RequirementCheck
{
    public static bool IsSet(string? value, IReadOnlyList<string> emptyValues) =>
        !string.IsNullOrWhiteSpace(value) && !emptyValues.Any(e => string.Equals(e.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? ValueProblem(RequirementRow row, string value)
    {
        string v = value.Trim();
        if (row.AllowedValues.Count > 0 && !row.AllowedValues.Contains(v, StringComparer.OrdinalIgnoreCase))
            return $"'{v}' is not an allowed {row.Property} value. Allowed: {string.Join(", ", row.AllowedValues)}.";
        try
        {
            if (row.Pattern != null && !PatternMatches(row.Pattern, v))
                return $"'{v}' does not have the required {row.Property} format ({row.Pattern}).";
        }
        catch (RegexMatchTimeoutException)
        {
            return $"'{v}' could not be checked against the {row.Property} format ({row.Pattern}).";
        }
        return null;
    }

    /// <summary>Uses .NET's regex cache: it runs once per element and requirement row.</summary>
    public static bool PatternMatches(string pattern, string value) =>
        Regex.IsMatch(value, $"^(?:{pattern})$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));

    public static string? NearMiss(string required, IEnumerable<string> available)
    {
        static string Normalize(string s) => new(s.ToLowerInvariant().Where(c => c is not (' ' or '_' or '-' or '.')).ToArray());
        string normalized = Normalize(required);
        return available.FirstOrDefault(n => !string.Equals(n, required, StringComparison.Ordinal) && Normalize(n) == normalized);
    }

    public static bool MatchesTypeName(RequirementRow row, string familyAndTypeName) =>
        row.TypeNameContains.Count == 0 || row.TypeNameContains.Any(t => familyAndTypeName.Contains(t, StringComparison.OrdinalIgnoreCase));
}
