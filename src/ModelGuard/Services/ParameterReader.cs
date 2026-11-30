using Autodesk.Revit.DB;

namespace ModelGuard.Services;

/// <summary>Result of looking up a parameter by name on an element, then on its type.</summary>
/// <param name="MatchCount">How many parameters on that element share the name. More than one = ambiguous.</param>
public record ParameterLookup(Parameter? Parameter, bool IsTypeParameter, bool HasValue, string DisplayValue, int MatchCount)
{
    public bool Exists => Parameter != null;
    public bool IsAmbiguous => MatchCount > 1;
}

/// <summary>Read-only parameter access. Checks the instance first, then the element type.</summary>
public static class ParameterReader
{
    public static ParameterLookup Find(Document doc, Element element, string parameterName)
    {
        IList<Parameter> matches = element.GetParameters(parameterName);
        if (matches.Count > 0)
            return Describe(matches[0], isType: false, matches.Count);

        ElementId typeId = element.GetTypeId();
        if (typeId != ElementId.InvalidElementId && doc.GetElement(typeId) is Element type)
        {
            matches = type.GetParameters(parameterName);
            if (matches.Count > 0)
                return Describe(matches[0], isType: true, matches.Count);
        }

        return new ParameterLookup(null, false, false, "(parameter not found)", 0);
    }

    public static bool HasValue(Parameter p) => p.StorageType switch
    {
        StorageType.String => !string.IsNullOrWhiteSpace(p.AsString()),
        StorageType.ElementId => p.AsElementId() != ElementId.InvalidElementId,
        StorageType.None => false,
        _ => p.HasValue
    };

    public static string Display(Parameter p)
    {
        if (!HasValue(p)) return "(empty)";
        return p.StorageType == StorageType.String ? p.AsString() : p.AsValueString() ?? "(empty)";
    }

    public static string StorageLabel(Parameter? p) => p?.StorageType switch
    {
        StorageType.String => "Text",
        StorageType.Integer => "Integer",
        StorageType.Double => "Number",
        StorageType.ElementId => "Element reference",
        null => "",
        _ => "Unknown"
    };

    private static ParameterLookup Describe(Parameter p, bool isType, int matchCount) =>
        new(p, isType, HasValue(p), Display(p), matchCount);
}
