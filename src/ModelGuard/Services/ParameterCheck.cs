using System.IO;
using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

public record ParameterCheckRow(string Rule, string Parameter, string Category, string Result, bool IsProblem)
{
    public string Mark => IsProblem ? "⚠" : "✔";
}

/// <summary>
/// Read-only check that the parameters named in settings exist in the model, before the user relies on them:
/// missing, ambiguous (several with the same name) and type-versus-instance parameters are reported per category.
/// Looks at the same elements a scan would (the scan scope in the settings being checked).
/// </summary>
public static class ParameterCheck
{
    /// <summary>Elements looked at per category; enough to see mixed bindings without slowing down large models.</summary>
    private const int SampleSize = 200;

    /// <summary>Throws if the configured phase doesn't exist, like a scan would.</summary>
    /// <param name="modelFolder">Where a relative TFM code list path starts (the model's folder), or null.</param>
    public static List<ParameterCheckRow> Run(Document doc, ValidationSettings settings, string? modelFolder)
    {
        var rows = new List<ParameterCheckRow>();
        ScanScope scope = ScanScope.Create(doc, settings.Scope);
        DoorFireRatingSettings fire = settings.DoorFireRating;
        if (fire.Enabled)
        {
            rows.Add(Check(doc, scope, "Door fire rating", fire.ParameterName, "OST_Doors"));
            if (fire.Scope == FireRatingScope.HostWallFireRated)
                rows.Add(Check(doc, scope, "Door fire rating (host wall)", fire.HostWallParameterName, "OST_Walls"));
        }

        foreach ((string label, ParameterRuleSettings rule) in new (string, ParameterRuleSettings)[] { ("TFM", settings.Tfm), ("MMI", settings.Mmi) })
        {
            if (rule.Enabled)
                rows.AddRange(rule.Categories.Select(c => Check(doc, scope, label, rule.ParameterName, c)));
        }
        if (settings.Tfm.Enabled && ModelScanner.ResolveCodeList(settings.Tfm, modelFolder) is { } path)
            rows.Add(CheckCodeList(path, settings.Tfm.CodeMatch));
        return rows;
    }

    private static ParameterCheckRow CheckCodeList(string path, CodeMatch match)
    {
        try
        {
            CodeList codes = CodeList.Load(path, match);
            return codes.Count == 0
                ? new ParameterCheckRow("TFM code list", "", "", $"{path} contains no codes.", true)
                : new ParameterCheckRow("TFM code list", "", "", $"{codes.Count} approved code(s) in {path} ({match} match).", false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new ParameterCheckRow("TFM code list", "", "", $"Can't read {path}: {ex.Message}", true);
        }
    }

    private static ParameterCheckRow Check(Document doc, ScanScope scope, string rule, string parameterName, string categoryName)
    {
        string category = categoryName.StartsWith("OST_", StringComparison.Ordinal) ? categoryName[4..] : categoryName;
        if (!Enum.TryParse(categoryName, out BuiltInCategory bic))
            return new ParameterCheckRow(rule, parameterName, category, $"'{categoryName}' is not a Revit category name.", true);

        // Same elements a scan would check, so out-of-scope elements (demolished, secondary options) don't count.
        List<Element> sample = new FilteredElementCollector(doc).OfCategory(bic).WhereElementIsNotElementType()
            .Where(scope.Includes).Take(SampleSize + 1).ToList();
        bool capped = sample.Count > SampleSize;
        if (capped)
            sample.RemoveAt(SampleSize);

        int instance = 0, type = 0, missing = 0, ambiguous = 0;
        foreach (Element element in sample)
        {
            ParameterLookup lookup = ParameterReader.Find(doc, element, parameterName);
            if (!lookup.Exists) missing++;
            else if (lookup.IsAmbiguous) ambiguous++;
            else if (lookup.IsTypeParameter) type++;
            else instance++;
        }

        (string text, bool isProblem) = ParameterCheckText.Describe(sample.Count, capped, instance, type, missing, ambiguous);
        return new ParameterCheckRow(rule, parameterName, category, text, isProblem);
    }
}
