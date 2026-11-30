namespace ModelGuard.Services;

/// <summary>
/// Wording for the settings editor's parameter check. Pure logic with no Revit types, so it can be unit-tested;
/// ParameterCheck counts what it finds on sample elements and passes the counts here.
/// </summary>
public static class ParameterCheckText
{
    /// <summary>Describes how a parameter was found on the sampled elements of one category.</summary>
    /// <param name="sampled">Elements looked at.</param>
    /// <param name="capped">True if the category has more elements than were sampled.</param>
    /// <returns>The text, and whether it is a problem the user should fix before relying on the rule.</returns>
    public static (string Text, bool IsProblem) Describe(int sampled, bool capped, int instance, int type, int missing, int ambiguous)
    {
        if (sampled == 0)
            return ("No elements of this category in the model, so nothing to check.", false);

        string of = capped ? $"{sampled} sampled elements" : $"{sampled} element(s)";
        if (missing == sampled)
            return ($"Not found on any of {of}. Add it as a project or shared parameter for this category, or correct the name.", true);
        if (instance == sampled)
            return ($"Instance parameter on all {of}.", false);
        if (type == sampled)
            return ($"Type parameter on all {of}. A fix changes every element of the type.", false);

        var parts = new List<string>();
        if (instance > 0) parts.Add($"instance parameter on {instance}");
        if (type > 0) parts.Add($"type parameter on {type}");
        if (missing > 0) parts.Add($"missing on {missing}");
        if (ambiguous > 0) parts.Add($"more than one parameter with this name on {ambiguous} (ModelGuard can't tell which to use)");
        string text = $"Mixed across {of}: {string.Join(", ", parts)}.";
        return (char.ToUpperInvariant(text[0]) + text[1..], true);
    }
}
