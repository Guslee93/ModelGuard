using System.Text.RegularExpressions;

namespace ModelGuard.Models;

/// <summary>The problem found in a TFM or its part parameters.</summary>
public enum TfmProblem { None, Empty, Malformed, PartsMismatch, PartMissing }

/// <summary>Where a suggested TFM came from.</summary>
public enum SuggestionSource
{
    None,
    /// <summary>The three part parameters put together.</summary>
    Parts,
    /// <summary>The same TFM with its format corrected.</summary>
    Repair,
    /// <summary>This TFM with the type's part values, because the elements of the type disagree.</summary>
    TypeValues
}

/// <summary>One part parameter that should change. Suggested is empty when the right value is unknown.</summary>
public sealed record PartChange(int Index, string ParameterName, string Current, string Suggested);

/// <summary>A diagnosis, an optional TFM suggestion, and the part parameters that should change.</summary>
public sealed record TfmDiagnosisResult(
    TfmProblem Problem, string Why, string? SuggestedTfm, SuggestionSource Source,
    IReadOnlyList<PartChange> PartChanges);

/// <summary>Diagnoses TFM values without inventing codes or accessing Revit.</summary>
public static class TfmDiagnosis
{
    /// <summary>Checks a TFM and optional three parts; an optional approved-list check filters suggestions.</summary>
    public static TfmDiagnosisResult Diagnose(string? tfm, IReadOnlyList<string?>? parts,
        IReadOnlyList<string> partNames, TfmFormat format, Func<string, bool>? accepts = null)
    {
        string value = tfm?.Trim() ?? "";
        string[]? bare = parts == null ? null : Enumerable.Range(0, 3).Select(i => TfmCode.Bare(i, parts[i])).ToArray();
        TfmParts? parsed = TfmCode.Parse(value, format);
        if (parsed != null)
        {
            var changes = Differences(parsed, parts, partNames);
            if (changes.Count == 0)
                return new(TfmProblem.None, "", null, SuggestionSource.None, changes);
            bool missing = changes.All(c => TfmCode.Bare(c.Index, c.Current) == "");
            string why = "TFM is the master. " + string.Join("; ", changes.Select(c =>
                TfmCode.Bare(c.Index, c.Current) == ""
                    ? $"{c.ParameterName} is empty, TFM says '{c.Suggested}'"
                    : $"{c.ParameterName} is '{c.Current}', TFM says '{c.Suggested}'")) + ".";
            return new(missing ? TfmProblem.PartMissing : TfmProblem.PartsMismatch, why, null, SuggestionSource.None, changes);
        }

        string? fromParts = bare != null && bare.All(p => p != "")
            ? TfmCode.Combine(new TfmParts(bare[0], bare[1], bare[2])) : null;
        bool usableParts = fromParts != null && TfmCode.Parse(fromParts, format) != null;
        var problems = new List<PartChange>();
        if (bare != null)
        {
            for (int i = 0; i < 3; i++)
                if (bare[i] == "" || PartProblem(i, bare[i], format) != null)
                    problems.Add(new(i, partNames[i], parts![i]?.Trim() ?? "", ""));
        }

        string reason;
        string? suggestion = null;
        SuggestionSource source = SuggestionSource.None;
        if (value == "")
        {
            reason = "TFM is empty.";
            if (bare != null && bare.Any(p => p == ""))
            {
                string[] names = Enumerable.Range(0, 3).Where(i => bare[i] == "").Select(i => partNames[i]).ToArray();
                string joined = names.Length == 1 ? names[0] : string.Join(", ", names.Take(names.Length - 1)) + " and " + names[^1];
                reason = $"TFM is empty, and {joined} {(names.Length == 1 ? "is" : "are")} empty, so the TFM can't be put together.";
                problems = problems.Where(c => bare[c.Index] == "").Select(c => c with { Current = "" }).ToList();
            }
            else if (usableParts)
            {
                reason = $"TFM is empty. Its parts give {fromParts}.";
                suggestion = fromParts;
                source = SuggestionSource.Parts;
            }
            else if (bare != null)
            {
                string details = string.Join("; ", problems.Select(c => $"{c.ParameterName} '{bare[c.Index]}' {PartProblem(c.Index, bare[c.Index], format)}"));
                reason = $"TFM is empty, and its parts don't form a valid TFM ({fromParts}): " +
                    (details == "" ? FormatReason(fromParts!, format) : details) + ".";
            }
        }
        else
        {
            reason = FormatReason(value, format) + ".";
            if (usableParts)
            {
                suggestion = fromParts;
                source = SuggestionSource.Parts;
            }
            else
            {
                string repair = value.Replace(" ", "").Replace(',', '.');
                if (bare != null && PartProblem(0, bare[0], format) == null)
                {
                    if (repair.StartsWith("="))
                        repair = "++" + bare[0] + repair;
                    else if (repair.StartsWith("++="))
                        repair = "++" + bare[0] + repair[2..];
                }
                if (TfmCode.Parse(repair, format) != null)
                {
                    suggestion = repair;
                    source = SuggestionSource.Repair;
                }
            }
        }

        if (suggestion != null)
        {
            if (accepts != null && !accepts(suggestion))
            {
                reason += $" A suggestion ({suggestion}) is not in the approved code list, so it is not offered.";
                suggestion = null;
                source = SuggestionSource.None;
                problems.Clear();
            }
            else
                problems = Differences(TfmCode.Parse(suggestion, format)!, parts, partNames);
        }
        return new(value == "" ? TfmProblem.Empty : TfmProblem.Malformed, reason, suggestion, source, problems);
    }

