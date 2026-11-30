# ModelGuard 2.0 M3 (Fix loop) Plan

> **For agentic workers:** this is the design every M3 work order is cut from. Agents do not run this plan directly:
> they get one order in `docs/agent-orders/` and follow `AGENTS.md`. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** From a check row in the pane, open a preview of every proposed change, let the user untick or edit rows,
apply the ticked rows as **one undo step**, then rescan and show what changed. Three checks get fixes in M3: CL-02
(TFM format), MM-01 (MMI level) and FR-01 (door fire rating).

**Architecture:** Same split as M1 and M2. Revit-free code decides (`Models/Fixes.cs`: what to change and why;
`Dashboard/ApprovalGate.cs`: is this Apply allowed; `Models/ScanDelta.cs`: what the rescan changed) and is unit-tested.
Thin Revit classes gather facts (`Services/FixCandidates.cs`) and write (`Services/BatchExecutor.cs`, the only class
that writes a batch). The preview is a second embedded page (`Web/preview.html`) in a small modal window.

**Spec:** `docs/MODELGUARD2-PRD.md` sections 5 (principles 1, 4, 5), 6 (steps 5–7), 7 (fix levels, finding states),
11 (core contracts, preview dialog), 12 (SAFE-01…07). Master plan M3 section. Routing, tiers and hand-in:
`2026-10-27-agent-orchestration.md`.

**Branch:** `mg2/m3-fix` (from `master`). Every order branches from it as `agent/<ID>`.

## Decisions

**Taken by Gustav (27 Oct):** worksharing is postponed (master plan, "Postponed: worksharing"). The M3 gate tests one
user only. The ownership code stays and is reused, but no gate step needs a second user.

**Taken by Claude in this plan (change them in review if you disagree):**

