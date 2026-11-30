using ModelGuard.Models;
using Xunit;

namespace ModelGuard.Tests;

/// <summary>Pure TFM parsing, master-part comparisons, and suggestions from existing values.</summary>
public class TfmDiagnosisTests
{
    private const string Valid = "++03=2420.008%AVD.008";
    private static readonly string[] Names = { "Plasserings-ID", "Systemforekomst-ID", "Komponenttype-ID" };
    private static string?[] P(string? location = "03", string? system = "2420.008", string? component = "AVD.008") =>
        new[] { location, system, component };
    private static PartChange C(int index, string current, string suggested) => new(index, Names[index], current, suggested);

    public static IEnumerable<object?[]> Cases()
    {
        object?[] Row(string? tfm, string?[]? parts, TfmProblem problem, string why = "", string? suggestion = null,
            SuggestionSource source = SuggestionSource.None, PartChange[]? changes = null, TfmFormat? format = null, bool reject = false) =>
            new object?[] { tfm, parts, problem, why, suggestion, source, changes ?? Array.Empty<PartChange>(), format ?? new TfmFormat(), reject };

        yield return Row(Valid, P(), TfmProblem.None);
        yield return Row("++03=2420.008-%AVD.008", P(), TfmProblem.None);
        yield return Row(Valid, P("++03", "=2420.008", "%AVD.008"), TfmProblem.None);
        yield return Row(Valid, null, TfmProblem.None);
        yield return Row(Valid, P(component: "AVD.002"), TfmProblem.PartsMismatch,
            "TFM is the master. Komponenttype-ID is 'AVD.002', TFM says 'AVD.008'.", changes: new[] { C(2, "AVD.002", "AVD.008") });
        yield return Row(Valid, P(system: "2420.001", component: "AVD.002"), TfmProblem.PartsMismatch,
            "TFM is the master. Systemforekomst-ID is '2420.001', TFM says '2420.008'; Komponenttype-ID is 'AVD.002', TFM says 'AVD.008'.",
            changes: new[] { C(1, "2420.001", "2420.008"), C(2, "AVD.002", "AVD.008") });
        yield return Row(Valid, P(""), TfmProblem.PartMissing,
            "TFM is the master. Plasserings-ID is empty, TFM says '03'.", changes: new[] { C(0, "", "03") });
        foreach (string value in new[] { "", "   " })
            yield return Row(value, P(), TfmProblem.Empty, $"TFM is empty. Its parts give {Valid}.", Valid, SuggestionSource.Parts);
        yield return Row(null, P(component: ""), TfmProblem.Empty,
            "TFM is empty, and Komponenttype-ID is empty, so the TFM can't be put together.", changes: new[] { C(2, "", "") });
        yield return Row(null, P("", component: null), TfmProblem.Empty,
            "TFM is empty, and Plasserings-ID and Komponenttype-ID are empty, so the TFM can't be put together.",
            changes: new[] { C(0, "", ""), C(2, "", "") });
        yield return Row(null, P("", "", ""), TfmProblem.Empty,
            "TFM is empty, and Plasserings-ID, Systemforekomst-ID and Komponenttype-ID are empty, so the TFM can't be put together.",
            changes: new[] { C(0, "", ""), C(1, "", ""), C(2, "", "") });
        yield return Row(null, P(system: "2420"), TfmProblem.Empty,
            "TFM is empty, and its parts don't form a valid TFM (++03=2420%AVD.008): Systemforekomst-ID '2420' should look like NNNN.nnn (e.g. 2420.001).",
            changes: new[] { C(1, "2420", "") });
        yield return Row(null, null, TfmProblem.Empty, "TFM is empty.");
        yield return Row("++03=2420,008%AVD.008", P(), TfmProblem.Malformed, "Comma instead of full stop.", Valid, SuggestionSource.Parts);
        yield return Row("++03=2420,008%AVD.008", null, TfmProblem.Malformed, "Comma instead of full stop.", Valid, SuggestionSource.Repair);
        foreach (string value in new[] { "++03 =2420.008%AVD.008", "++03 =2420,008%AVD.008" })
            yield return Row(value, null, TfmProblem.Malformed, "Contains spaces.", Valid, SuggestionSource.Repair);
        yield return Row("=2420.008%AVD.008", P("03", "", ""), TfmProblem.Malformed, "Missing ++location part.", Valid, SuggestionSource.Repair,
            new[] { C(1, "", "2420.008"), C(2, "", "AVD.008") });
        yield return Row("++=2420.008%AVD.008", P("03", "", ""), TfmProblem.Malformed, "Location is empty.", Valid, SuggestionSource.Repair,
            new[] { C(1, "", "2420.008"), C(2, "", "AVD.008") });
        yield return Row("++03=2420.008%008", null, TfmProblem.Malformed, "Missing component code (the % is followed by a number).");
        yield return Row("++03=2420.008%008", P(), TfmProblem.Malformed, "Missing component code (the % is followed by a number).", Valid, SuggestionSource.Parts);
        yield return Row("++003=2420.008%AVD.008", null, TfmProblem.Malformed, "Location ++003 must have 2 or 6 digits.");
        yield return Row("++03=2420.008AVD.008", null, TfmProblem.Malformed, "Missing %component type part.");
        yield return Row("++03=2420.008%AVD", null, TfmProblem.Malformed, "Does not match the TFM pattern ++LL=NNNN.nnn%BBB.nnn.");
        var restricted = new TfmFormat { AllowedLocations = Enumerable.Range(1, 9).Select(i => i.ToString("00")).ToArray() };
        yield return Row("++12=2420.008%AVD.008", null, TfmProblem.Malformed, "Location ++12 is not an allowed location.", format: restricted);
        yield return Row("++12=2420.008%AVD.008", P(), TfmProblem.Malformed, "Location ++12 is not an allowed location.", Valid, SuggestionSource.Parts, format: restricted);
        yield return Row(null, P(), TfmProblem.Empty,
            $"TFM is empty. Its parts give {Valid}. A suggestion ({Valid}) is not in the approved code list, so it is not offered.", reject: true);
        yield return Row("++03=2340.001-DUZ001%DUZ.248", P(system: "2340.001", component: "DUZ.248"), TfmProblem.None);
        yield return Row("++03=3600.001.04%RTA.001", null, TfmProblem.None);
        yield return Row("++123456=2420.008%AVD.008", null, TfmProblem.Malformed, "Location ++123456 must have 2 digits.",
            format: new TfmFormat { LocationDigits = new[] { 2 } });
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Diagnosis_matches_work_order(string? tfm, string?[]? parts, TfmProblem problem, string why,
        string? suggestion, SuggestionSource source, PartChange[] changes, TfmFormat format, bool reject)
    {
        var result = TfmDiagnosis.Diagnose(tfm, parts, Names, format, reject ? _ => false : null);
        Assert.Equal(problem, result.Problem);
        Assert.Equal(why, result.Why);
        Assert.Equal(suggestion, result.SuggestedTfm);
        Assert.Equal(source, result.Source);
        Assert.Equal(changes, result.PartChanges);
    }

    [Fact]
    public void Parse_combine_and_bare_preserve_existing_codes()
    {
        var parts = new TfmParts(TfmCode.Bare(0, " ++03 "), TfmCode.Bare(1, " =2420.008 "), TfmCode.Bare(2, " %AVD.008 "));
        Assert.Equal(Valid, TfmCode.Combine(parts));
        Assert.Equal(parts, TfmCode.Parse("  " + Valid + "  ", new TfmFormat()));
        Assert.Null(TfmCode.Parse("++03=2420.008%248", new TfmFormat()));
        Assert.Null(TfmCode.Parse("++123456=2420.008%AVD.008", new TfmFormat { LocationDigits = new[] { 2 } }));
        Assert.Equal("3600.001.04", TfmCode.Parse("++03=3600.001.04%RTA.001", new TfmFormat())!.System);
        Assert.Equal("03", TfmCode.Bare(0, " ++++03 "));
        Assert.Equal("2420.008", TfmCode.Bare(1, " ===2420.008 "));
        Assert.Equal("AVD.008", TfmCode.Bare(2, " %%%AVD.008 "));
        Assert.Equal("", TfmCode.Bare(0, null));
    }

    [Fact]
    public void Rejected_repair_removes_its_part_changes()
    {
        var result = TfmDiagnosis.Diagnose("=2420.008%AVD.008", P("03", "", ""), Names, new TfmFormat(), _ => false);
        Assert.Null(result.SuggestedTfm);
        Assert.Equal(SuggestionSource.None, result.Source);
        Assert.Empty(result.PartChanges);
        Assert.Equal($"Missing ++location part. A suggestion ({Valid}) is not in the approved code list, so it is not offered.", result.Why);
    }

    [Fact]
    public void Invalid_parts_without_a_repair_are_reported()
    {
        var result = TfmDiagnosis.Diagnose("broken", P("003", "2420", "avd"), Names, new TfmFormat());
        Assert.Null(result.SuggestedTfm);
        Assert.Equal(new[] { C(0, "003", ""), C(1, "2420", ""), C(2, "avd", "") }, result.PartChanges);
    }

    [Theory]
    [InlineData("++02=%")]
    [InlineData("++=%")]
    [InlineData("++02=-%")]
    public void A_template_is_named_as_such(string template)
    {
        var result = TfmDiagnosis.Diagnose(template, null, Names, new TfmFormat());
        Assert.Equal(TfmProblem.Malformed, result.Problem);
        Assert.Equal($"TFM is only a template ({template}): the system and component type are missing.", result.Why);
        Assert.Null(result.SuggestedTfm);
    }

    [Fact]
    public void A_template_gets_a_suggestion_when_the_parts_are_complete()
    {
        // Seen in ClientModel: TFM "++02=%", parts 02 / 2420.016 / AVD.016.
        var result = TfmDiagnosis.Diagnose("++02=%", P("02", "2420.016", "AVD.016"), Names, new TfmFormat());
        Assert.Equal("++02=2420.016%AVD.016", result.SuggestedTfm);
        Assert.Equal(SuggestionSource.Parts, result.Source);
    }

    [Fact]
    public void Ambiguous_part_shows_its_values()
    {
        var details = new TfmIssueDetails
        {
            Parts = new[] { new TfmPartValue("Plasserings-ID", "02 / 03", "Ambiguous"), new TfmPartValue("Systemforekomst-ID", "", "Type") },
            Diagnosis = TfmDiagnosis.Diagnose(null, null, Names, new TfmFormat())
        };
        Assert.Equal("(ambiguous: 02 / 03)", details.PartText(0));
        Assert.Equal("(empty) (type)", details.PartText(1));
    }

    // Seen in ClientModel: type "242.AV.016" has 2420.016 / AVD.016, its walls' TFMs say .015, .016 and .025.
    private static readonly bool[] TypeParts = { false, true, true };
    private static IReadOnlyCollection<string>[] TypeValues(string[] systems, string[] components) =>
        new IReadOnlyCollection<string>[] { new[] { "02" }, systems, components };

    [Fact]
    public void When_elements_of_a_type_disagree_the_type_value_wins()
    {
        string tfm = "++02=2420.025%AVD.025";
        string?[] parts = { "02", "2420.016", "AVD.016" };
        var first = TfmDiagnosis.Diagnose(tfm, parts, Names, new TfmFormat());
        var result = TfmDiagnosis.CheckAgainstType(first, tfm, parts, TypeParts,
            TypeValues(new[] { "2420.015", "2420.016", "2420.025" }, new[] { "AVD.015", "AVD.016", "AVD.025" }), Names, new TfmFormat());
        Assert.Equal("++02=2420.016%AVD.016", result.SuggestedTfm);
        Assert.Equal(SuggestionSource.TypeValues, result.Source);
        Assert.Empty(result.PartChanges);                     // no advice to change the type
        Assert.Equal("Elements of this type disagree, so this TFM is not trusted for type values (" +
                     "Systemforekomst-ID: their TFMs give 2420.015, 2420.016, 2420.025; " +
                     "Komponenttype-ID: their TFMs give AVD.015, AVD.016, AVD.025). " +
                     "With the type's values this TFM is ++02=2420.016%AVD.016.", result.Why);
    }

    [Fact]
    public void When_all_elements_of_a_type_agree_the_TFM_stays_the_master()
    {
        string tfm = "++02=2420.025%AVD.025";
        string?[] parts = { "02", "2420.016", "AVD.016" };
        var first = TfmDiagnosis.Diagnose(tfm, parts, Names, new TfmFormat());
        var result = TfmDiagnosis.CheckAgainstType(first, tfm, parts, TypeParts,
            TypeValues(new[] { "2420.025" }, new[] { "AVD.025" }), Names, new TfmFormat());
        Assert.Same(first, result);
        Assert.Equal(2, result.PartChanges.Count);
    }

    [Fact]
    public void Disagreeing_type_without_a_value_gets_no_suggestion()
    {
        string tfm = "++02=2420.025%AVD.025";
        string?[] parts = { "02", "", "AVD.025" };
        var first = TfmDiagnosis.Diagnose(tfm, parts, Names, new TfmFormat());
        var result = TfmDiagnosis.CheckAgainstType(first, tfm, parts, TypeParts,
            TypeValues(new[] { "2420.015", "2420.025" }, new[] { "AVD.025" }), Names, new TfmFormat());
        Assert.Null(result.SuggestedTfm);
        Assert.EndsWith("Fill in the type value(s), then scan again.", result.Why);
    }

    [Fact]
    public void Instance_parts_are_not_affected_by_the_type_check()
    {
        string tfm = "++03=2420.025%AVD.025";
        string?[] parts = { "02", "2420.025", "AVD.025" };    // only the instance location differs
        var first = TfmDiagnosis.Diagnose(tfm, parts, Names, new TfmFormat());
        var result = TfmDiagnosis.CheckAgainstType(first, tfm, parts, TypeParts,
            new IReadOnlyCollection<string>[] { new[] { "02", "03" }, new[] { "2420.025" }, new[] { "AVD.025" } }, Names, new TfmFormat());
        Assert.Same(first, result);
    }

    [Fact]
    public void Type_value_that_no_element_has_is_not_suggested()
    {
        string tfm = "++02=2420.025%AVD.025";
        string?[] parts = { "02", "2420.016", "AVD.016" };
        var first = TfmDiagnosis.Diagnose(tfm, parts, Names, new TfmFormat());
        var result = TfmDiagnosis.CheckAgainstType(first, tfm, parts, TypeParts,
            TypeValues(new[] { "2420.025", TfmDiagnosis.NoValidTfm }, new[] { "AVD.025", TfmDiagnosis.NoValidTfm }), Names, new TfmFormat());
        Assert.Null(result.SuggestedTfm);
        Assert.Empty(result.PartChanges);                     // and no advice to change the type either
        Assert.EndsWith("None of them matches the type value, so check this by hand.", result.Why);
    }

    // PA 0805 2.2.1.2: identical building parts share one system number. Same wording as pyRevit tfm_rules.
    private static readonly TfmFormat NumberCheck = new() { CheckSystemNumber = true, ApprovedSystemNumbers = new[] { "2330.002" } };

    [Theory]
    [InlineData("++02=2420.001%AVD.016", null)]                       // .001 is the normal number
    [InlineData("++02=2330.002%AVC.001", null)]                       // approved for the project
    [InlineData("++02=3600.002.04%RTA.001", null)]                    // technical system: numbering is normal there
    [InlineData("++02=2420.%AVD.016", null)]                          // not a valid TFM: other checks report it
    [InlineData("++02=2440.002%DIZ.248",
        "System number 2440.002 (PA 0805 2.2.1.2): identical building parts share one number, e.g. 2440.001. " +
        "Another number needs a documented project decision.")]
    [InlineData("++02=2420.016%AVD.016",                              // seen in ClientModel
        "System number 2420.016 (PA 0805 2.2.1.2): identical building parts share one number, e.g. 2420.001. " +
        "Another number needs a documented project decision. It appears to copy the type number (AVD.016).")]
    public void System_number_note(string tfm, string? expected) =>
        Assert.Equal(expected, TfmDiagnosis.SystemNumberNote(tfm, NumberCheck));

    [Fact]
    public void System_number_check_is_off_by_default() =>
        Assert.Null(TfmDiagnosis.SystemNumberNote("++02=2420.016%AVD.016", new TfmFormat()));
}
