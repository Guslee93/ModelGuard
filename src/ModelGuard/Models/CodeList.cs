using System.IO;

namespace ModelGuard.Models;

/// <summary>How a value is compared with the approved codes.</summary>
public enum CodeMatch
{
    /// <summary>The whole value must be an approved code (ignoring case and surrounding spaces).</summary>
    Exact,
    /// <summary>The value must start with an approved code, so approving "231" also accepts "231.01" and "231-RV01".</summary>
    Prefix
}

/// <summary>
/// A project's approved classification codes (TFM / NS 3451), read from a file the project owns. ModelGuard only
/// checks values against it; it never suggests or fills in a code. Pure logic with no Revit types, so it can be unit-tested.
/// </summary>
public sealed class CodeList
{
    private readonly HashSet<string> _codes;

    /// <summary>Where the list came from, for messages.</summary>
    public string Source { get; }
    public CodeMatch Match { get; }
    public int Count => _codes.Count;

    private CodeList(HashSet<string> codes, CodeMatch match, string source)
    {
        _codes = codes;
        Match = match;
        Source = source;
    }

    /// <summary>
    /// One code per line: the first field (split on ';', ',' or tab) is the code, the rest (e.g. a description) is
    /// ignored. Empty lines and lines starting with '#' are skipped, as is a first line whose code is "Code" or "Kode",
    /// so a list exported from Excel with a header row works as it is.
    /// </summary>
    public static CodeList Parse(string text, CodeMatch match, string source)
    {
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool first = true;
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            string code = line.Split(new[] { ';', ',', '\t' }, 2)[0].Trim().Trim('"').Trim();
            bool header = first && (code.Equals("Code", StringComparison.OrdinalIgnoreCase) ||
                                    code.Equals("Kode", StringComparison.OrdinalIgnoreCase));
            first = false;
            if (code.Length > 0 && !header)
                codes.Add(code);
        }
        return new CodeList(codes, match, source);
    }

    public static CodeList Load(string path, CodeMatch match) => Parse(File.ReadAllText(path), match, path);

    /// <summary>True if the value is approved. Never true for an empty value.</summary>
    public bool Accepts(string? value)
    {
        string v = value?.Trim() ?? "";
        if (v.Length == 0)
            return false;
        return Match == CodeMatch.Exact
            ? _codes.Contains(v)
            : _codes.Any(code => v.StartsWith(code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Full path of the code list file. A relative path is taken from the model's folder (where the project settings
    /// file is), or from the global settings folder when the model has no local folder. Null if no file is configured.
    /// </summary>
    public static string? ResolvePath(string? file, string? modelFolder, string globalFolder)
    {
        if (string.IsNullOrWhiteSpace(file))
            return null;
        string trimmed = file.Trim();
        return Path.IsPathRooted(trimmed)
            ? trimmed
            : Path.GetFullPath(Path.Combine(modelFolder ?? globalFolder, trimmed));
    }
}
