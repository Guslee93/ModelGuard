using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// Reads the Revit facts a fix provider needs: one candidate per issue, built from the scanned host document only.
/// Nothing here is taken from the page, and nothing here writes. A finding that cannot be changed safely comes back
/// with the reason, so the provider turns it into a skipped row the user can read.
/// </summary>
public static class FixCandidates
{
    /// <summary>Reads the Revit facts a provider needs, one candidate per issue, from the scanned host document only.</summary>
    public static IReadOnlyList<FixCandidate> Read(Document doc, IReadOnlyList<ModelIssue> issues)
    {
        var candidates = new List<FixCandidate>();
        // How many elements of each type, counted once per type: a check can have thousands of findings and a type
        // is the same for all of them.
        var typeCounts = new Dictionary<long, int>();

        foreach (ModelIssue issue in issues)
        {
            // SAFE-05: a linked model is read-only, so nothing in it can be a target.
            if (doc.IsLinked)
            {
                candidates.Add(Blocked(issue, "in a linked model; linked models are read-only"));
                continue;
            }
            // A finding about the model or a whole category is not about one element, so there is nothing to write.
            if (issue.IsModelCheck || issue.IsCategoryIssue || issue.ElementId <= 0)
            {
                candidates.Add(Blocked(issue, "not an element finding"));
                continue;
            }

            Element? element = doc.GetElement(new ElementId(issue.ElementId));
            if (element == null || element.UniqueId != issue.ElementUniqueId)
            {
                candidates.Add(Blocked(issue, "no longer the scanned element; scan again"));
                continue;
            }

            ParameterLookup lookup = ParameterReader.Find(doc, element, issue.ParameterName);
            if (!lookup.Exists)
            {
                // No parameter to write: the provider names it and the user sees it as skipped.
                candidates.Add(new(issue, element.Id.Value, element.Name, 0, "", 1, null));
                continue;
            }
            if (lookup.IsAmbiguous)
            {
                candidates.Add(Blocked(issue,
                    $"There are {lookup.MatchCount} parameters named '{issue.ParameterName}' on this " +
                    $"{(lookup.IsTypeParameter ? "type" : "element")}, so ModelGuard cannot tell which one to change. " +
                    "Fix it manually in Revit, or rename the duplicate parameter."));
                continue;
            }

            Parameter p = lookup.Parameter!;
            if (p.IsReadOnly)
            {
                candidates.Add(Blocked(issue, "read-only"));
                continue;
            }

            // The target is what gets written: the type for a type parameter, otherwise the element itself.
            Element? target = lookup.IsTypeParameter ? doc.GetElement(element.GetTypeId()) : element;
            if (target == null)
            {
                candidates.Add(Blocked(issue, "no longer the scanned element; scan again"));
                continue;
            }

            // The same read-only checks the single fix makes: a group placed more than once, a read-only model, or
            // somebody else owning the element.
            string? preflight = ParameterFixer.PreflightProblem(doc, element, target, p, lookup.IsTypeParameter);
            if (preflight != null)
            {
                candidates.Add(Blocked(issue, preflight));
                continue;
            }

            int affected = lookup.IsTypeParameter ? InstancesOfType(doc, element, target.Id, typeCounts) : 1;
            candidates.Add(new(issue, target.Id.Value, target.Name, p.Id.Value, ParameterReader.StorageLabel(p),
                affected, null));
        }
        return candidates;
    }

    /// <summary>How many elements of this type the category has: a type change reaches all of them.</summary>
    private static int InstancesOfType(Document doc, Element element, ElementId typeId, Dictionary<long, int> cache)
    {
        if (cache.TryGetValue(typeId.Value, out int cached))
            return cached;
        var instances = new FilteredElementCollector(doc).WhereElementIsNotElementType();
        if (element.Category != null)
            instances = instances.OfCategoryId(element.Category.Id);
        int count = instances.Count(e => e.GetTypeId() == typeId);
        cache[typeId.Value] = count;
        return count;
    }

    /// <summary>A finding that cannot become a write, with the reason the user reads.</summary>
    private static FixCandidate Blocked(ModelIssue issue, string reason) =>
        new(issue, issue.ElementId, issue.ElementName, 0, "", 1, reason);
}
