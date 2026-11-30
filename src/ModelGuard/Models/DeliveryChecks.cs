using System.Globalization;
using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>The outcome of a delivery check.</summary>
public enum CheckStatus { Pass, Warn, Fail, Skipped }
/// <summary>A delivery check with its BEP reference.</summary>
public sealed record DeliveryCheckResult(string Check, CheckStatus Status, string Detail, string Reference);

/// <summary>Checks delivery facts against project settings.</summary>
public static class DeliveryChecks
{
    public static DeliveryCheckResult FileName(string fileName, string pattern, IReadOnlyList<string> allowedBuildingIds)
    {
        DeliveryCheckResult Result(CheckStatus status, string detail) => new("File name", status, detail, "BEP 14.1");
        if (string.IsNullOrWhiteSpace(pattern)) return Result(CheckStatus.Skipped, "No file name pattern set in settings.");
        try
        {
            if (!RequirementCheck.PatternMatches(pattern, fileName)) return Result(CheckStatus.Fail, $"'{fileName}' does not match the pattern {pattern}.");
        }
        catch (ArgumentException) { return Result(CheckStatus.Fail, $"The file name pattern in settings is not valid: {pattern}"); }
        catch (RegexMatchTimeoutException) { return Result(CheckStatus.Fail, $"'{fileName}' does not match the pattern {pattern}."); }
        string id = fileName.Split('_')[0];
        string[] ids = allowedBuildingIds.Select(v => v.Trim()).ToArray();
        if (ids.Length > 0 && !ids.Contains(id, StringComparer.Ordinal)) return Result(CheckStatus.Fail, $"Bygg-ID '{id}' is not one of {string.Join(", ", ids)}.");
        return Result(CheckStatus.Pass, $"'{fileName}' matches the naming rule.");
    }

    public static DeliveryCheckResult Units(string lengthUnitLabel, bool isMetric) => new("Units", isMetric ? CheckStatus.Pass : CheckStatus.Fail,
        isMetric ? $"Length unit: {lengthUnitLabel}." : $"Length unit is {lengthUnitLabel}. The project models in metric SI units.", "BEP 14.9");

    public static DeliveryCheckResult Coordinates(double? expectedNorth, double? expectedEast, double? expectedElevation,
        double north, double east, double elevation, double toleranceM)
    {
        DeliveryCheckResult Result(CheckStatus status, string detail) => new("Coordinates", status, detail, "BEP 4");
        if (expectedNorth == null && expectedEast == null && expectedElevation == null) return Result(CheckStatus.Skipped, "No project coordinates set in settings.");
        var parts = new List<string>();
        void Compare(string axis, double actual, double? expected)
        {
            if (expected.HasValue && Math.Abs(actual - expected.Value) > toleranceM)
                parts.Add(FormattableString.Invariant($"{axis} {actual:0.000} m, expected {expected.Value:0.000} m"));
        }
        Compare("N", north, expectedNorth); Compare("E", east, expectedEast); Compare("Z", elevation, expectedElevation);
        return parts.Count > 0 ? Result(CheckStatus.Fail, $"Project base point differs from the BEP: {string.Join("; ", parts)}.")
            : Result(CheckStatus.Pass, FormattableString.Invariant($"Project base point N {north:0.000} m, E {east:0.000} m, Z {elevation:0.000} m (within {toleranceM:0.###} m of the BEP)."));
    }

    public static DeliveryCheckResult Links(int revitLinks, int cadLinks, int cadImports, int imageImports)
    {
        var list = new List<string>();
        void Add(int count, string label) { if (count != 0) list.Add(count.ToString(CultureInfo.InvariantCulture) + " " + label); }
        Add(revitLinks, "Revit link(s)"); Add(cadLinks, "CAD link(s)"); Add(cadImports, "CAD import(s)"); Add(imageImports, "image import(s)");
        return new("Links and imports", list.Count == 0 ? CheckStatus.Pass : CheckStatus.Warn,
            list.Count == 0 ? "No links or imports." : string.Join(", ", list) + ". The final delivery must be cleaned of links and imports.", "BEP 12.2");
    }

    public static DeliveryCheckResult SheetNumbers(IReadOnlyList<string> sheetNumbers, string pattern, int maxListed = 10)
    {
        DeliveryCheckResult Result(CheckStatus status, string detail) => new("Sheet numbers", status, detail, "BEP 14.2 / DAK manual");
        if (string.IsNullOrWhiteSpace(pattern)) return Result(CheckStatus.Skipped, "No sheet number pattern set in settings.");
        Regex regex;
        try { regex = new Regex($"^(?:{pattern})$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); }
        catch (ArgumentException) { return Result(CheckStatus.Fail, $"The sheet number pattern in settings is not valid: {pattern}"); }
        if (sheetNumbers.Count == 0) return Result(CheckStatus.Skipped, "The model has no sheets.");
        var bad = sheetNumbers.Where(s => { try { return !regex.IsMatch(s); } catch (RegexMatchTimeoutException) { return true; } }).ToArray();
        int shown = Math.Min(bad.Length, Math.Max(0, maxListed));
        return bad.Length == 0 ? Result(CheckStatus.Pass, FormattableString.Invariant($"All {sheetNumbers.Count} sheet numbers match."))
            : Result(CheckStatus.Fail, FormattableString.Invariant($"{bad.Length} of {sheetNumbers.Count} sheet numbers don't match {pattern}: {string.Join(", ", bad.Take(shown))}")
                + (shown < bad.Length ? " and " + (bad.Length - shown).ToString(CultureInfo.InvariantCulture) + " more" : "") + ".");
    }
}
