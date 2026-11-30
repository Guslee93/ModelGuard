using Autodesk.Revit.DB;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>
/// The only code that writes a fix batch. It writes only what <c>ApprovalGate</c> approved, and it re-checks every
/// row against the model right before writing it, so a model that changed since the preview cannot be written to by
/// mistake (plan decision D3).
/// <para>
/// The whole batch is one <see cref="TransactionGroup"/>, so it is one undo step (SAFE-02). Inside it every row gets
/// its own <see cref="Transaction"/>, so a row Revit refuses only skips that row and the rest still apply (SAFE-04).
/// </para>
/// </summary>
public static class BatchExecutor
{
    /// <summary>
    /// Writes the approved rows. Call only with a plan <c>ApprovalGate</c> approved, inside Revit's API context.
    /// </summary>
    /// <param name="readBackThenRollBack">Self-test only (plan decision D11). When set, it is called with the document
    /// after the last row, inside the group, so the caller can read the values back; then the group is rolled back
    /// instead of being assimilated, and <see cref="BatchResult.RolledBack"/> is true. The host never passes one.</param>
    public static BatchResult Execute(Document doc, ApprovedBatch approved, Action<Document>? readBackThenRollBack = null)
    {
        IReadOnlyList<ProposedChange> rows = approved.Plan.Changes;
        string checkId = approved.Plan.CheckId;

        // Before anything starts: the whole batch is refused, with no transaction opened.
        string? refusal = Refusal(doc, approved);
        if (refusal != null)
        {
            return new(checkId, "",
                rows.Select(row => new BatchRowResult(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped, refusal)).ToList(),
                false);
        }

        var results = new List<BatchRowResult>();
        int applied = 0;
        bool rolledBack = false;
        string? groupProblem = null;

        using var group = new TransactionGroup(doc, approved.Plan.UndoName(rows.Count));
        try
        {
            group.Start();
            foreach (ProposedChange row in rows)
            {
                BatchRowResult result = ApplyRow(doc, checkId, row);
                results.Add(result);
                if (result.Outcome == RowOutcome.Applied)
                    applied++;
            }

            if (readBackThenRollBack != null)
            {
                // The self-test reads every value back inside the group, then the group is rolled back: the model
                // ends as it was. The counts above are provisional.
                readBackThenRollBack(doc);
                group.RollBack();
                rolledBack = true;
            }
            else if (applied == 0)
            {
                // Nothing was written, so there is no empty undo step.
                group.RollBack();
            }
            else
            {
                // The name carries the number actually applied, so the undo list and the banner agree (D5).
                group.SetName(approved.Plan.UndoName(applied));
                if (group.Assimilate() != TransactionStatus.Committed)
                    groupProblem = "Revit did not commit the batch.";
            }
        }
        catch (Exception ex)
        {
            // Something outside a row went wrong: the whole group fails and nothing stays applied (M3-005).
            groupProblem = ex.Message;
        }

        if (groupProblem != null)
        {
            TryRollBack(group);
            rolledBack = true;
            results = GroupFailureResults(rows, results, groupProblem);
            applied = 0;
        }

        return new(checkId, applied > 0 ? approved.Plan.UndoName(applied) : "", results, rolledBack);
    }

    /// <summary>Why the whole batch is refused before a transaction is opened, or null when it may start.</summary>
    private static string? Refusal(Document doc, ApprovedBatch approved)
    {
        if (doc.IsReadOnly)
            return "This model is open read-only, so it cannot be changed.";
        if (doc.IsLinked)
            return "This model is a linked model, and linked models are read-only.";
        if (ElementSelector.DocumentKey(doc) != approved.DocKey)
            return "The model changed since the preview was made.";
        return null;
    }

    /// <summary>
    /// Writes one row. Every check is done again here, against the model as it is now: the page is not trusted, and
    /// neither is the plan. A row that fails a check is skipped or failed on its own; the others carry on.
    /// </summary>
    private static BatchRowResult ApplyRow(Document doc, string checkId, ProposedChange row)
    {
        // 1. Deletions are not in this milestone (D9).
        if (row.Kind == ChangeKind.Delete)
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Error, "deletions arrive in M4");

