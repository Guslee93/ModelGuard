using System.Globalization;
using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Shared logic for "every element in these categories must have this parameter filled in" checks.
/// Parameter name, categories and allowed values all come from settings; nothing is assumed.
/// </summary>
public abstract class RequiredParameterRule : IValidationRule
{
    private readonly ParameterRuleSettings _settings;

    protected RequiredParameterRule(ParameterRuleSettings settings) => _settings = settings;

    public abstract string Name { get; }
    public bool IsEnabled => _settings.Enabled;

    /// <summary>Which rule this is, for mapping each problem to its catalogue check (see <see cref="CheckIds"/>).</summary>
    protected abstract ParameterRuleKind Kind { get; }

    /// <summary>The catalogue checks this rule looks for.</summary>
    protected virtual IReadOnlyList<string> Covers => CheckIds.Covered(Kind, ApprovedCodes != null, hasTarget: false);

    /// <summary>Allowed values, or null if any non-empty value is acceptable.</summary>
    protected virtual IReadOnlyList<string>? AllowedValues => null;

    protected abstract string SuggestedAction { get; }

    /// <summary>Further check of a filled-in, allowed value. Returns the problem, or null if the value is fine.</summary>
    protected virtual string? ValueProblem(string value) => null;

    /// <summary>What kind of problem <see cref="ValueProblem"/> reports (TFM: not on the approved list).</summary>
    protected virtual ParameterOutcome ValueProblemOutcome => ParameterOutcome.ValueProblem;

    /// <summary>Attached to every issue, so a fix is checked against the same list.</summary>
    protected virtual CodeList? ApprovedCodes => null;

    /// <summary>If set, issues from this scan can't be fixed in ModelGuard, for this reason.</summary>
    protected virtual string? FixBlockedReason => null;

    /// <summary>What a rule found when looking at the whole element (see <see cref="Review"/>).</summary>
    /// <param name="Problem">The problem to report, or null for no issue.</param>
    /// <param name="Tfm">TFM structure details for the issue, if any.</param>
    /// <param name="SuggestedAction">Replaces the rule's general suggested action, if set.</param>
    /// <param name="Outcome">Replaces the kind of problem found so far, when the review found a different one (TFM structure).</param>
    protected record ElementReview(string? Problem, TfmIssueDetails? Tfm = null, string? SuggestedAction = null,
        ParameterOutcome? Outcome = null);

    /// <summary>
    /// Lets a rule look at the whole element after the standard checks, when the parameter exists once.
    /// Gets the problem found so far (null = none). The default keeps it as it is.
    /// </summary>
    protected virtual ElementReview Review(Document doc, Element element, ParameterLookup lookup, string? problem) =>
        new(problem);

