using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// The phase and design-option filter shared by every rule in one scan, so all rules see the same elements.
/// Read-only. Only the host model is scanned: elements inside linked models are never collected.
/// </summary>
public class ScanScope
{
    private readonly ScanScopeSettings _settings;
    private readonly ElementId _phaseId;
    private readonly Dictionary<long, string?> _decisions = new();

    public string PhaseName { get; }

    private ScanScope(ScanScopeSettings settings, ElementId phaseId, string phaseName)
    {
        _settings = settings;
        _phaseId = phaseId;
        PhaseName = phaseName;
    }

    /// <summary>Resolves the configured phase. Throws if a named phase does not exist, rather than guessing.</summary>
    public static ScanScope Create(Document doc, ScanScopeSettings settings)
    {
        List<Phase> phases = doc.Phases.Cast<Phase>().ToList();
        if (phases.Count == 0)
            return new ScanScope(settings, ElementId.InvalidElementId, "");

        string wanted = settings.Phase.Trim();
        if (wanted.Length == 0)
            return new ScanScope(settings, phases[^1].Id, phases[^1].Name);

        Phase? match = phases.FirstOrDefault(p => string.Equals(p.Name.Trim(), wanted, StringComparison.OrdinalIgnoreCase));
        if (match == null)
            throw new InvalidOperationException(
                $"Phase '{wanted}' in ModelGuard settings (Scope.Phase) does not exist in this model. " +
                $"Phases in this model: {string.Join(", ", phases.Select(p => p.Name))}. " +
                "Leave Scope.Phase empty to use the last phase.");
        return new ScanScope(settings, match.Id, match.Name);
    }

    /// <summary>True if the element should be checked. Skipped elements are counted once per scan, by reason.</summary>
    public bool Includes(Element element)
    {
        long id = element.Id.Value;
        if (!_decisions.TryGetValue(id, out string? reason))
        {
            reason = ScopeDecision.ExclusionReason(PhaseOf(element), OptionOf(element), _settings);
            _decisions[id] = reason;
        }
        return reason == null;
    }

    /// <summary>One line for the dashboard, e.g. "Phase: New Construction · main model + primary options · skipped 3 (2 demolished, 1 temporary)".</summary>
    public string Describe()
    {
        string options = _settings.DesignOptions switch
        {
            DesignOptionScope.MainModelOnly => "main model only",
            DesignOptionScope.All => "all design options",
            _ => "main model + primary options"
        };
        string phase = PhaseName.Length > 0 ? $"Phase: {PhaseName}" : "No phases";

        var byReason = _decisions.Values.OfType<string>().GroupBy(r => r)
            .OrderByDescending(g => g.Count())
            .ToList();
        int skippedTotal = byReason.Sum(g => g.Count());
        string skippedText = skippedTotal == 0
            ? "no elements skipped"
            : $"skipped {skippedTotal} element(s): {string.Join(", ", byReason.Select(g => $"{g.Count()} {g.Key}"))}";

        return $"{phase}   ·   {options}   ·   {skippedText}";
    }

    private PhaseStatus PhaseOf(Element element)
    {
        if (_phaseId == ElementId.InvalidElementId ||
            !ScopeDecision.HasPhaseStatus(element.HasPhases(), element.CreatedPhaseId != ElementId.InvalidElementId))
            return PhaseStatus.NotPhased;

        return element.GetPhaseStatus(_phaseId) switch
        {
            ElementOnPhaseStatus.Past => PhaseStatus.Past,
            ElementOnPhaseStatus.Existing => PhaseStatus.Existing,
            ElementOnPhaseStatus.Demolished => PhaseStatus.Demolished,
            ElementOnPhaseStatus.New => PhaseStatus.New,
            ElementOnPhaseStatus.Temporary => PhaseStatus.Temporary,
            ElementOnPhaseStatus.Future => PhaseStatus.Future,
            _ => PhaseStatus.Unknown
        };
    }

    private static OptionMembership OptionOf(Element element) => element.DesignOption switch
    {
        null => OptionMembership.MainModel,
        { IsPrimary: true } => OptionMembership.PrimaryOption,
        _ => OptionMembership.SecondaryOption
    };
}