| # | Decision | Why |
|---|---|---|
| D1 | **Preview and Apply happen inside one Revit API call.** The pane's "Fix" request is queued on `RevitDispatcher`; inside that call C# gathers facts, builds the plan, opens the preview as a **modal** window (`ShowDialog`), and — if the user approved — runs the executor before the call returns. | While a modal window is open inside Revit's API context, the user cannot edit the model, switch documents or undo. So the model the user previewed is the model that gets written. This is the 1.0 pattern (`ParameterFixer.Prepare` → `TaskDialog` → `Apply` in one dispatcher call), with a page instead of a TaskDialog |
| D2 | **Apply needs a plan token issued by C# for this dialog.** 128 random bits (`RandomNumberGenerator`), hex, single use, bound to the document key, the scan ID and the plan. It dies when the dialog closes, on Apply, on Cancel and on the next scan. "apply" is only read from the preview window's own WebView2; the pane's `PageRequest` has no apply command | The page only draws and asks (PRD 11). A message the page sends can never be enough on its own to write: it must name a plan C# issued and still holds |
| D3 | **Two layers of re-validation.** (a) Revit-free `ApprovalGate.Approve` checks the submission against the plan it issued: token, document, scan, row numbers, values. Any mismatch **refuses the whole submission** — it is never partially applied. (b) `BatchExecutor` re-checks every row against the model right before writing it (element, UniqueId, parameter ID, read-only, current value still equals the previewed old value, group, linked, ownership) and skips a row that fails | (a) catches a wrong or tampered message; (b) catches a model that is not what the facts said. Neither trusts the other |
| D4 | **One TransactionGroup per batch, one Transaction per row inside it**, each Transaction with its own `IFailuresPreprocessor`; the group is assimilated. The master plan said "one Transaction, a SubTransaction per element" — changed, see Review Focus 3 | Revit runs failure processing when a *Transaction* commits, not when a SubTransaction ends. With one Transaction, one row that raises an error at commit would roll back the whole batch, which breaks SAFE-04. One Transaction per row keeps the failure on that row. Assimilate still makes the whole group one undo step (SAFE-02). Cost is measured at the gate |
| D5 | **The undo name uses the number actually applied.** The group is named `ModelGuard: <check> (<n> changes)` with `SetName` just before `Assimilate`, n = rows applied. If n = 0 the group is rolled back, so no empty undo step appears | The PRD banner and the undo name must agree with what happened, not with what was ticked |
| D6 | **Type parameters are one row per type.** When the parameter to change is a type parameter, the row targets the type, shows "Type · affects N elements", and two findings on the same type collapse into one row. If they propose different values, the row is Skipped ("elements of this type need different values; fix the type by hand") | Writing a type value changes every instance of the type; the preview must say so, and two rows must never write the same target |
| D7 | **Fix levels per row.** CL-02: a format repair (`SuggestionSource.Repair`: ',' → '.', spaces removed) is an **Auto** row (value fixed, not editable); a TFM built from the part parameters (`SuggestionSource.Parts`) is a **Suggested** row (editable). A CL-02 finding with no suggestion is Skipped with the diagnosis as reason. MM-01: **Suggested**, proposed value = the ruleset's MMI target when one is set, else empty (the user types it). FR-01: **Suggested with no proposed value** — the user types one value per row or uses "Set all"; format repair arrives in M4.1 once the fire class format (Y6) is decided | Auto means a deterministic rule decided the value (PRD 7). Only the separator/space repair is deterministic in M3 |
| D8 | **A row with an empty new value cannot be applied.** The page cannot tick it; `ApprovalGate` refuses a submission that contains one. Values are validated with the same rules a single fix uses today (`FixDecision.InputProblem`: empty values, allowed values, pattern, TFM structure, approved codes) | "ModelGuard never fills in values for you" stays true: a Suggested value is only written after the user has seen it |
| D9 | **Deletions are in the contract, not in M3.** `ChangeKind.Delete` and the SAFE-03 rule (never pre-ticked for more than 50 elements) are in `Fixes.cs` and tested, so M4 (MH-03, MH-06, RM-04) needs no contract change. The M3 executor refuses a Delete row as Error ("deletions arrive in M4") | Keeps M4 from re-opening a reviewed contract; costs one enum value and one test |
| D10 | **Full rescan after Apply.** The delta compares the tallies before and after (`ScanDelta.Compare`). Rescanning only the affected checks is a performance item for M5.3 | One code path; ClientModel rescans in ~50 s, which the banner covers ("Rescanning…") |
| D11 | **The self-test applies a real batch and rolls it back.** `BatchExecutor.Execute(..., readBackThenRollBack: …)` (self-test only) runs the identical path, lets the self-test read every value back inside the group, then rolls the group back instead of assimilating. Ctrl+Z on a real assimilated batch is checked by hand at the gate | The API cannot press Ctrl+Z. Rolling back the group tests everything but the final `Assimilate`, and leaves the model as it was |
| D12 | **The 1.0 single-value fix is untouched.** The pane's existing per-issue "fix" (TaskDialog) keeps working. `ParameterFixer.Preflight` is split into a non-throwing `PreflightProblem` that both it and `FixCandidates` call; 1.0 behaviour does not change | One preflight, no copy of the group and ownership rules |

## Safety rules, mapped to the design

| Rule | Mechanism | Proven by |
|---|---|---|
| SAFE-01 no write without an approved preview | Only `BatchExecutor` writes a batch; its only caller is the preview flow after `ApprovalGate.Approve` returned an approved plan (D1, D2) | `ApprovalGateTests` (M3.3b); gate step 5 (Cancel and window-close leave no undo entry); O reads `ApprovalGate.cs` and `BatchExecutor.cs` in full |
| SAFE-02 one TransactionGroup named `ModelGuard: <check> (<n> changes)`, assimilated | D4, D5; name built by `BatchPlan.UndoName(n)` | `FixesTests.UndoName_*` (M3.1); gate step 3 (undo list shows one entry with that name) |
| SAFE-03 deletions listed, never pre-ticked for more than 50 | D9 | `FixesTests.Delete_MoreThan50_NoneTicked` (M3.1) |
| SAFE-04 one failing element is skipped, logged as Error, the rest finish; no failure dialogs mid-batch | D4; `IFailuresPreprocessor` deletes warnings (logged) and rolls back that row's Transaction on an error (logged with Revit's message) | Self-test `fix-batch` line: one planted stale row (its old value changed before the preview) must come back Skipped — that row, by element — while the other 45 apply in the same group (M3.2 order) |
| SAFE-05 linked models read-only | `FixCandidates` only reads the scanned host document; a candidate whose document `IsLinked` or differs from the scanned key is Skipped "in a linked model" | Gate step 1 refusal checks; `FixesTests.Blocked_IsSkippedWithReason` |
| SAFE-06 no network | Preview page embedded in the DLL like the dashboard, loaded with `NavigateToString`; no CDN | Hand-in grep: `preview.html` contains no `http` |
| SAFE-07 isolation untouched | M3 does not change `IsolationView` | Hand-in file list |
| WS-01 (postponed) | `PreflightProblem` still names the owner; such a row is Skipped with that reason | Unit-tested decision only; no gate step until worksharing resumes |

