using System.Globalization;
using System.IO;
using System.Text;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>Where the issues came from, written into every CSV row so a file stays meaningful on its own.</summary>
public record ExportContext(string ModelTitle, string ModelPath, DateTime ScannedAt, string ScopeSummary, string RuleFilter);

/// <summary>
/// Writes issues as CSV for Excel. Pure logic with no Revit types, so it can be unit-tested.
/// UTF-8 with BOM so Excel reads Norwegian characters correctly; the delimiter follows the Windows list
/// separator by default (';' on Norwegian systems, ',' on English), which is what Excel expects when opening a file.
/// </summary>
public static class IssueCsvExporter
{
    public static readonly string[] Header =
    {
        "Rule", "Category", "Element ID", "Unique ID", "Element", "Parameter", "Parameter scope",
        "Current value", "Allowed values", "Issue", "Suggested action",
        "TFM location (part)", "TFM system (part)", "TFM component type (part)", "TFM suggestion",
        "Model", "Model path", "Scanned", "Scope", "Filter", "Check"
    };

    public static string DefaultDelimiter
    {
        get
        {
            string sep = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            return sep is ";" or "," or "\t" ? sep : ",";
        }
    }

    public static string ToCsv(IEnumerable<ModelIssue> issues, ExportContext context, string delimiter)
    {
        var sb = new StringBuilder();
        AppendRow(sb, Header, delimiter);
        string scanned = context.ScannedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        foreach (ModelIssue i in issues)
        {
            AppendRow(sb, new[]
            {
                i.RuleName, i.Category, i.ElementIdText, i.ElementUniqueId, i.ElementName,
                i.ParameterName, i.ParameterScope, i.CurrentValue,
                i.AllowedValues == null ? "" : string.Join(" ", i.AllowedValues),
                i.Description, i.SuggestedAction,
                i.TfmLocationText, i.TfmSystemText, i.TfmComponentTypeText, i.SuggestionText,
                context.ModelTitle, context.ModelPath, scanned, context.ScopeSummary, context.RuleFilter, i.CheckId
            }, delimiter);
        }
        return sb.ToString();
    }

    /// <summary>Writes the file as UTF-8 with BOM (Excel needs the BOM to detect UTF-8).</summary>
    public static void Write(string path, IEnumerable<ModelIssue> issues, ExportContext context, string delimiter) =>
        File.WriteAllText(path, ToCsv(issues, context, delimiter), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

    /// <summary>A file name like "ModelGuard_GK_TEST_QA_20261012-1430.csv", with characters Windows forbids removed.</summary>
    public static string SuggestedFileName(string modelTitle, DateTime scannedAt)
    {
        string safeTitle = string.Concat(modelTitle.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (safeTitle.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase))
            safeTitle = safeTitle[..^4];
        return $"ModelGuard_{(safeTitle.Length > 0 ? safeTitle : "model")}_{scannedAt:yyyyMMdd-HHmm}.csv";
    }

    public static string Escape(string? value, string delimiter)
    {
        value ??= "";
        // A cell starting with = + - @ (or a tab/CR) is run as a formula by Excel. Model data is not trusted to be harmless,
        // so such values are prefixed with an apostrophe. Plain negative numbers ("-30", "-2.5") are left as they are.
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !IsPlainNegativeNumber(value))
            value = "'" + value;

        bool mustQuote = value.Contains(delimiter) || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
                         || value != value.Trim();
        return mustQuote ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    /// <summary>"-" followed only by digits and at most one '.' or ','. Anything else (e.g. "-1+2") could be a formula.</summary>
    private static bool IsPlainNegativeNumber(string value)
    {
        if (value.Length < 2 || value[0] != '-')
            return false;
        string rest = value[1..];
        return rest.All(c => char.IsAsciiDigit(c) || c is '.' or ',')
               && rest.Count(c => c is '.' or ',') <= 1
               && char.IsAsciiDigit(rest[0]) && char.IsAsciiDigit(rest[^1]);
    }

    private static void AppendRow(StringBuilder sb, IEnumerable<string> fields, string delimiter)
    {
        sb.Append(string.Join(delimiter, fields.Select(f => Escape(f, delimiter))));
        sb.Append("\r\n");
    }
}
