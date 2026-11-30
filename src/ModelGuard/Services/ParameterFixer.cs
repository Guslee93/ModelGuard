using System.Globalization;
using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>A validated, not-yet-applied change. Shown to the user for confirmation before Apply.</summary>
public class FixPlan
{
    public long TargetElementId { get; init; }
    public string TargetName { get; init; } = "";
    public string ParameterName { get; init; } = "";
    /// <summary>Exact identity of the validated parameter (built-in id or project/shared parameter element id).</summary>
    public long ParameterId { get; init; }
    public bool IsTypeParameter { get; init; }
    public string StorageType { get; init; } = "";
    public string OldValue { get; init; } = "";
    public string NewValueText { get; init; } = "";
    /// <summary>Parsed value: string, int or double (internal units).</summary>
    public object NewValue { get; init; } = "";
    /// <summary>Every model element whose value changes (more than one for type parameters).</summary>
    public List<long> AffectedElementIds { get; init; } = new();
}

public record FixResult(bool Success, string Message);

/// <summary>
/// The only part of ModelGuard that writes to the model. Two steps so the UI can ask first:
/// Prepare validates and describes the change; Apply performs it in a single transaction.
/// </summary>
public static class ParameterFixer
{
    public static FixPlan Prepare(Document doc, ModelIssue issue, string input)
    {
        input = input.Trim();
        if (input.Length == 0)
            throw new FixException("Enter a value. ModelGuard never fills in values for you.");

        Element? element = doc.GetElement(new ElementId(issue.ElementId));
        if (element == null)
            throw new FixException($"Element {issue.ElementId} no longer exists. Click Scan Model to refresh.");
        if (element.UniqueId != issue.ElementUniqueId)
            throw new FixException($"Element {issue.ElementId} is no longer the element that was scanned. Click Scan Model to refresh.");

        ParameterLookup lookup = ParameterReader.Find(doc, element, issue.ParameterName);
        if (!lookup.Exists)
            throw new FixException($"'{issue.ParameterName}' does not exist on this element or its type. " +
                                   "Add it to the family or project first; ModelGuard does not create parameters.");
        if (lookup.IsAmbiguous)
            throw new FixException($"There are {lookup.MatchCount} parameters named '{issue.ParameterName}' on this " +
                                   $"{(lookup.IsTypeParameter ? "type" : "element")}, so ModelGuard cannot tell which one to change. " +
                                   "Fix it manually in Revit, or rename the duplicate parameter.");

        Parameter p = lookup.Parameter!;
        if (FixDecision.InputProblem(issue, input, ParameterReader.StorageLabel(p)) is { } inputProblem)
            throw new FixException(inputProblem);
        if (p.IsReadOnly)
            throw new FixException($"'{issue.ParameterName}' is read-only (it may be calculated by Revit).");

        object value = Parse(doc, p, input);

        Element target = lookup.IsTypeParameter ? doc.GetElement(element.GetTypeId()) : element;
        Preflight(doc, element, target, p, lookup.IsTypeParameter);
        var instances = new FilteredElementCollector(doc).WhereElementIsNotElementType();
        if (element.Category != null)
            instances = instances.OfCategoryId(element.Category.Id);
        List<long> affected = lookup.IsTypeParameter
            ? instances
                .Where(e => e.GetTypeId() == target.Id)
                .Select(e => e.Id.Value)
                .ToList()
            : new List<long> { element.Id.Value };

        return new FixPlan
        {
            TargetElementId = target.Id.Value,
            TargetName = target.Name,
            ParameterName = issue.ParameterName,
            ParameterId = p.Id.Value,
            IsTypeParameter = lookup.IsTypeParameter,
            StorageType = ParameterReader.StorageLabel(p),
            OldValue = lookup.DisplayValue,
            NewValueText = input,
            NewValue = value,
            AffectedElementIds = affected
        };
    }

    public static FixResult Apply(Document doc, FixPlan plan)
    {
        Element? target = doc.GetElement(new ElementId(plan.TargetElementId));
        // Write to the exact parameter Prepare validated, not to whatever a name lookup returns now.
        Parameter? p = target?.Parameters.Cast<Parameter>().FirstOrDefault(x => x.Id.Value == plan.ParameterId);
        if (target == null || p == null)
            return new FixResult(false, "The element or parameter changed since the fix was prepared. Nothing was modified.");

        string targetName = target.Name;
        using (var t = new Transaction(doc, $"ModelGuard: set {plan.ParameterName}"))
        {
            try
            {
                t.Start();
                bool set = plan.NewValue switch
                {
                    string s => p.Set(s),
                    int i => p.Set(i),
                    double d => p.Set(d),
                    _ => false
                };
                if (!set)
                {
                    t.RollBack();
                    return new FixResult(false, "Revit rejected the value. Nothing was modified.");
                }

                if (t.Commit() != TransactionStatus.Committed)
                    return new FixResult(false, "Revit did not commit the change (it may have been cancelled by a warning). Nothing was modified.");
            }
            catch (Exception ex)
            {
                if (t.HasStarted() && !t.HasEnded())
                    t.RollBack();
                return new FixResult(false, "The change failed and was rolled back. Nothing was modified.\n" + ex.Message);
            }
        }

        // Committed from here on: never report a rollback because a follow-up read fails.
        string newValue;
        try { newValue = ParameterReader.Display(p); }
        catch (Exception) { newValue = plan.NewValueText; }

        return new FixResult(true,
            $"{plan.ParameterName} set to '{newValue}' on {targetName}. " +
            $"{plan.AffectedElementIds.Count} element(s) affected. Undo with Ctrl+Z in Revit.");
    }