## Contracts

These are the signatures the orders implement. Agents may add private helpers; they may not rename these.

### `src/ModelGuard/Models/Fixes.cs` (M3.1, Revit-free)

```csharp
namespace ModelGuard.Models;

public enum ChangeKind { SetParameter, Delete }

/// <summary>Revit facts about one finding, gathered by Services/FixCandidates. Never read from the page.</summary>
public sealed record FixCandidate(
    ModelIssue Issue,
    long TargetId,              // the element, or its type for a type parameter
    string TargetName,
    long ParameterId,           // exact parameter (built-in id or parameter element id), 0 when missing
    string StorageType,         // "String", "Integer", "Double", ...
    int AffectedCount,          // 1 for an instance parameter, instances of the type for a type parameter
    string? BlockedReason);     // why it cannot be changed (read-only, group, linked, owner, missing), or null

public sealed record ProposedChange(
    int Row, long ElementId, string ElementUniqueId, string ElementName, string Category,
    long TargetId, string TargetName, bool IsTypeParameter, int AffectedCount,
    string Parameter, long ParameterId, string OldValue, string NewValue,
    FixLevel Level,             // Auto: value fixed; Suggested: the user may edit it
    string Reason, bool Selected = true, ChangeKind Kind = ChangeKind.SetParameter);

public sealed record SkippedChange(long ElementId, string ElementName, string Reason);

public sealed record BatchPlan(string CheckId, string CheckName,
    IReadOnlyList<ProposedChange> Changes, IReadOnlyList<SkippedChange> Skipped)
{
    /// <summary>"ModelGuard: CL-02 (45 changes)"; "(1 change)" for one.</summary>
    public string UndoName(int applied);
    /// <summary>The ticked rows. Rows with an empty NewValue are never ticked.</summary>
    public IReadOnlyList<ProposedChange> Ticked { get; }
}

/// <summary>Settings a provider needs that are not on the issue. FireRating is the scan's own
/// DoorFireRatingSettings, so FR-01 refuses exactly the values the rule counts as not rated (IsRated).</summary>
public sealed record FixSettings(string MmiTarget, DoorFireRatingSettings FireRating);

public interface IFixProvider
{
    string CheckId { get; }
    /// <summary>Proposes, never writes. One row per target and parameter (D6); blocked candidates become Skipped.</summary>
    BatchPlan Plan(IReadOnlyList<FixCandidate> candidates, FixSettings settings);
    /// <summary>Why this value cannot be written for this row, or null. Used again by ApprovalGate on Apply.</summary>
    string? ValueProblem(ProposedChange change, FixCandidate candidate, string newValue);
}

/// <summary>The providers built in M3: CL-02, MM-01, FR-01. Null for any other check (no Fix button).</summary>
public static class FixProviders { public static IFixProvider? For(string checkId); }

public enum RowOutcome { Applied, Skipped, Error }
public sealed record BatchRowResult(int Row, long ElementId, string ElementName, RowOutcome Outcome, string Message);
public sealed record BatchResult(string CheckId, string UndoName, IReadOnlyList<BatchRowResult> Rows, bool RolledBack)
{
    public int Applied { get; }
    /// <summary>"45 changes applied · Ctrl+Z undoes all", or "43 changes applied, 2 skipped · Ctrl+Z undoes all",
    /// or "Nothing was changed: …" when Applied is 0.</summary>
    public string Banner { get; }
}
```

