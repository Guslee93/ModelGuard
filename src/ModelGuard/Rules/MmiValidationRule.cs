using ModelGuard.Models;

namespace ModelGuard.Rules;

/// <summary>Elements in the configured categories must have an MMI level from the project's allowed list.</summary>
public class MmiValidationRule : RequiredParameterRule
{
    private readonly MmiRuleSettings _settings;

    public MmiValidationRule(MmiRuleSettings settings) : base(settings) => _settings = settings;

    public override string Name => "MMI level";

    protected override ParameterRuleKind Kind => ParameterRuleKind.Mmi;

    protected override IReadOnlyList<string> Covers =>
        CheckIds.Covered(Kind, hasCodeList: false, hasTarget: _settings.TargetLevel.Trim().Length > 0);

    protected override IReadOnlyList<string>? AllowedValues => _settings.AllowedValues;

    protected override string SuggestedAction =>
        "Set the MMI level agreed for this element at the current project phase." +
        (_settings.TargetLevel.Trim().Length > 0 ? $" The next delivery needs at least MMI {_settings.TargetLevel.Trim()}." : "") +
        (_settings.AllowedValues.Count > 0 ? $" Allowed: {string.Join(", ", _settings.AllowedValues)}." : "");

    /// <summary>An allowed level below the delivery target (BEP 12: MMI 400 for working drawings, 500 for FDV).</summary>
    protected override string? ValueProblem(string value) => MmiLevel.BelowTarget(value, _settings.TargetLevel);
}
