using System.IO;
using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Rules;

namespace ModelGuard.Services;

/// <summary>Runs every enabled rule against the document, within one shared scan scope. Read-only: opens no transactions.</summary>
public class ModelScanner
{
    private readonly List<IValidationRule> _rules;
    private readonly ScanScopeSettings _scope;
    private readonly RequirementsSettings _requirements;
    private readonly string? _requirementsPath;

    /// <param name="modelFolder">The model's folder, where relative paths in settings (the TFM code list) start; null if it has none.</param>
    public ModelScanner(ValidationSettings settings, string? modelFolder = null)
    {
        _scope = settings.Scope;
        _rules = new List<IValidationRule>
        {
            new DoorFireRatingRule(settings.DoorFireRating),
            new TfmValidationRule(settings.Tfm, ResolveCodeList(settings.Tfm, modelFolder)),
            new MmiValidationRule(settings.Mmi),
            new RevitWarningsRule(settings.Warnings),
            new RoomRule(settings.Rooms),
        };
        _requirements = settings.Requirements;
        _requirementsPath = ResolveRequirements(settings.Requirements, modelFolder);
    }

    public static string? ResolveRequirements(RequirementsSettings requirements, string? modelFolder) =>
        CodeList.ResolvePath(requirements.File, modelFolder, Path.GetDirectoryName(ValidationSettings.FilePath)!);

    public static string? ResolveCodeList(TfmRuleSettings tfm, string? modelFolder) =>
        CodeList.ResolvePath(tfm.ApprovedCodesFile, modelFolder, Path.GetDirectoryName(ValidationSettings.FilePath)!);

    public ScanResult Scan(Document doc)
    {
        var scan = new ScanResult();
        ScanScope scope = ScanScope.Create(doc, _scope);
        foreach (IValidationRule rule in _rules.Where(r => r.IsEnabled))
            Add(scan, rule.Name, rule.Validate(doc, scope));

        // The requirements file is read at every scan, so edits to it apply without reopening ModelGuard.
        if (_requirements.Enabled && _requirementsPath != null)
        {
            (List<PropertyRequirementRule> rules, ModelIssue? setup) = PropertyRequirementRule.Load(_requirementsPath, _requirements);
            foreach (PropertyRequirementRule rule in rules)
                Add(scan, rule.Name, rule.Validate(doc, scope));
            if (setup != null)
            {
                var problem = new RuleResult { Note = setup.Description };
                problem.Issues.Add(setup);
                Add(scan, setup.RuleName, problem);
            }
        }
        scan.ScopeSummary = scope.Describe();
        return scan;
    }

    private static void Add(ScanResult scan, string name, RuleResult r)
    {
        scan.Issues.AddRange(r.Issues);
        scan.Summaries.Add(new RuleSummary
        {
            RuleName = name,
            ElementsChecked = r.ElementsChecked,
            IssueCount = r.Issues.Count,
            Note = r.Note,
            Covers = r.Covers,
            Checked = r.Checked
        });
    }
}