`ValueProblem` reuses `FixDecision.InputProblem` for the issue's rules. `FixDecision` lives in `Services/` but has no
Revit types; M3.1 may call it (it is already compiled into the test project). `DoorFireRatingRule` does not copy its
not-rated values into `ModelIssue.EmptyValues`, so `InputProblem` alone would let "NR" through: the FR-01 provider
also refuses any value for which `settings.FireRating.IsRated(value)` is false (review M3-001). It checks **the value
as it will be stored and read back**, not the typed text: for an `Integer` candidate the text is parsed and
re-formatted first, the same normalisation `FixDecision.InputProblem` uses for allowed values, so "000" is checked as
"0" and refused with the default not-rated list (review M3-004).

```csharp
/// <summary>An approved plan bound to the document and scan it was previewed on. Only ApprovalGate creates one.</summary>
public sealed record ApprovedBatch(BatchPlan Plan, string DocKey, int ScanId);
```

`ApprovedBatch` lives in `Fixes.cs` (M3.1) so the executor can take it without referencing `ModelGuard2`; its
constructor is public (records), so the guarantee "only ApprovalGate creates one" is kept by review: O greps for
`new ApprovedBatch(` at the M3.2 hand-in and at the gate — it may appear only in `ApprovalGate.cs` and tests.

### `src/ModelGuard/Models/ScanDelta.cs` (M3.1, Revit-free)

```csharp
public sealed record CheckDelta(string CheckId, int FailingBefore, int FailingAfter)
{ public int Change => FailingAfter - FailingBefore; }

public sealed record ScanDeltaResult(IReadOnlyList<CheckDelta> Checks, int? ScoreBefore, int? ScoreAfter);

public static class ScanDelta
{
    /// <summary>One row per check in either list, in catalogue order; a check missing on one side counts 0 failing there.
    /// Checks with no change are left out.</summary>
    public static ScanDeltaResult Compare(IReadOnlyList<CheckTally> before, IReadOnlyList<CheckTally> after,
        int? scoreBefore, int? scoreAfter);
}
```

### `src/ModelGuard2/Dashboard/ApprovalGate.cs` + `PreviewMessages.cs` (M3.3b, Revit-free; O's contract)

```csharp
namespace ModelGuard2.Dashboard;

public sealed record RowChoice(int Row, string Value);

/// <summary>A message from preview.html: {"cmd":"apply","plan":"<token>","rows":[{"row":0,"value":"..."}]},
/// {"cmd":"cancel","plan":"<token>"} or {"cmd":"ready"}. Wrong types or unknown fields give safe defaults, like PageRequest.</summary>
public sealed record PreviewRequest(string Command, string Plan, IReadOnlyList<RowChoice> Rows, bool Malformed)
{ public static PreviewRequest Parse(string json); }

public sealed record Approval(bool Ok, string Problem, ApprovedBatch? Approved);

/// <summary>Holds the plans C# has shown and decides whether an Apply may proceed. One instance per host.</summary>
public sealed class ApprovalGate
{
    /// <summary>Stores the plan and returns a fresh single-use token (32 hex characters).</summary>
    public string Open(BatchPlan plan, IReadOnlyList<FixCandidate> candidates, IFixProvider provider, string docKey, int scanId);
    /// <summary>Refuses the whole submission unless: the request is an "apply" for this token and not Malformed
    /// (a row entry with wrong types makes it Malformed instead of being silently dropped); the token is open; docKey and scanId match; every row exists in
    /// the plan, once; at least one row; an Auto row's value equals the plan's value exactly; a Suggested row's value
    /// passes provider.ValueProblem; no value is empty. On success the token is used up and Approved holds only the
    /// submitted rows, with the submitted values, Selected = true, bound to the token's docKey and scanId.</summary>
    /// A refused submission leaves the token open, so the user can correct a value and Apply again.
    public Approval Approve(string token, string docKey, int scanId, PreviewRequest request);
    public void Close(string token);     // Cancel or window closed
    public void CloseAll();              // a new scan, a document switch
}

/// <summary>The JSON preview.html renders. Built from the plan and its token; values go to the page as JSON strings.</summary>
public static class PreviewData { public static string Build(BatchPlan plan, string token); }
```

### `src/ModelGuard/Services/BatchExecutor.cs` (M3.2, Revit-side)

