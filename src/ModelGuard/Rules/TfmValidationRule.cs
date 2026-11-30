using System.IO;
using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Elements in the configured categories must have a TFM classification and, if the project has an approved code
/// list, a code from that list. Missing, invalid and unverified values are reported apart.
/// With CheckStructure on, the TFM's form is checked too and compared with the three part parameters it is put
/// together from. A suggestion is only ever built from values already in the model (the parts, or a certain
/// format repair) and is never written without the user clicking Fix Selected. Codes are never invented.
/// </summary>
public class TfmValidationRule : RequiredParameterRule
{
    private readonly TfmRuleSettings _settings;
    private readonly string? _codeListPath;
    private CodeList? _codes;
    private string? _unavailable;

    /// <param name="codeListPath">The resolved ApprovedCodesFile, or null if none is configured.</param>
    public TfmValidationRule(TfmRuleSettings settings, string? codeListPath) : base(settings)
    {
        _settings = settings;
        _codeListPath = codeListPath;
    }

    public override string Name => "TFM classification";

    protected override ParameterRuleKind Kind => ParameterRuleKind.Tfm;

    protected override IReadOnlyList<string> Covers =>
        CheckIds.CoveredTfm(_settings.CheckStructure, _settings.PartParameters != null, _settings.CheckSystemNumber, _codes != null);

    // ValueProblem below is the approved-list check.
    protected override ParameterOutcome ValueProblemOutcome => ParameterOutcome.NotApproved;

    // With the structure check on, ModelGuard does suggest values - but only from what is already in the model.
    private string NoInventing => _settings.CheckStructure
        ? "ModelGuard only suggests values that are already in the model."
        : "ModelGuard does not suggest codes.";

    protected override string SuggestedAction => _codes != null
        ? $"Enter a code from the project's approved list ({Path.GetFileName(_codes.Source)}). {NoInventing}"
        : $"Enter the TFM code from the project's classification requirements. {NoInventing}";

    private static readonly string[] GenericPartNames = { "Location", "System", "Component type" };

    /// <summary>
    /// For each element type: the distinct location / system / component type values in the TFMs of all its
    /// elements in the scan. An element without a valid TFM adds <see cref="TfmDiagnosis.NoValidTfm"/>.
    /// </summary>
    private Dictionary<long, HashSet<string>[]> _typeTfms = new();

    private static readonly IReadOnlyCollection<string>[] NoTypeValues =
        { Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>() };

    /// <summary>
    /// First pass over the same elements the scan checks: which TFMs each type's elements have. Needed because a
    /// type part may only follow one element's TFM when all elements of that type agree.
    /// </summary>
    private void CollectTypeTfms(Document doc, ScanScope scope)
    {
        _typeTfms = new Dictionary<long, HashSet<string>[]>();
        if (!_settings.CheckStructure || _settings.PartParameters == null)
            return;
        TfmFormat format = _settings.Format();
        foreach (string categoryName in _settings.Categories)
        {
            if (!Enum.TryParse(categoryName, out BuiltInCategory category))
                continue;
            foreach (Element element in new FilteredElementCollector(doc).OfCategory(category).WhereElementIsNotElementType())
            {
                if (!scope.Includes(element))
                    continue;
                long typeId = element.GetTypeId().Value;
                if (!_typeTfms.TryGetValue(typeId, out HashSet<string>[]? sets))
                    _typeTfms[typeId] = sets = new[] { new HashSet<string>(), new HashSet<string>(), new HashSet<string>() };
                ParameterLookup lookup = ParameterReader.Find(doc, element, _settings.ParameterName);
                TfmParts? parsed = lookup.Exists && !lookup.IsAmbiguous && lookup.HasValue
                    ? TfmCode.Parse(lookup.DisplayValue, format) : null;
                sets[0].Add(parsed?.Location ?? TfmDiagnosis.NoValidTfm);
                sets[1].Add(parsed?.System ?? TfmDiagnosis.NoValidTfm);
                sets[2].Add(parsed?.ComponentType ?? TfmDiagnosis.NoValidTfm);
            }
        }
    }

    /// <summary>The values among the TFMs of this element's type (built once per scan, see CollectTypeTfms).</summary>
    private IReadOnlyCollection<string>[] TypeValues(Element element) =>
        _typeTfms.TryGetValue(element.GetTypeId().Value, out HashSet<string>[]? sets) ? sets : NoTypeValues;