    /// <summary>
    /// A type part is shared by every element of the type, so one element's TFM is only the master for it when
    /// all elements of that type agree. If their TFMs disagree, this TFM is not trusted for that part: when the
    /// type has a valid value, the suggestion is this TFM with the type's values; otherwise nothing is suggested.
    /// </summary>
    /// <param name="tfm">This element's TFM (valid, or the result is returned unchanged).</param>
    /// <param name="isTypePart">For each part: true if it is a type parameter.</param>
    /// <param name="typeValues">For each part: the distinct values the valid TFMs of all elements of this type give.</param>
    /// <summary>
    /// PA 0805 2.2.1.2 for building systems (system codes 2xxx): identical building parts share one system number,
    /// e.g. 2420.001, and there should be no logic in the running number. Returns a warning for a valid TFM whose
    /// 2xxx system number isn't .001 and isn't approved for the project, or null. The pyRevit tool uses the same
    /// text (tfm_rules.system_number_note).
    /// </summary>
    public static string? SystemNumberNote(string? tfm, TfmFormat format)
    {
        if (!format.CheckSystemNumber || TfmCode.Parse(tfm, format) is not { } parsed)
            return null;
        string[] system = parsed.System.Split('.');          // "2420", "016" (, sub-number)
        if (!system[0].StartsWith("2", StringComparison.Ordinal) || system[1] == "001" ||
            format.ApprovedSystemNumbers.Contains(parsed.System))
            return null;
        string note = $"System number {parsed.System} (PA 0805 2.2.1.2): identical building parts share one number, " +
                      $"e.g. {system[0]}.001. Another number needs a documented project decision.";
        return parsed.ComponentType.Split('.')[1] == system[1]
            ? note + $" It appears to copy the type number ({parsed.ComponentType})."
            : note;
    }

    /// <summary>Stands for an element of the type without a valid TFM; it counts as disagreeing.</summary>
    public const string NoValidTfm = "(no valid TFM)";

