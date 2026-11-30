using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// Revit's own warnings that break BEP modelling rules: duplicated elements, overlaps, room boundaries, joins.
/// Read-only: the warnings are read, never resolved. One issue per warning, with all its elements selectable.
/// </summary>
public class RevitWarningsRule : IValidationRule
{
    private const string NotFixable = "Fix this in Revit. ModelGuard only changes parameter values, never geometry.";

    private static readonly Dictionary<Guid, WarningKind> Kinds = BuildKinds();

    private readonly WarningsRuleSettings _settings;

    public RevitWarningsRule(WarningsRuleSettings settings) => _settings = settings;

    public string Name => "Revit warnings";
    public bool IsEnabled => _settings.Enabled;

    public RuleResult Validate(Document doc, ScanScope scope)
    {
        var result = new RuleResult();
        int other = 0, outOfScope = 0;
        foreach (FailureMessage warning in doc.GetWarnings())
        {
            WarningKind kind = Kinds.TryGetValue(warning.GetFailureDefinitionId().Guid, out WarningKind k) ? k : WarningKind.Other;
            List<Element> elements = warning.GetFailingElements().Concat(warning.GetAdditionalElements())
                .Distinct().Select(doc.GetElement).Where(e => e != null).ToList()!;
            List<Element> inScope = elements.Where(scope.Includes).ToList();
            if (inScope.Count == 0)
            {
                outOfScope++;
                continue;
            }
            if (kind == WarningKind.Other && !_settings.IncludeOther)
            {
                other++;
                continue;
            }

            // No ElementsChecked: a warning has no "passing" elements, so the rule reports a count, not a share.
            Element main = inScope[0];
            foreach (Element e in inScope)
                result.Checked.Add(new CheckedElement(e.Id.Value, e.Category?.Name ?? "", false, ""));
            result.Issues.Add(new ModelIssue
            {
                RuleName = Name,
                CheckId = CheckIds.ForWarning(kind),
                Category = main.Category?.Name ?? "",
                ElementId = main.Id.Value,
                ElementUniqueId = main.UniqueId,
                ElementName = Label(doc, main),
                ParameterName = "",
                ParameterExists = true,
                IsModelCheck = true,
                CurrentValue = WarningKinds.Label(kind),
                FixBlockedReason = NotFixable,
                RelatedElementIds = elements.Where(e => e.Id != main.Id).Select(e => e.Id.Value).ToList(),
                Description = $"{WarningKinds.Label(kind)}: {warning.GetDescriptionText()} " + WarningKinds.Why(kind),
                SuggestedAction = WarningKinds.Action(kind)
            });
        }

        result.Covers.AddRange(CheckIds.WarningChecks);
        result.Note = $"{result.Issues.Count} warning(s) the BEP cares about." +
                      (other > 0 ? $" {other} other warning(s) not listed (see Manage → Review Warnings)." : "") +
                      (outOfScope > 0 ? $" {outOfScope} warning(s) only about elements outside the scan scope." : "");
        return result;
    }

    private static string Label(Document doc, Element element)
    {
        string typeName = doc.GetElement(element.GetTypeId())?.Name ?? element.Name;
        return element is FamilyInstance fi ? $"{fi.Symbol.FamilyName}: {typeName}" : typeName;
    }

    private static Dictionary<Guid, WarningKind> BuildKinds()
    {
        var map = new Dictionary<Guid, WarningKind>();
        void Add(WarningKind kind, params FailureDefinitionId[] ids)
        {
            foreach (FailureDefinitionId id in ids)
                map[id.Guid] = kind;
        }

        Add(WarningKind.DuplicateInstances, BuiltInFailures.OverlapFailures.DuplicateInstances);
        Add(WarningKind.Overlap, BuiltInFailures.OverlapFailures.WallsOverlap, BuiltInFailures.OverlapFailures.FloorsOverlap);
        Add(WarningKind.RoomBoundary,
            BuiltInFailures.OverlapFailures.RoomSeparationLinesOverlap, BuiltInFailures.OverlapFailures.WallRoomSeparationOverlap,
            BuiltInFailures.OverlapFailures.AreaBoundaryLinesOverlap, BuiltInFailures.OverlapFailures.WallAreaBoundaryOverlap);
        // Rooms not enclosed or redundant are reported by the rooms rule, so they are not repeated here.
        Add(WarningKind.Join,
            BuiltInFailures.JoinElementsFailures.CannotKeepJoined, BuiltInFailures.JoinElementsFailures.JoiningDisjoint,
            BuiltInFailures.JoinElementsFailures.JoiningDisjointWarn, BuiltInFailures.JoinElementsFailures.CannotJoinElementsWarn);
        Add(WarningKind.Inaccurate,
            BuiltInFailures.InaccurateFailures.InaccurateWall, BuiltInFailures.InaccurateFailures.InaccurateLine,
            BuiltInFailures.InaccurateFailures.InaccurateRoomSeparation, BuiltInFailures.InaccurateFailures.InaccurateSketchLine);
        return map;
    }
}
