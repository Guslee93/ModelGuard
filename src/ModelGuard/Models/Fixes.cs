using System.Globalization;
using ModelGuard.Services;

namespace ModelGuard.Models;

/// <summary>The operation previewed before a model write.</summary>
public enum ChangeKind { SetParameter, Delete }
/// <summary>Trusted model facts, gathered by FixCandidates rather than the page.</summary>
public sealed record FixCandidate(ModelIssue Issue, long TargetId, string TargetName, long ParameterId,
    string StorageType, int AffectedCount, string? BlockedReason);
/// <summary>One proposed write, including its target and explanation for review.</summary>
public sealed record ProposedChange(int Row, long ElementId, string ElementUniqueId, string ElementName, string Category,
    long TargetId, string TargetName, bool IsTypeParameter, int AffectedCount, string Parameter, long ParameterId,
    string OldValue, string NewValue, FixLevel Level, string Reason, bool Selected = true, ChangeKind Kind = ChangeKind.SetParameter);
/// <summary>A finding that cannot safely become a write.</summary>
public sealed record SkippedChange(long ElementId, string ElementName, string Reason);
/// <summary>The reviewable changes for one check.</summary>
public sealed record BatchPlan(string CheckId, string CheckName, IReadOnlyList<ProposedChange> Changes, IReadOnlyList<SkippedChange> Skipped)
{
    /// <summary>Names the single undo step using the actual applied count.</summary>
    public string UndoName(int applied) => $"ModelGuard: {CheckId} ({applied} {(applied == 1 ? "change" : "changes")})";
    /// <summary>Excludes empty values and deletion batches over the safety limit.</summary>
    public IReadOnlyList<ProposedChange> Ticked
    {
        get
        {
            bool allowDeletes = Changes.Count(change => change.Kind == ChangeKind.Delete) <= 50;
            return Changes.Where(row => row.Selected && row.NewValue.Trim().Length > 0 &&
                (row.Kind != ChangeKind.Delete || allowDeletes)).ToArray();
        }
    }
}
/// <summary>Scan settings needed when proposing and validating values.</summary>
public sealed record FixSettings(string MmiTarget, DoorFireRatingSettings FireRating);
/// <summary>Proposes and validates changes without accessing Revit.</summary>
public interface IFixProvider
{
    /// <summary>The exact catalogue ID served by this provider.</summary>
    string CheckId { get; }
    /// <summary>Builds a preview from trusted candidates.</summary>
    BatchPlan Plan(IReadOnlyList<FixCandidate> candidates, FixSettings settings);
    /// <summary>Explains why a proposed input cannot be written.</summary>
    string? ValueProblem(ProposedChange change, FixCandidate candidate, string newValue);
}
/// <summary>Limits bulk fixes to the checks supported in this milestone.</summary>
public static class FixProviders
{
    /// <summary>Finds an exact check ID, or null when unsupported.</summary>
    public static IFixProvider? For(string checkId) => checkId is "CL-02" or "MM-01" or "FR-01"
        ? new Provider(checkId) : null;

    private sealed class Provider(string checkId) : IFixProvider
    {
        private DoorFireRatingSettings fireRating = new();
        public string CheckId => checkId;