    public static TfmDiagnosisResult CheckAgainstType(TfmDiagnosisResult result, string? tfm,
        IReadOnlyList<string?> parts, IReadOnlyList<bool> isTypePart, IReadOnlyList<IReadOnlyCollection<string>> typeValues,
        IReadOnlyList<string> partNames, TfmFormat format, Func<string, bool>? accepts = null)
    {
        if (result.Problem is not (TfmProblem.PartsMismatch or TfmProblem.PartMissing) ||
            TfmCode.Parse(tfm, format) is not { } parsed)
            return result;
        List<PartChange> disputed = result.PartChanges
            .Where(c => isTypePart[c.Index] && typeValues[c.Index].Count > 1).ToList();
        if (disputed.Count == 0)
            return result;

        List<PartChange> kept = result.PartChanges.Except(disputed).ToList();
        string why = "Elements of this type disagree, so this TFM is not trusted for type values (" +
                     string.Join("; ", disputed.Select(c =>
                         $"{c.ParameterName}: their TFMs give {string.Join(", ", typeValues[c.Index].OrderBy(v => v, StringComparer.Ordinal))}")) +
                     ").";

        // This TFM with each disputed part replaced by the type's own value - only if the type has valid values.
        string[] combined = { parsed.Location, parsed.System, parsed.ComponentType };
        foreach (PartChange c in disputed)
            combined[c.Index] = TfmCode.Bare(c.Index, parts[c.Index]);
        if (disputed.Any(c => combined[c.Index] == ""))
            return new(result.Problem, why + " Fill in the type value(s), then scan again.", null, SuggestionSource.None, kept);
        // The type's value is only trusted if at least one element of the type has it in its TFM.
        if (disputed.Any(c => !typeValues[c.Index].Contains(combined[c.Index])))
            return new(result.Problem, why + " None of them matches the type value, so check this by hand.", null, SuggestionSource.None, kept);

        string candidate = TfmCode.Combine(new TfmParts(combined[0], combined[1], combined[2]));
        if (TfmCode.Parse(candidate, format) == null)
            return new(result.Problem, why + $" The type's values don't form a valid TFM ({candidate}).", null, SuggestionSource.None, kept);
        if (accepts != null && !accepts(candidate))
            return new(result.Problem, why + $" A suggestion ({candidate}) is not in the approved code list, so it is not offered.",
                null, SuggestionSource.None, kept);
        return new(result.Problem, why + $" With the type's values this TFM is {candidate}.", candidate, SuggestionSource.TypeValues, kept);
    }

    private static List<PartChange> Differences(TfmParts parsed, IReadOnlyList<string?>? parts, IReadOnlyList<string> names)
    {
        var changes = new List<PartChange>();
        if (parts == null)
            return changes;
        string[] expected = { parsed.Location, parsed.System, parsed.ComponentType };
        for (int i = 0; i < 3; i++)
            if (TfmCode.Bare(i, parts[i]) != expected[i])
                changes.Add(new(i, names[i], parts[i]?.Trim() ?? "", expected[i]));
        return changes;
    }

    private static string? PartProblem(int index, string value, TfmFormat format)
    {
        if (index == 0)
        {
            if (!Regex.IsMatch(value, @"^\d+$") || !format.LocationDigits.Contains(value.Length))
                return $"should be {string.Join(" or ", format.LocationDigits)} digits";
            if (format.AllowedLocations.Count > 0 && !format.AllowedLocations.Contains(value))
                return "is not an allowed location";
            return null;
        }
        if (index == 1)
            return Regex.IsMatch(value, @"^\d{4}\.\d{3}(?:\.\d{2,3})?$") ? null : "should look like NNNN.nnn (e.g. 2420.001)";
        return Regex.IsMatch(value, @"^[A-Z]{3}\.\d{3}(?:\.\d{3})?$") ? null : "should look like BBB.nnn (e.g. AVD.001)";
    }

    private static string FormatReason(string value, TfmFormat format)
    {
        if (value.Contains(' ')) return "Contains spaces";
        // A template like "++02=%" or "++=-%": the separators are there, the codes are not.
        if (Regex.IsMatch(value, @"^\+\+\d*=-?%$")) return $"TFM is only a template ({value}): the system and component type are missing";
        if (value.Contains(',') && TfmCode.Parse(value.Replace(',', '.'), format) != null) return "Comma instead of full stop";
        if (value.StartsWith("++=")) return "Location is empty";
        if (!value.StartsWith("++")) return "Missing ++location part";
        int percent = value.IndexOf('%');
        if (percent < 0) return "Missing %component type part";
        if (percent + 1 < value.Length && char.IsDigit(value[percent + 1])) return "Missing component code (the % is followed by a number)";
        Match location = Regex.Match(value, @"^\+\+(\d+)=");
        if (location.Success)
        {
            string digits = location.Groups[1].Value;
            if (!format.LocationDigits.Contains(digits.Length))
                return $"Location ++{digits} must have {string.Join(" or ", format.LocationDigits)} digits";
            if (format.AllowedLocations.Count > 0 && !format.AllowedLocations.Contains(digits))
                return $"Location ++{digits} is not an allowed location";
        }
        return "Does not match the TFM pattern ++LL=NNNN.nnn%BBB.nnn";
    }
}