    protected override ElementReview Review(Document doc, Element element, ParameterLookup lookup, string? problem)
    {
        if (!_settings.CheckStructure)
            return new ElementReview(problem);

        TfmFormat format = _settings.Format();
        string? tfm = lookup.HasValue ? lookup.DisplayValue : null;
        IReadOnlyList<string>? names = _settings.PartParameters;

        // Read the three parts. They are only compared when all three exist once (instance or type).
        var parts = new List<TfmPartValue>();
        string?[]? values = null;
        var notUsable = new List<string>();
        if (names != null)
        {
            values = new string?[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                TfmPartValue part = ReadPart(doc, element, names[i]);
                parts.Add(part);
                values[i] = part.Value;
                if (part.Scope is "Missing" or "Ambiguous")
                    notUsable.Add(names[i]);
            }
            if (notUsable.Count > 0)
                values = null;
        }

        Func<string, bool>? accepts = _codes != null ? _codes.Accepts : null;
        TfmDiagnosisResult diagnosis = TfmDiagnosis.Diagnose(tfm, values, names ?? GenericPartNames, format, accepts);
        if (values != null)
            diagnosis = TfmDiagnosis.CheckAgainstType(diagnosis, tfm, values, parts.Select(p => p.Scope == "Type").ToList(),
                TypeValues(element), names!, format, accepts);
        var details = new TfmIssueDetails { Parts = parts, Diagnosis = diagnosis, Format = format };

        // PA 0805 2.2.1.2: a 2xxx system number other than .001 needs a project decision. A warning, never a fix.
        string? numberNote = TfmDiagnosis.SystemNumberNote(tfm, format);

        // Structure is fine: keep whatever the standard checks found (e.g. not on the code list).
        if (diagnosis.Problem == TfmProblem.None)
        {
            if (problem != null)
                return new ElementReview(numberNote == null ? problem : problem + " " + numberNote, details);
            return numberNote == null
                ? new ElementReview(null)
                : new ElementReview(numberNote, details, NumberAction(tfm, format), ParameterOutcome.NeedsDecision);
        }

        // A valid TFM that is not on the approved list can't be the master: copying it into the parts would spread
        // an unapproved code. Keep the list error and don't offer part changes.
        if (problem != null && diagnosis.Problem is TfmProblem.PartsMismatch or TfmProblem.PartMissing)
        {
            var unapproved = new TfmIssueDetails
            {
                Parts = parts,
                Format = format,
                Diagnosis = diagnosis with { PartChanges = Array.Empty<PartChange>() }
            };
            return new ElementReview(problem + " The parts were not corrected from it, because TFM itself is not approved." +
                (numberNote == null ? "" : " " + numberNote), unapproved);
        }

        string why = diagnosis.Why;
        if (notUsable.Count > 0)
            why += $" Parts not compared: {string.Join(", ", notUsable)} not found, or found more than once with different values.";
        if (numberNote != null)
            why += " " + numberNote;
        // A structure problem (empty, malformed, parts differ) decides the check, whatever the standard checks found.
        return new ElementReview(why, details, ActionFor(diagnosis, parts), ParameterOutcome.ValueProblem);
    }

    /// <summary>
    /// One part value. Several parameters with the same name (e.g. a project and a shared parameter) are fine when
    /// they agree - at most one distinct filled-in value. If they hold different values, the part is Ambiguous and
    /// its values are shown, because ModelGuard can't know which one is right.
    /// </summary>
    private static TfmPartValue ReadPart(Document doc, Element element, string name)
    {
        ParameterLookup lookup = ParameterReader.Find(doc, element, name);
        if (!lookup.Exists)
            return new TfmPartValue(name, "", "Missing");
        string scope = lookup.IsTypeParameter ? "Type" : "Instance";
        if (!lookup.IsAmbiguous)
            return new TfmPartValue(name, lookup.HasValue ? lookup.DisplayValue.Trim() : "", scope);

        Element? owner = lookup.IsTypeParameter ? doc.GetElement(element.GetTypeId()) : element;
        List<string> filled = (owner?.GetParameters(name) ?? new List<Parameter>())
            .Where(ParameterReader.HasValue)
            .Select(p => ParameterReader.Display(p).Trim())
            .Where(v => v.Length > 0)
            .Distinct()
            .ToList();
        return filled.Count <= 1
            ? new TfmPartValue(name, filled.FirstOrDefault() ?? "", scope)
            : new TfmPartValue(name, string.Join(" / ", filled), "Ambiguous");
    }

