using System.Globalization;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// Preflight rules for a fix that need no Revit types, so they can be unit-tested. ParameterFixer gathers the facts.
/// </summary>
public static class FixDecision
{
    /// <summary>
    /// True if Revit would refuse the change because the element is in a model group. Revit only refuses (an error,
    /// default resolution "Ungroup") when the group type is placed more than once; with a single instance it allows
    /// the change with a warning. Type parameters and parameters that vary by group instance are never affected.
    /// </summary>
    public static bool GroupBlocksEdit(bool isTypeParameter, bool inGroup, bool variesAcrossGroups, int groupInstances) =>
        !isTypeParameter && inGroup && !variesAcrossGroups && groupInstances > 1;

    private static bool MatchesPattern(string pattern, string input)
    {
        try
        {
            return System.Text.RegularExpressions.Regex.IsMatch(input, "^(?:" + pattern + ")$",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>Why the typed value can't be used for this issue, or null if it can. <paramref name="input"/> is trimmed.</summary>
    /// <param name="storageType">Storage label of the parameter about to be written (not the scanned one, which may be stale).</param>
    public static string? InputProblem(ModelIssue issue, string input, string storageType)
    {
        if (input.Length == 0)
            return "Enter a value. ModelGuard never fills in values for you.";
        if (issue.FixBlockedReason is { } blocked)
            return blocked;
        if (issue.EmptyValues.Any(v => string.Equals(v.Trim(), input, StringComparison.OrdinalIgnoreCase)))
            return $"'{input}' counts as not filled in for {issue.ParameterName}. Enter the actual value.";

        if (issue.AllowedValues is { Count: > 0 } allowed)
        {
            // An integer parameter stores "000" as 0 and a scan reads it back as "0", so compare what will be stored.
            string stored = storageType == "Integer" &&
                            int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                ? number.ToString(CultureInfo.InvariantCulture)
                : input;
            if (!allowed.Contains(stored, issue.AllowedValuesIgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal))
                return stored != input && allowed.Contains(input)
                    ? $"This parameter stores whole numbers, so '{input}' would be saved as '{stored}', which is not an allowed value. " +
                      $"Change the allowed values in ModelGuard settings to '{stored}', or use a text parameter."
                    : $"'{input}' is not an allowed value. Allowed: {string.Join(", ", allowed)}.";
        }

        if (issue.ValuePattern is { Length: > 0 } pattern && !MatchesPattern(pattern, input))
            return $"'{input}' does not have the required {issue.ParameterName} format ({pattern}).";

        // With the TFM structure check on, a fix must itself be a valid TFM (checked the same way the scan did).
        if (issue.Tfm is { } tfm && TfmCode.Parse(input, tfm.Format) == null)
            return $"'{input}' is not a valid TFM: " +
                   TfmDiagnosis.Diagnose(input, null, new[] { "Location", "System", "Component type" }, tfm.Format).Why;

        if (issue.ApprovedCodes is { } codes && !codes.Accepts(input))
            return $"'{input}' is not in the approved code list ({codes.Source}). " +
                   "Use a code from the project's list; ModelGuard does not suggest codes.";
        return null;
    }
}