```csharp
public static class BatchExecutor
{
    /// <summary>The only code that writes a fix batch. Call only with ApprovalGate's approved plan, inside Revit's API
    /// context. Refuses to start unless ElementSelector.DocumentKey(doc) == approved.DocKey; re-checks every row
    /// against the model (D3b) before writing it.</summary>
    /// <param name="readBackThenRollBack">Self-test only (D11). When set, it is called with the document after the
    /// last row, inside the group, so the caller can read values back; then the group is rolled back instead of
    /// assimilated, and BatchResult.RolledBack is true.</param>
    public static BatchResult Execute(Document doc, ApprovedBatch approved, Action<Document>? readBackThenRollBack = null);
}
```

**Document binding (review M3-002).** The document key alone is weak (an unsaved model is keyed by title; a copy of a
model keeps its UniqueIds). So the binding is two-fold: (1) `ApprovedBatch.DocKey` must equal the executor's document
key, and (2) because of D1 the host takes the `Document` object **once** at the start of the dispatcher call, passes
that same instance to `FixCandidates.Read` and to `BatchExecutor.Execute`, and checks before Execute that it is still
`IsValidObject` and is `app.ActiveUIDocument.Document`. No other document can become active while the modal preview is
open, so the instance read is the instance written.

`Services/FixCandidates.cs` (M3.2): `IReadOnlyList<FixCandidate> Read(Document doc, IReadOnlyList<ModelIssue> issues)`,
using `ParameterReader.Find` and `ParameterFixer.PreflightProblem` (D12).

## Message flow

```
pane page ──{"cmd":"fix-batch","scan":7,"check":"CL-02","keys":[…]}──▶ DashboardHost (UI thread)
   checks scan id + document key (as isolate does), queues on RevitDispatcher
RevitDispatcher call (API context, one call from here to the end):
   FixCandidates.Read → FixProviders.For(check).Plan → ApprovalGate.Open → token
   PreviewWindow.ShowDialog(PreviewData.Build(plan, token))          ← modal: Revit is blocked
      preview page ──{"cmd":"apply","plan":token,"rows":[…]}──▶ PreviewWindow
      ApprovalGate.Approve(...) → refused: message in the dialog, stays open
                                → approved: dialog closes with the approved plan
   BatchExecutor.Execute(doc, approved) → BatchResult
   RunScan → ScanDelta.Compare(before, after) → page gets {"type":"batch", banner, delta, rows with Error/Skipped}
```

`PageRequest` gains a `Check` field (`"check"`). The pane page never sends `apply`; the host ignores one if it does.

## Tasks (one work order each; routing from the orchestration file)

### M3.1 + M3.4a: Fix contracts, three providers, scan delta — Tier X, group A, Revit-free

Files: create `Models/Fixes.cs`, `Models/ScanDelta.cs`, `tests/.../FixesTests.cs`, `tests/.../ScanDeltaTests.cs`;
modify `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` (two `<Compile Include … Link>` lines).

Tests to write first (names fixed; the order adds the exact inputs):

- `FixesTests.Cl02_Repair_IsAutoRow`: TFM `=360,001 -DR005` with a Repair suggestion → one Auto row, new `=360.001-DR005`.
- `FixesTests.Cl02_FromParts_IsSuggestedRow`, `Cl02_NoSuggestion_IsSkippedWithDiagnosis`.
- `FixesTests.Prd_47Rows_2Unticked_45Ticked`: 47 candidates, rows 3 and 40 set `Selected = false` → `Ticked.Count == 45`, `UndoName(45) == "ModelGuard: CL-02 (45 changes)"`.
- `FixesTests.UndoName_One_IsSingular`.
- `FixesTests.TypeParameter_TwoFindingsSameType_OneRow` and `TypeParameter_DifferentValues_Skipped` (D6).
- `FixesTests.Blocked_IsSkippedWithReason` (read-only, group, linked, owner).
- `FixesTests.Mm01_TargetSet_ProposesTarget`, `Mm01_NoTarget_EmptyAndUnticked`, `Mm01_ValueNotAllowed_ProblemNamed`.
- `FixesTests.Fr01_ProposesNothing_Unticked`; `Fr01_NotRatedValue_ProblemNamed` uses the default
  `DoorFireRatingSettings` ("NR", "nr ", "Ingen" refused) **and** one with a custom not-rated value ("ikke klassifisert"),
  with an issue built the way `DoorFireRatingRule` builds it (empty `EmptyValues`). `Fr01_IntegerParameter_StoredZero_Refused`:
  an `Integer` candidate, default settings, input "000" → refused (it would be stored and read back as "0").