        public BatchPlan Plan(IReadOnlyList<FixCandidate> candidates, FixSettings settings)
        {
            fireRating = new DoorFireRatingSettings { NotRatedValues = settings.FireRating.NotRatedValues.ToList() };
            var changes = new List<ProposedChange>();
            var skipped = new List<SkippedChange>();
            var proposed = new List<(FixCandidate Candidate, string Value, FixLevel Level, string Reason)>();
            foreach (var candidate in candidates)
            {
                var issue = candidate.Issue;
                if (candidate.BlockedReason != null || candidate.ParameterId == 0)
                {
                    skipped.Add(new(issue.ElementId, issue.ElementName, candidate.BlockedReason ?? "the parameter is missing"));
                    continue;
                }
                if (CheckId == "CL-02")
                {
                    var diagnosis = issue.Tfm?.Diagnosis;
                    if (diagnosis?.SuggestedTfm == null ||
                        diagnosis.Source is not (SuggestionSource.Repair or SuggestionSource.Parts))
                    {
                        skipped.Add(new(issue.ElementId, issue.ElementName, diagnosis?.Why ?? issue.Description));
                        continue;
                    }
                    proposed.Add((candidate, diagnosis.SuggestedTfm,
                        diagnosis.Source == SuggestionSource.Repair ? FixLevel.Auto : FixLevel.Suggested, diagnosis.Why));
                }
                else
                    proposed.Add((candidate, CheckId == "MM-01" ? settings.MmiTarget.Trim() : "",
                        FixLevel.Suggested, issue.Description));
            }

            var conflictingTypes = proposed.Where(p => p.Candidate.Issue.IsTypeParameter)
                .GroupBy(p => (p.Candidate.TargetId, p.Candidate.ParameterId))
                .Where(group => group.Select(p => p.Value).Distinct(StringComparer.Ordinal).Skip(1).Any())
                .Select(group => group.Key).ToHashSet();
            var seenTypes = new HashSet<(long TargetId, long ParameterId)>();
            var seenInstances = new HashSet<long>();
            foreach (var proposal in proposed)
            {
                var candidate = proposal.Candidate;
                var issue = candidate.Issue;
                if (issue.IsTypeParameter)
                {
                    var key = (candidate.TargetId, candidate.ParameterId);
                    if (conflictingTypes.Contains(key))
                    {
                        skipped.Add(new(issue.ElementId, issue.ElementName,
                            "elements of this type need different values; fix the type by hand"));
                        continue;
                    }
                    if (!seenTypes.Add(key)) continue;
                }
                else if (!seenInstances.Add(candidate.TargetId))
                {
                    skipped.Add(new(issue.ElementId, issue.ElementName, "this element already has a proposed change"));
                    continue;
                }
                changes.Add(new(changes.Count, issue.ElementId, issue.ElementUniqueId, issue.ElementName, issue.Category,
                    candidate.TargetId, candidate.TargetName, issue.IsTypeParameter, candidate.AffectedCount,
                    issue.ParameterName, candidate.ParameterId, issue.CurrentValue, proposal.Value, proposal.Level,
                    proposal.Reason, proposal.Value.Trim().Length > 0));
            }
            return new(CheckId, CheckCatalogue.Find(CheckId)!.Name, changes, skipped);
        }

        public string? ValueProblem(ProposedChange change, FixCandidate candidate, string newValue)
        {
            string input = newValue.Trim();
            string? problem = FixDecision.InputProblem(candidate.Issue, input, candidate.StorageType);
            if (problem != null) return problem;
            if (change.Level == FixLevel.Auto && !string.Equals(input, change.NewValue, StringComparison.Ordinal))
                return "This row's value is fixed by the rule and cannot be edited.";
            string stored = candidate.StorageType == "Integer" &&
                int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                ? number.ToString(CultureInfo.InvariantCulture) : input;
            return CheckId == "FR-01" && !fireRating.IsRated(stored)
                ? $"'{input}' counts as not rated. Enter the door's fire rating." : null;
        }
    }
}
/// <summary>A preview bound to its document and scan; created only by ApprovalGate.</summary>
public sealed record ApprovedBatch(BatchPlan Plan, string DocKey, int ScanId);
/// <summary>The result of attempting one approved row.</summary>
public enum RowOutcome { Applied, Skipped, Error }
/// <summary>Preserves the row identity and model feedback for the user.</summary>
public sealed record BatchRowResult(int Row, long ElementId, string ElementName, RowOutcome Outcome, string Message);
/// <summary>Summarises a batch for the result banner.</summary>
public sealed record BatchResult(string CheckId, string UndoName, IReadOnlyList<BatchRowResult> Rows, bool RolledBack)
{
    /// <summary>Counts rows reported as applied.</summary>
    public int Applied => Rows.Count(row => row.Outcome == RowOutcome.Applied);
    /// <summary>Explains the outcome and the single undo step.</summary>
    public string Banner
    {
        get
        {
            var parts = new List<string>();
            if (Applied > 0) parts.Add($"{Applied} {(Applied == 1 ? "change" : "changes")} applied");
            int skipped = Rows.Count(row => row.Outcome == RowOutcome.Skipped);
            int failed = Rows.Count(row => row.Outcome == RowOutcome.Error);
            if (skipped > 0) parts.Add($"{skipped} skipped");
            if (failed > 0) parts.Add($"{failed} failed");
            return Applied > 0 ? string.Join(", ", parts) + " \u00b7 Ctrl+Z undoes all"
                : parts.Count == 0 ? "Nothing was changed." : "Nothing was changed: " + string.Join(", ", parts) + ".";
        }
    }
}
