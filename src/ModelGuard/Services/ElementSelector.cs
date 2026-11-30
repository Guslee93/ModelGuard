using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>Selects and zooms to an issue's element. Read-only: changes the selection, never the model.</summary>
public static class ElementSelector
{
    /// <returns>A status message for the user.</returns>
    public static string Select(UIApplication app, ModelIssue issue, string scannedDocKey)
    {
        long elementId = issue.ElementId;
        UIDocument? uiDoc = app.ActiveUIDocument;
        if (uiDoc == null)
            return "No model is open.";

        Document doc = uiDoc.Document;
        if (DocumentKey(doc) != scannedDocKey)
            return $"The active model ({doc.Title}) is not the one that was scanned. Switch back to it or click Scan Model.";

        var id = new ElementId(elementId);
        Element? element = doc.GetElement(id);
        if (element == null)
            return $"Element {elementId} no longer exists. Click Scan Model to refresh.";
        if (element.UniqueId != issue.ElementUniqueId)
            return $"Element {elementId} is no longer the element that was scanned. Click Scan Model to refresh.";

        // Related elements (e.g. the other wall of an overlap) carry no UniqueId, so only ones that still exist are added.
        var ids = new List<ElementId> { id };
        ids.AddRange(issue.RelatedElementIds.Where(r => r != elementId).Select(r => new ElementId(r)).Where(r => doc.GetElement(r) != null));
        string what = ids.Count > 1 ? $"{element.Name} ({elementId}) and {ids.Count - 1} related element(s)" : $"{element.Name} ({elementId})";
        uiDoc.Selection.SetElementIds(ids);
        try
        {
            uiDoc.ShowElements(ids);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            return $"Selected {what}, but no open view can show it.";
        }
        return $"Selected {what}.";
    }

    /// <summary>Identifies a document across calls: full path when saved, otherwise its title.</summary>
    public static string DocumentKey(Document doc) =>
        string.IsNullOrEmpty(doc.PathName) ? doc.Title : doc.PathName;
}