    /// <summary>
    /// Read-only checks for conditions where Revit would refuse or undo the change, so the user gets the real reason
    /// before confirming instead of a generic failure afterwards. Changes nothing (no checkout, no borrowing).
    /// </summary>
    private static void Preflight(Document doc, Element element, Element target, Parameter p, bool isTypeParameter)
    {
        if (PreflightProblem(doc, element, target, p, isTypeParameter) is { } problem)
            throw new FixException(problem);
    }

    /// <summary>
    /// The same read-only checks as <see cref="Preflight"/>, but without throwing: the reason a change cannot be made,
    /// or null when it can. Both the single fix and the batch candidates call this, so one set of rules applies to
    /// both (plan decision D12). The wording is the one the single fix has always shown.
    /// </summary>
    internal static string? PreflightProblem(Document doc, Element element, Element target, Parameter p, bool isTypeParameter)
    {
        if (doc.IsReadOnly)
            return "This model is open read-only, so it cannot be changed.";

        // In nested groups, a change is refused if any group around the element is placed more than once, so check
        // the whole chain and report the group with the most copies.
        Group? group = null;
        int groupInstances = 0;
        for (Group? g = doc.GetElement(element.GroupId) as Group; g != null; g = doc.GetElement(g.GroupId) as Group)
        {
            int placed = g.GroupType?.Groups.Size ?? 0;
            if (group == null || placed > groupInstances)
                (group, groupInstances) = (g, placed);
        }
        if (FixDecision.GroupBlocksEdit(isTypeParameter, group != null,
                p.Definition is InternalDefinition { VariesAcrossGroups: true }, groupInstances))
        {
            return
                $"This element is in the group '{group!.Name}', which is placed {groupInstances} times. Revit only allows this " +
                "parameter to be changed inside the group (select the group, Edit Group, change it there), and the change " +
                "then applies to every copy of the group. " +
                "Alternatively, set the parameter to 'Values can vary by group instance' in Project Parameters.";
        }

        if (!doc.IsWorkshared)
            return null;

        // The target is what gets written: the type for type parameters, otherwise the element itself.
        string what = isTypeParameter ? $"The type '{target.Name}'" : "This element";

        switch (WorksharingUtils.GetModelUpdatesStatus(doc, target.Id))
        {
            case ModelUpdatesStatus.UpdatedInCentral:
                return $"{what} was changed by someone else in the central model. " +
                       "Use Collaborate > Reload Latest, then Scan Model and try again.";
            case ModelUpdatesStatus.DeletedInCentral:
                return $"{what} was deleted by someone else in the central model. " +
                       "Use Collaborate > Reload Latest, then Scan Model.";
        }

        if (WorksharingUtils.GetCheckoutStatus(doc, target.Id, out string owner) == CheckoutStatus.OwnedByOtherUser)
            return $"{what} is being edited by {Owner(owner)}. Ask them to synchronize and relinquish it " +
                   "(or place an editing request in Revit), then try again.";

        Workset? workset = doc.GetWorksetTable().GetWorkset(target.WorksetId);
        string me = doc.Application.Username;
        if (workset != null && !string.IsNullOrEmpty(workset.Owner) && !string.Equals(workset.Owner, me, StringComparison.OrdinalIgnoreCase))
            return $"{what} is on workset '{workset.Name}', which {Owner(workset.Owner)} has open for editing. " +
                   "Ask them to synchronize and relinquish it, then try again.";

        return null;
    }

    private static string Owner(string name) => string.IsNullOrEmpty(name) ? "another user" : $"'{name}'";

    /// <summary>
    /// Turns the text the user typed into the value Revit stores: text as it is, a whole number, a Yes/No as 1 or 0,
    /// or a number in the project's own units. The batch executor uses this too, so a batch and a single fix store
    /// the same value for the same text.
    /// </summary>
    internal static object Parse(Document doc, Parameter p, string input)
    {
        switch (p.StorageType)
        {
            case StorageType.String:
                return input;

            case StorageType.Integer:
                if (p.Definition.GetDataType() == SpecTypeId.Boolean.YesNo)
                {
                    return input.ToLowerInvariant() switch
                    {
                        "yes" or "true" or "1" => 1,
                        "no" or "false" or "0" => 0,
                        _ => throw new FixException("This is a Yes/No parameter. Enter Yes or No.")
                    };
                }
                if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                    return i;
                throw new FixException($"'{input}' is not a whole number, which this parameter requires.");

            case StorageType.Double:
                // Uses the project's own units, so "2400" in a mm project means 2400 mm.
                if (UnitFormatUtils.TryParse(doc.GetUnits(), p.Definition.GetDataType(), input, out double d))
                    return d;
                throw new FixException($"'{input}' is not a valid number for this parameter.");

            default:
                throw new FixException($"Editing {ParameterReader.StorageLabel(p)} parameters is not supported yet.");
        }
    }
}

/// <summary>A validation problem the user can fix (shown as-is, not as a crash).</summary>
public class FixException : Exception
{
    public FixException(string message) : base(message) { }
}