    public virtual RuleResult Validate(Document doc, ScanScope scope)
    {
        var result = new RuleResult();
        var unknownCategories = new List<string>();
        IReadOnlyList<string>? allowed = AllowedValues is { Count: > 0 } a ? a : null;

        foreach (string categoryName in _settings.Categories)
        {
            if (!Enum.TryParse(categoryName, out BuiltInCategory category))
            {
                unknownCategories.Add(categoryName);
                continue;
            }

            var elements = new FilteredElementCollector(doc)
                .OfCategory(category)
                .WhereElementIsNotElementType();

            var categoryIssues = new List<ModelIssue>();
            int checkedHere = 0;
            string categoryLabel = categoryName.StartsWith("OST_", StringComparison.Ordinal) ? categoryName[4..] : categoryName;
            foreach (Element element in elements)
            {
                if (!scope.Includes(element))
                    continue;
                result.ElementsChecked++;
                checkedHere++;
                categoryLabel = element.Category?.Name ?? categoryLabel;
                ParameterLookup lookup = ParameterReader.Find(doc, element, _settings.ParameterName);

                string? problem;
                ParameterOutcome outcome;
                // True when the value is filled in and allowed, so only a further check can fail it (e.g. MMI below target).
                bool allowedValue = false;
                if (!lookup.Exists)
                {
                    problem = $"Parameter '{_settings.ParameterName}' not found on this element or its type.";
                    outcome = ParameterOutcome.NotFound;
                }
                else if (lookup.IsAmbiguous)
                {
                    problem = $"There are {lookup.MatchCount} parameters named '{_settings.ParameterName}' on this " +
                              $"{(lookup.IsTypeParameter ? "type" : "element")}, so ModelGuard cannot tell which one holds the value.";
                    outcome = ParameterOutcome.Ambiguous;
                }
                else if (!lookup.HasValue)
                {
                    problem = $"{_settings.ParameterName} is empty.";
                    outcome = ParameterOutcome.Empty;
                }
                else if (allowed != null && !allowed.Contains(RawValue(lookup.Parameter!)))
                {
                    problem = $"'{lookup.DisplayValue}' is not an allowed {_settings.ParameterName} value.";
                    outcome = ParameterOutcome.NotAllowed;
                }
                else
                {
                    allowedValue = true;
                    problem = ValueProblem(RawValue(lookup.Parameter!));
                    outcome = ValueProblemOutcome;
                }

                ElementReview review = lookup.Exists && !lookup.IsAmbiguous
                    ? Review(doc, element, lookup, problem)
                    : new ElementReview(problem);
                problem = review.Problem;
                outcome = review.Outcome ?? outcome;
                result.Checked.Add(new CheckedElement(element.Id.Value, element.Category?.Name ?? categoryLabel, problem == null,
                    lookup.Exists && !lookup.IsAmbiguous && lookup.HasValue ? RawValue(lookup.Parameter!) : "",
                    allowedValue ? CheckedElement.AllowedValue : null));
                if (problem == null)
                    continue;

                categoryIssues.Add(new ModelIssue
                {
                    RuleName = Name,
                    CheckId = CheckIds.ForParameter(Kind, outcome, review.Tfm?.Diagnosis.Problem ?? TfmProblem.None),
                    Category = element.Category?.Name ?? categoryName,
                    ElementId = element.Id.Value,
                    ElementUniqueId = element.UniqueId,
                    ElementName = ElementLabel(doc, element),
                    ParameterName = _settings.ParameterName,
                    ParameterExists = lookup.Exists,
                    IsTypeParameter = lookup.IsTypeParameter,
                    StorageType = ParameterReader.StorageLabel(lookup.Parameter),
                    AllowedValues = allowed,
                    ApprovedCodes = ApprovedCodes,
                    FixBlockedReason = FixBlockedReason,
                    CurrentValue = lookup.DisplayValue,
                    Description = problem,
                    Tfm = review.Tfm,
                    SuggestedAction = !lookup.Exists
                        ? $"Add the '{_settings.ParameterName}' parameter to this category, or correct the parameter name in ModelGuard settings."
                        : lookup.IsAmbiguous
                            ? $"Rename or remove the duplicate '{_settings.ParameterName}' parameter in Revit, then scan again."
                            : review.SuggestedAction ?? SuggestedAction
                });
            }

            result.Issues.AddRange(ModelIssue.FoldMissing(categoryIssues, checkedHere, Name, categoryLabel, _settings.ParameterName));
        }

        result.Covers.AddRange(Covers);
        result.Note = $"{result.ElementsChecked} elements checked in {string.Join(", ", _settings.Categories)}." +
                      (unknownCategories.Count > 0 ? $" Unknown categories in settings ignored: {string.Join(", ", unknownCategories)}." : "");
        return result;
    }

    /// <summary>The stored value as text, for comparison with allowed values (unit-free for numbers).</summary>
    internal static string RawValue(Parameter p) => p.StorageType switch
    {
        StorageType.String => p.AsString()?.Trim() ?? "",
        StorageType.Integer => p.AsInteger().ToString(CultureInfo.InvariantCulture),
        _ => p.AsValueString() ?? ""
    };

    internal static string ElementLabel(Document doc, Element element)
    {
        string typeName = doc.GetElement(element.GetTypeId())?.Name ?? element.Name;
        return element is FamilyInstance fi ? $"{fi.Symbol.FamilyName}: {typeName}" : typeName;
    }
}