- `FixesTests.EmptyNewValue_NeverTicked` (D8).
- `FixesTests.Delete_MoreThan50_NoneTicked`, `Delete_50_AllTicked` (D9).
- `FixesTests.Banner_AllApplied`, `Banner_SomeSkipped`, `Banner_NoneApplied`.
- `FixesTests.Providers_OnlyThree`: `For("CL-02"|"MM-01"|"FR-01")` not null; `For("CL-03")` null.
- `ScanDeltaTests.Compare_FailingDropped`, `Compare_CheckOnlyAfter`, `Compare_UnchangedLeftOut`, `Compare_ScoreNull`.

### M3.3a: Preview page — Tier S, group A, page only

Files: create `src/ModelGuard2/Web/preview.html`; modify
`src/ModelGuard2/ModelGuard2.csproj` (embed `preview.html` like `dashboard.html`).

- Same tokens, fonts and buttons as `dashboard.html` (copy, don't link: one file, no build step, no CDN).
- Header "Preview · <check> <name>"; a table: tick, element (name + ID), scope ("Instance" / "Type · affects N"),
  old value, new value (a text field only on Suggested rows), reason. "Set all" field above the table when any row is
  Suggested. A row with an empty value cannot be ticked. Skipped rows below, greyed, with their reason.
- Footer: "One Ctrl+Z undoes all <n>", `Cancel`, `Apply <n>` (n = ticked; disabled at 0). Apply posts
  `{"cmd":"apply","plan":<token from the data>,"rows":[{"row":i,"value":v}…]}` with only ticked rows; Cancel and Esc
  post `cancel`. A `{"type":"refused","problem":…}` message shows the problem above the footer and re-enables Apply.
- **Every model value is set with `textContent` or `value`, never `innerHTML`** (a parameter value can contain
  `<script>`). Lists over 1,000 rows render in pages of 500 (PERF-03).
- Without Revit (no `window.chrome.webview`) it renders a sample built in its own script (47 rows: 45 Auto, 2
  Suggested, 3 skipped, one HTML-looking value) and exposes `window.mgReceive`, so it is checked in the browser pane.

### M3.3b: Approval gate — Tier X builds O's contract above, group A2, depends on M3.1, Revit-free

Files: create `Dashboard/ApprovalGate.cs`, `Dashboard/PreviewMessages.cs` (`PreviewRequest`, `RowChoice`, `Approval`,
`PreviewData`), `tests/.../ApprovalGateTests.cs`; modify `Dashboard/PageRequest.cs` (add `Check`),
`tests/.../PageRequestTests.cs`, `Dashboard/DashboardData.cs` (`CheckRow` gains `bool Fixable`, serialised as
`"fixable"`, true when `FixProviders.For(id) != null` and `Open > 0` — review M3-003), `tests/.../DashboardDataTests.cs`,
the test `.csproj`.

Tests to write first:

- `ApprovalGateTests.Approve_ValidSubmission_ReturnsOnlySubmittedRows`.
- `…UnknownToken_Refused`, `…TokenUsedTwice_SecondRefused`, `…ClosedToken_Refused`, `…CloseAll_RefusesEveryToken`.
- `…OtherDocument_Refused`, `…OtherScan_Refused`.
- `…RowNotInPlan_RefusesWhole`, `…DuplicateRow_RefusesWhole`, `…NoRows_Refused`, `…NegativeRow_Refused`.
- `…AutoRowValueChanged_Refused`, `…SuggestedRowInvalidValue_RefusedNamingRow`, `…EmptyValue_Refused`.
- `…SkippedElementSubmitted_Refused` (an element from `Skipped` is not a row).
- `…TokensAreUniqueAnd32Hex` (1,000 tokens, no repeat).
- `PreviewRequestTests.Parse_WrongTypes_SafeDefaults`, `Parse_RowsNotArray_Empty`, `Parse_NotObject_Throws`.
- `PreviewDataTests.Build_ValuesAreJsonEscaped` (a value `</script><b>` round-trips as text).
- `PageRequestTests.Parse_Check`.
- `…Approved_CarriesDocKeyAndScan` (the `ApprovedBatch` names the token's document and scan).
- `DashboardDataTests.CheckRow_FixableOnlyForProvidersWithOpenFindings` (CL-02 open → true; CL-02 with 0 open → false;
  CL-03 open → false).

### M3.2: Batch executor, candidates, preview window, host wiring — Tier S+, group A3, depends on M3.1 + M3.3b, Revit-side

Files: create `src/ModelGuard/Services/BatchExecutor.cs`, `src/ModelGuard/Services/FixCandidates.cs`,
`src/ModelGuard2/UI/PreviewWindow.xaml(.cs)`; modify `src/ModelGuard/Services/ParameterFixer.cs` (D12 split only),
`src/ModelGuard2/UI/DashboardHost.cs` (`fix-batch` handler, `ApprovalGate` instance, `CloseAll` on scan and document
switch, `batch` message after the rescan), `src/ModelGuard2/Commands/SelfTestCommand.cs` and
`src/ModelGuard2/Dashboard/SelfTestReport.cs` (+ its test) for the two fix-batch lines; create
`src/ModelGuard2/Dashboard/BatchMessage.cs` (Revit-free builder of the pane's `batch` message) with its tests.

The host captures the scan ID, document key, settings and tallies of the request **before** queuing, and the
dispatcher call refuses at its start if that scan is no longer the current one — a queued scan can run before a queued
fix, and a token must never be opened for issues from an older scan (review M3-006).

Executor, per row, in this order — any failure skips that row with the reason and the loop continues:

1. `Kind == Delete` → Error "deletions arrive in M4".
2. Element by ID exists and its `UniqueId` equals the row's → else Skipped "no longer the scanned element".
3. Target (element or its type) has a parameter whose `Id.Value == ParameterId` → else Skipped "parameter changed".
4. Not read-only; `PreflightProblem` is null (read-only model, group, workshared status) → else Skipped with it.
5. Current display value equals `OldValue` → else Skipped "changed since the preview (was …, now …)".
6. Parse the value as `ParameterFixer` does (string / integer / Yes-No / double in project units); parse failure → Error.
7. `new Transaction(doc, "ModelGuard: <check> row <n>")`, failure options with the preprocessor, `Start`, `Set`,
   `Commit`. Not committed or `Set` false → Error with Revit's message. Exception → roll back that row, Error.

Before the loop: `doc.IsReadOnly`, `doc.IsLinked` or document key ≠ the scanned key → nothing starts, the result says
why. After the loop: Applied > 0 → `SetName(UndoName(Applied))`, `Assimilate` (or the read-back callback, then `RollBack`, when `readBackThenRollBack` is set);
Applied = 0 → `RollBack`. If the group itself fails — an exception outside a row, or `Assimilate` not returning
`Committed` — the group is rolled back and **every** row reported Applied becomes Error ("undone because the batch
failed: …"), so `Applied` is 0 and the banner says nothing was changed (review M3-005). The self-test's intentional
rollback keeps its provisional Applied rows and sets `RolledBack`. A preprocessor never resolves an error by deleting or ungrouping: it only deletes
warnings and returns `ProceedWithRollBack` for errors.

`PreviewWindow`: owned by Revit's main window, `ShowDialog`, its own WebView2 using the same user-data folder,
`NavigateToString(preview.html)`, DevTools and context menus off like the pane. It holds the token, parses messages
with `PreviewRequest.Parse`, calls `ApprovalGate.Approve`, and closes with the approved plan or null. Closing with the
window's X is Cancel.

Gate checklist (this order's part of the M3 gate, observable in Revit):

1. Self-test JSON has `fix-batch CL-02` Pass: 48 planned rows, 2 unticked, 1 planted stale row, 46 submitted, 45
   applied, the stale row Skipped and unchanged, 45/45 read back, 2/2 unticked unchanged, 45/45 restored, rolled back.
   And `fix-batch-size CL-02` Pass: every ticked CL-02 row submitted and applied, rolled back, ≤ 60 s (D4's cost). The
   M3.2 order has the exact records, Pass rules and the full ten-line checklist; it is authoritative for detail.
2. Pane → CL-02 → Fix → preview lists the rows; untick 2 → `Apply 45` → banner `45 changes applied · Ctrl+Z undoes all`.
3. Undo drop-down: the top entry is exactly `ModelGuard: CL-02 (45 changes)`, one entry.
4. Ctrl+Z once → rescan shows the 45 findings back; the 2 unticked elements were never changed (values read).
5. Fix → Cancel, and Fix → window X: no new undo entry, no banner.
6. MM-01 Fix with a value not in the allowed list typed in a row → Apply refused with the row named; nothing written.

### M3.4b: Rescan banner, delta and History entry — Tier S, group A3, depends on M3.2

Files: modify `src/ModelGuard2/Web/dashboard.html` only (the host already sends `batch` from M3.2).

- A "Fix <n>…" button on a check row when the row's `fixable` is true (from M3.3b); it posts
  `fix-batch` with the row's keys and check ID.
- On `{"type":"batch"}`: banner like the stale banner, text = `banner` from C#; per-check delta on the check row
  ("−45") and on the score ("76 → 82"); Error and Skipped rows listed under the banner with their reasons.
- History tab: one entry per batch this session (time, undo name, applied, skipped, errors). The CSV change log is
  M4.3.
- The page's message handler is exposed as `window.mgReceive`, so `data` and `batch` messages are fed in the browser pane without Revit.

### M3 gate — G runs, O reads

Self-test (fix-batch line) + the M3.2 checklist on the ClientModel **local copy, never saved** (Undo list and the close
prompt are the checks; see memory `revit-computer-use-pitfalls`). O reads `ApprovalGate.cs` and `BatchExecutor.cs` in
full, runs `security-review` on the page → C# boundary, `code-review` high, two rounds. No workshared or
borrowed-element step (postponed).

## Order of work

```
M3.0 this plan ── Codex review ── fixes ── orders written
        ├─ M3.1+M3.4a (X) ──┬─ M3.3b (X) ── M3.2 (S+) ── M3.4b (S) ── gate
        └─ M3.3a (S) ───────┘                    ▲ needs preview.html embedded
```

M3.1 and M3.3a run in parallel (no shared files). M3.3b needs `Fixes.cs` merged. M3.2 needs M3.3b and M3.3a merged.

## Review Focus

1. **A forged or stale Apply.** A message with a made-up token, a token from a closed dialog, a token used once already,
   another document or scan, a row number not in the plan, an Auto value changed, or an element from the Skipped list:
   each is refused as a whole and nothing is written. Tests: `ApprovalGateTests.*`.
2. **The model changes between preview and write.** D1 makes this impossible during the dialog; D3b still checks every
   row (UniqueId, parameter ID, old value) and skips a changed one. Gate step 4 plus the self-test read-back.
3. **One bad row in 45.** With one Transaction per row (D4) a row that Revit refuses — at `Set` or at `Commit` — is
   Error and the other 44 are applied in the same undo step. The reviewer should challenge D4's cost: 2,718 commits on
   ClientModel. If the gate measures it over ~60 s, the fallback is batches of 500 rows per Transaction with a per-row retry
   only for a batch that fails at commit.
4. **A type parameter written twice or silently for many elements.** D6 rows and `TypeParameter_*` tests.
5. **A parameter value that is HTML.** Values are JSON-escaped in C# (`PreviewData_Build_ValuesAreJsonEscaped`) and set
   with `textContent` in the page (M3.3a rule, checked at hand-in by grep for `innerHTML` on value fields).
6. **A modal WebView2 inside Revit's API context.** WebView2 needs the UI thread's message pump; `ShowDialog` provides
   one, and the pane already runs WebView2 on that thread. Risk: WebView2 initialisation awaiting inside the nested
   pump. M3.2 proves it first (a throwaway "open the preview with sample data" step before the executor); if it fails,
   the fallback is a WPF `DataGrid` preview in the same modal window — same token and same `ApprovalGate`.

## Decided after review (Gustav, 27 Oct)

- FR-01 stays in M3 with no proposed value: the user types the rating per row or uses "Set all" (D7). Format repair
  follows in M4.1 once the fire class format (Y6) is chosen.
- ❓ Still open: D4's per-row transactions are measured at the gate and changed only if slow (Review Focus 3).
