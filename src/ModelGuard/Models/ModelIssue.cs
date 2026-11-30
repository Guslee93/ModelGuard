namespace ModelGuard.Models;

/// <summary>One problem found by a rule. Plain data: no live Revit objects, so it is safe to show in the UI.</summary>
public class ModelIssue
{
    public string RuleName { get; init; } = "";
    /// <summary>The catalogue check this issue fails, e.g. "CL-02" (see <see cref="CheckCatalogue"/>). Set by the rule.</summary>
    public string CheckId { get; init; } = "";
    public string Category { get; init; } = "";
    public long ElementId { get; init; }
    /// <summary>Revit's permanent element identity. Checked before select/fix so a reused numeric ID can't hit another element.</summary>
    public string ElementUniqueId { get; init; } = "";
    public string ElementName { get; init; } = "";
    public string ParameterName { get; init; } = "";
    /// <summary>True if the parameter lives on the element type (editing it affects every instance of that type).</summary>
    public bool IsTypeParameter { get; init; }
    public bool ParameterExists { get; init; }
    /// <summary>Human-readable storage type: Text, Integer, Number, Element reference.</summary>
    public string StorageType { get; init; } = "";
    /// <summary>If set, a fix must be a code on this list (TFM / NS 3451). Shared by every issue of a scan.</summary>
    public CodeList? ApprovedCodes { get; init; }
    /// <summary>If set, a fix must use one of these values (e.g. MMI levels). Null = any non-empty value.</summary>
    public IReadOnlyList<string>? AllowedValues { get; init; }
    /// <summary>If set, no fix is allowed and this says why (e.g. the code list a value must be checked against can't be read).</summary>
    public string? FixBlockedReason { get; init; }
    /// <summary>If set, a fix must match this regular expression in full (from the requirements table).</summary>
    public string? ValuePattern { get; init; }
    /// <summary>Allowed values compare ignoring case, as the requirements table does. MMI and others compare exactly.</summary>
    public bool AllowedValuesIgnoreCase { get; init; }
    /// <summary>Values that count as not filled in (e.g. "NR"), so a fix to one of them is refused.</summary>
    public IReadOnlyList<string> EmptyValues { get; init; } = Array.Empty<string>();
    /// <summary>A parameter with almost the required name (e.g. "lydkrav" for "Lydkrav"), when the exact one is missing.</summary>
    public string? NearMissName { get; init; }
    /// <summary>About the model rather than a parameter value (Revit warnings, rooms): nothing to fix in ModelGuard.</summary>
    public bool IsModelCheck { get; init; }
    /// <summary>Other elements the issue is about (e.g. both walls of an overlap). Selected together with ElementId.</summary>
    public IReadOnlyList<long> RelatedElementIds { get; init; } = Array.Empty<long>();
    public string CurrentValue { get; init; } = "";
    public string Description { get; init; } = "";
    public string SuggestedAction { get; init; } = "";

    /// <summary>TFM structure details: the three part values and what is wrong. Null when the check is off.</summary>
    public TfmIssueDetails? Tfm { get; init; }

    /// <summary>Part values for the table and CSV ("" when there are no TFM details).</summary>
    public string TfmLocationText => Tfm?.PartText(0) ?? "";
    public string TfmSystemText => Tfm?.PartText(1) ?? "";
    public string TfmComponentTypeText => Tfm?.PartText(2) ?? "";

    /// <summary>The suggested TFM, or the part changes, built only from values in the model. "" if none.</summary>
    public string SuggestionText => Tfm?.SuggestionText ?? "";

    /// <summary>
    /// For an issue about a whole category rather than one element (the parameter doesn't exist on any element of
    /// it): how many elements it covers. 0 for an ordinary single-element issue.
    /// </summary>
    public int ElementCount { get; init; }

    public bool IsCategoryIssue => ElementCount > 0;

    /// <summary>Element ID as shown in the table and the CSV; empty for a category issue.</summary>
    public string ElementIdText => IsCategoryIssue ? "" : ElementId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The values exist but could not be checked (the code list could not be read).</summary>
    public bool IsUnverified { get; init; }

    /// <summary>"Model" for issues about the model rather than a parameter (Revit warnings, rooms).</summary>
    public string ParameterScope => IsUnverified ? "Not verified" : IsModelCheck ? "Model" : !ParameterExists ? "Missing" : IsTypeParameter ? "Type" : "Instance";

    /// <summary>
    /// Replaces a row per element with one issue when a parameter is missing from every element of a category that
    /// was checked. Such a
    /// parameter has to be added to the project first, which ModelGuard never does, so per-element rows only bury
    /// the issues that can be fixed.
    /// </summary>
    public static IReadOnlyList<ModelIssue> FoldMissing(IReadOnlyList<ModelIssue> issues, int elementsChecked,
        string ruleName, string category, string parameterName) =>
        elementsChecked > 0 && issues.Count(i => !i.ParameterExists) == elementsChecked
            ? new[] { MissingFromCategory(ruleName, category, parameterName, elementsChecked) }
            : issues;