    /// <summary>What to do about a system number warning.</summary>
    private static string NumberAction(string? tfm, TfmFormat format)
    {
        string system = TfmCode.Parse(tfm, format)!.System;
        return $"Use {system.Split('.')[0]}.001 for identical building parts, in TFM and in the type's system part, " +
               $"or add {system} to the approved system numbers in settings if the project has decided on it.";
    }

    /// <summary>What to do, in words: use the suggested TFM, or change / fill in the listed parts.</summary>
    private static string? ActionFor(TfmDiagnosisResult diagnosis, IReadOnlyList<TfmPartValue> parts)
    {
        if (diagnosis.SuggestedTfm is { } suggested)
        {
            string from = diagnosis.Source switch
            {
                SuggestionSource.Parts => "put together from its parts",
                SuggestionSource.TypeValues => "this TFM with its type's values",
                _ => "the same value with the format corrected"
            };
            return $"Suggested TFM: {suggested} ({from}). Click 'Use suggestion', check the value, then Fix Selected.";
        }

        var steps = diagnosis.PartChanges.Select(change =>
        {
            string where = change.Index < parts.Count && parts[change.Index].Scope == "Type"
                ? "type parameter: changing it affects every element of this type"
                : "instance parameter";
            string current = change.Current.Length == 0 ? "(empty)" : change.Current;
            return change.Suggested.Length > 0
                ? $"Change {change.ParameterName} ({where}) from '{current}' to '{change.Suggested}'."
                : $"Fill in {change.ParameterName} ({where}).";
        }).ToList();

        return steps.Count == 0
            ? null
            : string.Join(" ", steps) + " Part parameters are changed in Revit; ModelGuard only writes TFM.";
    }

    protected override CodeList? ApprovedCodes => _codes;

    // A list is required but unreadable: any value typed now would be written unchecked.
    protected override string? FixBlockedReason => _unavailable == null ? null
        : $"The approved TFM code list could not be read ({_unavailable}), so a new value can't be checked. " +
          "Fix the code list (or clear ApprovedCodesFile in settings), then scan again.";

    protected override string? ValueProblem(string value) =>
        _codes == null || _codes.Accepts(value)
            ? null
            : $"'{value}' is not in the approved TFM code list ({Path.GetFileName(_codes.Source)}" +
              (_codes.Match == CodeMatch.Prefix ? ", codes match as a prefix)." : ").");

    public override RuleResult Validate(Document doc, ScanScope scope)
    {
        _codes = null;
        _unavailable = null;
        string? unavailable = null;
        if (_codeListPath != null)
        {
            try
            {
                _codes = CodeList.Load(_codeListPath, _settings.CodeMatch);
                if (_codes.Count == 0)
                {
                    unavailable = "the file contains no codes";
                    _codes = null;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unavailable = ex is FileNotFoundException or DirectoryNotFoundException ? "file not found" : ex.Message;
            }
        }

        _unavailable = unavailable;
        CollectTypeTfms(doc, scope);
        RuleResult result = base.Validate(doc, scope);
        if (_codes != null)
        {
            result.Note += $" Checked against {_codes.Count} approved code(s) in {Path.GetFileName(_codes.Source)}.";
        }
        else if (unavailable != null)
        {
            // Without the list, every filled-in value is unverified rather than valid or invalid.
            // An issue about a filled-in TFM (malformed, parts differ) still has a value the list never checked.
            int notFilled = result.Issues.Sum(i => i.IsCategoryIssue ? i.ElementCount
                : i.Tfm is { } t && t.Diagnosis.Problem != TfmProblem.Empty ? 0 : 1);
            int unverified = result.ElementsChecked - notFilled;
            result.Note += $" Code list not read ({unavailable}): {unverified} value(s) not verified.";
            if (unverified > 0)
                result.Issues.Add(ModelIssue.CodeListUnavailable(Name, _settings.ParameterName, _codeListPath!, unavailable, unverified));
        }
        return result;
    }
}
