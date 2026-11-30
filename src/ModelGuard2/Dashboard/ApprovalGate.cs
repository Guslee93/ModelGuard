using System.Security.Cryptography;
using ModelGuard.Models;

namespace ModelGuard2.Dashboard;

/// <summary>
/// Holds the plans C# has shown and decides whether an Apply may proceed. One instance per host.
/// A message from the preview page is never enough on its own: it has to name a plan this gate issued and still
/// holds, and every row is checked again here before anything is approved. Anything wrong refuses the whole
/// submission; nothing is ever applied in part.
/// </summary>
public sealed class ApprovalGate
{
    /// <summary>A plan that is on show, with the facts it was built from.</summary>
    private sealed record Held(BatchPlan Plan, IReadOnlyList<FixCandidate> Candidates, IFixProvider Provider,
        string DocKey, int ScanId);

    private readonly Dictionary<string, Held> _open = new(StringComparer.Ordinal);

    /// <summary>Stores the plan and returns a fresh single-use token (32 lower-case hex characters).</summary>
    public string Open(BatchPlan plan, IReadOnlyList<FixCandidate> candidates, IFixProvider provider, string docKey, int scanId)
    {
        string token = NewToken();
        _open[token] = new Held(plan, candidates, provider, docKey, scanId);
        return token;
    }

    /// <summary>
    /// Refuses the whole submission unless all of this holds: the message is an Apply for this token and is
    /// understood; the token is still open; the document and the scan are the ones it was issued for; there is at
    /// least one row; every row is a row of this plan and appears once; and every value can be written. A refusal
    /// leaves the token open, so the user can correct a value and press Apply again.
    /// </summary>
    public Approval Approve(string token, string docKey, int scanId, PreviewRequest request)
    {
        if (request.Command != "apply" || request.Plan != token || request.Malformed)
            return Refuse("The preview message was not understood. Nothing was changed.");
        if (!_open.TryGetValue(token, out Held? held))
            return Refuse("This preview is no longer valid. Nothing was changed. Open the preview again.");
        if (held.DocKey != docKey || held.ScanId != scanId)
            return Refuse("The model or the scan changed since this preview. Nothing was changed.");
        if (request.Rows.Count == 0)
            return Refuse("No rows are ticked. Nothing was changed.");

        // Every row must be a row of this plan, and only once. A skipped element has no row number, so it cannot
        // be sent here at all.
        var byRow = held.Plan.Changes.GroupBy(change => change.Row).ToDictionary(group => group.Key, group => group.First());
        var submitted = new Dictionary<int, string>();
        foreach (RowChoice choice in request.Rows)
        {
            if (!byRow.ContainsKey(choice.Row) || submitted.ContainsKey(choice.Row))
                return Refuse($"Row {choice.Row} is not in this preview. Nothing was changed.");
            submitted[choice.Row] = choice.Value.Trim();
        }

        // Every value must be one that can actually be written.
        foreach (RowChoice choice in request.Rows)
        {
            ProposedChange change = byRow[choice.Row];
            string value = submitted[choice.Row];
            if (change.Kind == ChangeKind.Delete) continue;   // a deletion carries no value
            if (value.Length == 0)
                return Refuse($"Row {choice.Row} ({change.ElementName}) has no value.");
            if (change.Level == FixLevel.Auto)
            {
                // The rule decided this value, so the user cannot change it.
                if (!string.Equals(value, change.NewValue, StringComparison.Ordinal))
                    return Refuse($"Row {choice.Row} ({change.ElementName}): this value is set by the rule and cannot be edited.");
                continue;
            }
            FixCandidate? candidate = CandidateFor(held, change);
            if (candidate == null)
                return Refuse($"Row {choice.Row} ({change.ElementName}): no matching element for this row.");
            string? problem = held.Provider.ValueProblem(change, candidate, value);
            if (problem != null)
                return Refuse($"Row {choice.Row} ({change.ElementName}): {problem}");
        }

        // Approved: only the rows the user sent, with the values they sent, and the token is used up.
        List<ProposedChange> approved = held.Plan.Changes
            .Where(change => submitted.ContainsKey(change.Row))
            .Select(change => change with { NewValue = submitted[change.Row], Selected = true })
            .ToList();
        _open.Remove(token);
        return new Approval(true, "", new ApprovedBatch(held.Plan with { Changes = approved }, docKey, scanId));
    }

    /// <summary>Forgets one token: Cancel, or the window closed.</summary>
    public void Close(string token) => _open.Remove(token);

    /// <summary>Forgets every token: a new scan, or a document switch.</summary>
    public void CloseAll() => _open.Clear();

    private static Approval Refuse(string problem) => new(false, problem, null);

    /// <summary>
    /// The facts behind a row: an instance row belongs to its element, a type row to its type, because a type row
    /// is one row for every element of that type.
    /// </summary>
    private static FixCandidate? CandidateFor(Held held, ProposedChange change) =>
        change.IsTypeParameter
            ? held.Candidates.FirstOrDefault(candidate => candidate.TargetId == change.TargetId)
            : held.Candidates.FirstOrDefault(candidate => candidate.Issue.ElementId == change.ElementId);

    /// <summary>128 random bits as lower-case hex: a token that cannot be guessed and does not repeat.</summary>
    private static string NewToken()
    {
        byte[] bytes = new byte[16];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