    /// <summary>
    /// The rule has a code list configured but can't read it, so filled-in values could not be checked. One issue for
    /// the whole rule: reporting each value as invalid would be a guess.
    /// </summary>
    public static ModelIssue CodeListUnavailable(string ruleName, string parameterName, string path, string reason, int unverified) => new()
    {
        RuleName = ruleName,
        CheckId = CheckIds.Setup,
        Category = "All categories",
        ElementName = $"{unverified} filled-in value(s)",
        ParameterName = parameterName,
        ParameterExists = false,
        CurrentValue = "(not verified)",
        IsUnverified = true,
        ElementCount = unverified,
        Description = $"The approved code list could not be read ({reason}), so {unverified} filled-in {parameterName} value(s) were not verified.",
        SuggestedAction = $"Check that the code list exists and can be opened: {path}. Or clear ApprovedCodesFile in ModelGuard settings."
    };

    /// <summary>The single issue <see cref="FoldMissing"/> uses.</summary>
    public static ModelIssue MissingFromCategory(string ruleName, string category, string parameterName, int elementCount) => new()
    {
        RuleName = ruleName,
        CheckId = CheckIds.Setup,
        Category = category,
        ElementName = $"All {elementCount} {category} element(s)",
        ParameterName = parameterName,
        ParameterExists = false,
        CurrentValue = "(parameter not found)",
        ElementCount = elementCount,
        Description = $"'{parameterName}' does not exist on any of the {elementCount} {category} element(s) checked.",
        SuggestedAction = $"Add '{parameterName}' as a project or shared parameter for {category}, " +
                          "or correct the parameter name in ModelGuard settings. Then scan again."
    };
}

/// <summary>One of the parameters TFM is put together from, as read from the element.</summary>
/// <param name="Scope">Instance, Type, Missing (parameter not found) or Ambiguous (several with that name).</param>
public sealed record TfmPartValue(string ParameterName, string Value, string Scope);

/// <summary>What the TFM structure check found for one element. Plain data, safe to show in the UI.</summary>
public sealed class TfmIssueDetails
{
    /// <summary>Location, system, component type - empty when the part check is off.</summary>
    public IReadOnlyList<TfmPartValue> Parts { get; init; } = Array.Empty<TfmPartValue>();
    public TfmDiagnosisResult Diagnosis { get; init; } = null!;
    /// <summary>The format the TFM was checked against, so a typed fix is checked the same way.</summary>
    public TfmFormat Format { get; init; } = new();

    /// <summary>"AVD.008 (type)", "(empty) (instance)" or "(not found)".</summary>
    public string PartText(int index)
    {
        if (index >= Parts.Count)
            return "";
        TfmPartValue part = Parts[index];
        if (part.Scope == "Missing")
            return "(not found)";
        if (part.Scope == "Ambiguous")       // same-named parameters with different values: "(ambiguous: 02 / 03)"
            return part.Value.Length == 0 ? "(ambiguous)" : $"(ambiguous: {part.Value})";
        return $"{(part.Value.Length == 0 ? "(empty)" : part.Value)} ({part.Scope.ToLowerInvariant()})";
    }

    /// <summary>The suggested TFM, else the known part changes ("Komponenttype-ID → AVD.008"). "" if nothing is known.</summary>
    public string SuggestionText =>
        Diagnosis.SuggestedTfm ?? string.Join("; ", Diagnosis.PartChanges
            .Where(c => c.Suggested.Length > 0)
            .Select(c => $"{c.ParameterName} → {c.Suggested}"));

    /// <summary>Instance or type for a part, so the UI can warn that a type change affects every element.</summary>
    public string ScopeOf(int index) => index < Parts.Count ? Parts[index].Scope : "";
}

public class RuleSummary
{
    public string RuleName { get; init; } = "";
    public int ElementsChecked { get; init; }
    public int IssueCount { get; init; }
    public string Note { get; init; } = "";
    /// <summary>The catalogue checks the rule looked for, found or not, so a check with no issues still counts as passed.</summary>
    public IReadOnlyList<string> Covers { get; init; } = Array.Empty<string>();
    /// <summary>Every element the rule checked (see <see cref="CheckedElement"/>).</summary>
    public IReadOnlyList<CheckedElement> Checked { get; init; } = Array.Empty<CheckedElement>();
}

/// <summary>One element a rule checked. Plain data, safe to show in the UI.</summary>
/// <param name="Value">The parameter value as stored ("" when empty or not found).</param>
/// <param name="Context">Rule-specific detail: for doors, the host wall's fire rating (null if the scope is not by wall).</param>
public sealed record CheckedElement(long ElementId, string Category, bool Passed, string Value, string? Context = null)
{
    /// <summary>Context for a value that is filled in and allowed but failed a further check (MMI below the delivery target).</summary>
    public const string AllowedValue = "allowed";

    /// <summary>Counts as passing, unless the rule's values could not be verified (unreadable code list).</summary>
    public static int Passing(RuleSummary summary, IEnumerable<ModelIssue> issues)
    {
        bool unverified = issues.Any(i => i.IsUnverified && i.RuleName == summary.RuleName);
        return summary.Checked.Count(c => c.Passed && !(unverified && c.Value.Length > 0));
    }
}

public class ScanResult
{
    public List<ModelIssue> Issues { get; } = new();
    public List<RuleSummary> Summaries { get; } = new();
    /// <summary>Which phase and design options were scanned, and how many elements were skipped.</summary>
    public string ScopeSummary { get; set; } = "";
}
