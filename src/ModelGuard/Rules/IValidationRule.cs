using Autodesk.Revit.DB;
using ModelGuard.Models;
using ModelGuard.Services;

namespace ModelGuard.Rules;

/// <summary>
/// A read-only check. Rules never modify the model; they only report issues.
/// Add a new check by implementing this interface and registering it in ModelScanner.
/// Every rule must skip elements for which scope.Includes(element) is false, so all rules share one scan scope.
/// </summary>
public interface IValidationRule
{
    string Name { get; }
    bool IsEnabled { get; }
    RuleResult Validate(Document doc, ScanScope scope);
}

public class RuleResult
{
    public List<ModelIssue> Issues { get; } = new();
    public int ElementsChecked { get; set; }
    public string Note { get; set; } = "";
    /// <summary>The catalogue checks this rule looks for (see <see cref="RuleSummary.Covers"/>).</summary>
    public List<string> Covers { get; } = new();
    /// <summary>Every element the rule checked, passing or not. 1.0 does not use it; the 2.0 dashboard counts from it.</summary>
    public List<CheckedElement> Checked { get; } = new();
}