        // 2. The element must still be the one that was scanned.
        Element? element = doc.GetElement(new ElementId(row.ElementId));
        if (element == null || element.UniqueId != row.ElementUniqueId)
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped, "no longer the scanned element");

        // 3. The target must still have the exact parameter that was previewed.
        Element? target = doc.GetElement(new ElementId(row.TargetId));
        Parameter? p = target?.Parameters.Cast<Parameter>().FirstOrDefault(x => x.Id.Value == row.ParameterId);
        if (target == null || p == null)
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped, "the parameter changed since the preview");

        // 4. The read-only checks, the same ones the single fix makes (D12). Whether the target is a type comes from
        // the target itself, which is what is written, so the group rule reads the same as it does for one fix.
        if (p.IsReadOnly)
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped, "read-only");
        string? preflight = ParameterFixer.PreflightProblem(doc, element, target, p, target is ElementType);
        if (preflight != null)
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped, preflight);

        // 5. The value must still be what the preview showed.
        string now = ParameterReader.Display(p);
        if (!string.Equals(now, row.OldValue, StringComparison.Ordinal))
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Skipped,
                $"changed since the preview (was '{row.OldValue}', now '{now}')");

        // 6. The value must be one Revit can store, parsed exactly as the single fix parses it.
        object value;
        try { value = ParameterFixer.Parse(doc, p, row.NewValue); }
        catch (FixException ex)
        {
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Error, ex.Message);
        }

        // 7. Write it in a transaction of its own, so a row Revit refuses only affects this row (D4, SAFE-04).
        var failures = new RowFailures();
        using var transaction = new Transaction(doc, $"ModelGuard: {checkId} row {row.Row}");
        try
        {
            // Revit's own pattern: take the transaction's options, point them at our preprocessor, give them back.
            FailureHandlingOptions options = transaction.GetFailureHandlingOptions();
            options.SetFailuresPreprocessor(failures);
            options.SetClearAfterRollback(true);
            transaction.SetFailureHandlingOptions(options);
            transaction.Start();

            bool set = value switch
            {
                string s => p.Set(s),
                int i => p.Set(i),
                double d => p.Set(d),
                _ => false
            };
            if (!set)
            {
                transaction.RollBack();
                return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Error, "Revit rejected the value");
            }

            TransactionStatus status = transaction.Commit();
            if (status != TransactionStatus.Committed)
            {
                string detail = failures.Messages.Count > 0
                    ? string.Join("; ", failures.Messages)
                    : "Revit did not commit the change.";
                return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Error, detail);
            }
        }
        catch (Exception ex)
        {
            // The row failed: roll this transaction back and keep going with the next one.
            if (transaction.HasStarted() && !transaction.HasEnded())
                transaction.RollBack();
            return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Error, ex.Message);
        }

        // 8. Written.
        return new(row.Row, row.ElementId, row.ElementName, RowOutcome.Applied, "");
    }

    /// <summary>
    /// What a group failure does to the rows: every row that was applied is undone and says so, and every row that
    /// was never reached says the batch stopped. Nothing is reported as applied, so the banner cannot claim changes
    /// that were rolled back (review M3-005).
    /// </summary>
    private static List<BatchRowResult> GroupFailureResults(IReadOnlyList<ProposedChange> rows,
        List<BatchRowResult> results, string problem)
    {
        var failed = new List<BatchRowResult>();
        for (int i = 0; i < rows.Count; i++)
        {
            if (i >= results.Count)
            {
                failed.Add(new(rows[i].Row, rows[i].ElementId, rows[i].ElementName, RowOutcome.Error,
                    $"the batch stopped: {problem}"));
                continue;
            }
            BatchRowResult result = results[i];
            failed.Add(result.Outcome == RowOutcome.Applied
                ? result with { Outcome = RowOutcome.Error, Message = $"undone because the batch failed: {problem}" }
                : result);
        }
        return failed;
    }

    /// <summary>Rolls the group back when it is still open, so no group is ever left open.</summary>
    private static void TryRollBack(TransactionGroup group)
    {
        try
        {
            if (group.HasStarted() && !group.HasEnded())
                group.RollBack();
        }
        catch (InvalidOperationException) { }     // it had already ended
    }

    /// <summary>
    /// Handles Revit's failures for one row's transaction: a warning is deleted and remembered, an error is
    /// remembered and rolls this row back. It never resolves a failure, never deletes or ungroups anything, and
    /// never shows a dialog (SAFE-04).
    /// </summary>
    private sealed class RowFailures : IFailuresPreprocessor
    {
        /// <summary>What Revit said, so the user gets Revit's own words instead of a generic failure.</summary>
        public List<string> Messages { get; } = new();

        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            foreach (FailureMessageAccessor failure in failuresAccessor.GetFailureMessages())
            {
                string text = failure.GetDescriptionText();
                if (failure.GetSeverity() == FailureSeverity.Warning)
                {
                    failuresAccessor.DeleteWarning(failure);
                    Messages.Add(text);
                    continue;
                }
                Messages.Add(text);
                return FailureProcessingResult.ProceedWithRollBack;
            }
            return FailureProcessingResult.Continue;
        }
    }
}
