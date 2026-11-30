using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>When a property requirement applies.</summary>
public enum ConditionKind { Always, HasValue, HostHasValue }
/// <summary>A condition and its parameter name.</summary>
public sealed record RequirementCondition(ConditionKind Kind, string Parameter);
/// <summary>One project-owned property requirement.</summary>
public sealed record RequirementRow(int Line, string Rule, string Category, string Property, bool Required,
    IReadOnlyList<string> AllowedValues, string? Pattern, RequirementCondition Condition,
    IReadOnlyList<string> TypeNameContains, string Source);
/// <summary>Valid requirements and content errors.</summary>
public sealed record RequirementTableResult(IReadOnlyList<RequirementRow> Rows, IReadOnlyList<string> Errors);

/// <summary>Reads property requirements from delimited text.</summary>
public static class RequirementTable
{
    public static RequirementTableResult Parse(string text)
    {
        var rows = new List<RequirementRow>();
        var errors = new List<string>();
        string[]? header = null;
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        string[] known = { "Rule", "Category", "Property", "Required", "AllowedValues", "Pattern", "Condition", "TypeNameContains", "Source" };
        char delimiter = ',';
        string[] lines = (text ?? "").TrimStart('\uFEFF').Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            string prefix = "Line " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": ";
            if (header == null)
            {
                delimiter = line.Contains(';') ? ';' : line.Contains('\t') ? '\t' : ',';
                header = Fields(line, delimiter);
                bool fatal = false;
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int j = 0; j < header.Length; j++)
                {
                    string name = header[j];
                    if (!names.Add(name)) { errors.Add(prefix + $"column '{name}' appears twice."); fatal = true; }
                    if (!known.Contains(name, StringComparer.OrdinalIgnoreCase)) errors.Add(prefix + $"unknown column '{name}'.");
                    else columns.TryAdd(name, j);
                }
                foreach (string name in new[] { "Category", "Property" })
                    if (!columns.ContainsKey(name)) { errors.Add(prefix + $"the header needs a '{name}' column."); fatal = true; }
                if (fatal) return new(rows, errors);
                continue;
            }
            string[] fields = Fields(line, delimiter);
            if (fields.Length > header.Length)
            {
                errors.Add(prefix + fields.Length.ToString(CultureInfo.InvariantCulture) + " values, but the header has " + header.Length.ToString(CultureInfo.InvariantCulture) + " columns.");
                continue;
            }
            string Get(string name) => columns.TryGetValue(name, out int index) && index < fields.Length ? fields[index] : "";
            int before = errors.Count;
            string category = Get("Category"), property = Get("Property"), requiredText = Get("Required"), pattern = Get("Pattern"), conditionText = Get("Condition");
            if (!category.StartsWith("OST_", StringComparison.Ordinal)) errors.Add(prefix + $"category '{category}' is not a Revit category name (they start with OST_, e.g. OST_Walls).");
            if (property.Length == 0) errors.Add(prefix + "property name is empty.");
            bool required = true;
            switch (requiredText.ToLowerInvariant())
            {
                case "": case "yes": case "ja": case "true": case "1": break;
                case "no": case "nei": case "false": case "0": required = false; break;
                default: errors.Add(prefix + $"Required must be yes or no, not '{requiredText}'."); break;
            }
            if (pattern.Length > 0)
                try { _ = new Regex($"^(?:{pattern})$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)); }
                catch (ArgumentException) { errors.Add(prefix + $"pattern '{pattern}' is not a valid regular expression."); }
            var condition = new RequirementCondition(ConditionKind.Always, "");
            if (conditionText.Length > 0)
            {
                int colon = conditionText.IndexOf(':');
                string kind = colon < 0 ? "" : conditionText[..colon];
                string parameter = colon < 0 ? "" : conditionText[(colon + 1)..].Trim();
                if (parameter.Length > 0 && (kind.Equals("HasValue", StringComparison.OrdinalIgnoreCase) || kind.Equals("HostHasValue", StringComparison.OrdinalIgnoreCase)))
                    condition = new(kind.Equals("HasValue", StringComparison.OrdinalIgnoreCase) ? ConditionKind.HasValue : ConditionKind.HostHasValue, parameter);
                else errors.Add(prefix + $"unknown condition '{conditionText}'. Use HasValue:<parameter> or HostHasValue:<parameter>.");
            }
            if (before != errors.Count) continue;
            static string[] Split(string s) => s.Split('|').Select(v => v.Trim()).Where(v => v.Length > 0).ToArray();
            string[] types = Split(Get("TypeNameContains"));
            var duplicate = rows.FirstOrDefault(r => StringComparer.OrdinalIgnoreCase.Equals(r.Category, category)
                && StringComparer.OrdinalIgnoreCase.Equals(r.Property, property) && r.Condition.Kind == condition.Kind
                && StringComparer.OrdinalIgnoreCase.Equals(r.Condition.Parameter, condition.Parameter)
                && StringComparer.OrdinalIgnoreCase.Equals(string.Join("|", r.TypeNameContains), string.Join("|", types)));
            if (duplicate != null) { errors.Add(prefix + "same requirement as line " + duplicate.Line.ToString(CultureInfo.InvariantCulture) + "."); continue; }
            rows.Add(new(i + 1, Get("Rule").Length == 0 ? property : Get("Rule"), category, property, required,
                Split(Get("AllowedValues")), pattern.Length == 0 ? null : pattern, condition, types, Get("Source")));
        }
        return new(rows, errors);
    }

    private static string[] Fields(string line, char delimiter)
    {
        var fields = new List<string>();
        int i = 0;
        while (true)
        {
            var value = new StringBuilder();
            while (i < line.Length && char.IsWhiteSpace(line[i]) && line[i] != delimiter) i++;
            if (i < line.Length && line[i] == '"')
            {
                i++;
                while (i < line.Length)
                {
                    char c = line[i++];
                    if (c != '"') { value.Append(c); continue; }
                    if (i < line.Length && line[i] == '"') { value.Append('"'); i++; }
                    else break;
                }
            }
            while (i < line.Length && line[i] != delimiter) value.Append(line[i++]);
            fields.Add(value.ToString().Trim());
            if (i == line.Length) break;
            i++;
        }
        return fields.ToArray();
    }
}
