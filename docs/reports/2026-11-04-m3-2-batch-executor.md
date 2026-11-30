# Change report: The batch executor, the candidates, the preview window and the host wiring

**Date:** 2026-11-04 · **Branch:** `agent/M3.2` @ `7f29f71` · **Built by:** S (Minimax M3.1 Flash)

One report per big change (the definition is in `AGENTS.md`). Write it for a reviewer who has not seen the diff.

## 1. What this change does

ModelGuard 2.0's milestone 3 is the fix loop: the user clicks **Fix** on a check, sees every proposed change, unticks
what they do not want, and presses **Apply**. This change builds the half of that loop that touches the model.

It adds four pieces:

1. **`FixCandidates.Read`** — reads the Revit facts a fix provider needs (which element, which parameter, is it
   read-only, is it in a group, how many elements a type row reaches), one candidate per finding, from the scanned
   host document only. A finding that cannot be changed safely comes back with the reason the user reads.
2. **`BatchExecutor.Execute`** — the only code in ModelGuard that writes a fix batch. One `TransactionGroup` for the
   whole batch (so it is one undo step), one `Transaction` per row inside it (so a row Revit refuses only skips that
   row). Every row is re-checked against the model immediately before it is written.
3. **`PreviewWindow`** — the modal page that shows the plan and collects the user's answer. It is a WPF window with
   one WebView2, owned by Revit's main window, opened with `ShowDialog` from inside the Revit API call.
4. **`DashboardHost.FixBatch`** — the wiring: read the facts, build the plan, open a token, show the preview, write
   what was approved, rescan, and tell the page what changed.

Plus the self-test, which applies a real batch and rolls it back, so the loop is measured rather than assumed.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard/Services/BatchExecutor.cs` (new), `src/ModelGuard/Services/FixCandidates.cs` (new), `src/ModelGuard/Services/ParameterFixer.cs`, `src/ModelGuard2/UI/PreviewWindow.xaml` + `.xaml.cs` (new), `src/ModelGuard2/UI/DashboardHost.cs`, `src/ModelGuard2/Commands/SelfTestCommand.cs`, `src/ModelGuard2/Dashboard/BatchMessage.cs` (new), `src/ModelGuard2/Dashboard/SelfTestReport.cs` |
| Tests (`tests/`) | yes | `tests/ModelGuard.Tests/BatchMessageTests.cs` (new), `tests/ModelGuard.Tests/SelfTestReportTests.cs`, `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` |
| Docs / plans / orders | yes | `docs/agent-orders/M3.2.report.md` (new), `docs/reports/2026-11-04-m3-2-batch-executor.md` (new) |
| Safety path (preview, token, batch, transactions) | **yes** | `BatchExecutor.cs` — the group, the per-row transactions, the failure preprocessor and the group-failure path; `FixCandidates.cs` — the facts, including the linked-model block; `ParameterFixer.cs` — the shared preflight; `PreviewWindow.xaml.cs` — the modal window; `DashboardHost.cs` — the gate, the token and the snapshot |
| Build, release, settings format | no | `src/ModelGuard2/ModelGuard2.csproj` needed **no** change: the XAML page is picked up by the default WPF globbing and `Services/**` is already compiled in. (The build proves both: `InitializeComponent` would not resolve otherwise.) |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `src/ModelGuard/Services/BatchExecutor.cs` | New. One `TransactionGroup`; per row a delete check, an element-identity check, a parameter-identity check, the read-only preflight, an old-value check, the parse, and the write in its own `Transaction` with a failures preprocessor. After the loop: assimilate (renamed with the applied count), or roll back (nothing applied, or the self-test's callback). | The order's contract: the only code that writes a batch, re-checking every row against the model right before writing it (D3). |
| `src/ModelGuard/Services/FixCandidates.cs` | New. One candidate per issue; blocked findings carry the reason. | The facts must come from the model, never from the page. |
| `src/ModelGuard/Services/ParameterFixer.cs` | `Preflight` split: the checks moved into `internal static string? PreflightProblem(...)`, and `Preflight` is now `if (PreflightProblem(...) is { } problem) throw new FixException(problem);`. `Parse` made `internal`. Every message is word for word the same. | D12: one preflight, shared by the single fix and the batch, so 1.0's behaviour cannot drift. |
| `src/ModelGuard2/UI/PreviewWindow.xaml` / `.xaml.cs` | New. A 900 × 600 resizable modal WPF window holding one WebView2; the embedded `preview.html`; `ready` → the plan, `apply` → the gate, `cancel` → close the token, `refused` → the reason and the window stays open. | The preview is modal to Revit (D1): while it is open the user cannot change the model, so the model that was previewed is the model that is written. |
| `src/ModelGuard2/UI/DashboardHost.cs` | One `ApprovalGate`; `CloseAll()` on a new scan and on a document switch; the `fix-batch` case; `FixBatch` with its snapshot, the queued-scan check, the document binding, the plan, the token, the preview, the write, the rescan, the delta and the `batch` message. | The host is the only place that knows both the page and Revit. |
| `src/ModelGuard2/Dashboard/BatchMessage.cs` | New. The `batch` message: banner, undo name, counts, the rows that did not go through, and the delta. | The pane needs to say what happened (M3.4b renders it). |
| `src/ModelGuard2/Dashboard/SelfTestReport.cs` | Two new records as the last positional parameters (default null), the two new PASS/FAIL lines, and the two records in the JSON. | D11: the self-test measures the fix loop. |
| `src/ModelGuard2/Commands/SelfTestCommand.cs` | The two measurements: `MeasureFixBatch` (48 rows, two unticked, one made stale, through the real gate, rolled back) and `MeasureBatchTiming` (every ticked row, through the real gate, rolled back). | The gate needs evidence that a real batch behaves. |
| `tests/ModelGuard.Tests/BatchMessageTests.cs` | New: 6 tests. | The message shape is a contract with the pane. |
| `tests/ModelGuard.Tests/SelfTestReportTests.cs` | 16 new tests; `Json_HasShape`'s property count changed from 11 to 13 because the JSON now carries the two records. | The PASS/FAIL rules are pure logic, so they are unit-tested. |
| `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` | One added `Compile` line for `BatchMessage.cs`. | The test project compiles the Revit-free sources directly. |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | The executor decides "is this a type parameter" from the **target** (`target is ElementType`), not from the row's flag. | Using `row.IsTypeParameter` (which M3.1 takes from the issue). | The group rule behaves differently for a type parameter, and what matters is *what is written*. `ParameterFixer.Prepare` means the same thing by `lookup.IsTypeParameter`, so the batch and a single fix now apply the same rule. One line to change. |
| 2 | A read-only parameter's reason is the order's short `"read-only"`, not 1.0's `"'TFM' is read-only (it may be calculated by Revit)."`. | The longer 1.0 wording. | The batch's wording is terser than 1.0's. One line in each of the two files if the reviewer wants the fuller text. |
| 3 | `BatchResult.UndoName` is **empty** when nothing was applied. | `UndoName(0)`. | There is no undo entry in that case, so the page is not given a name to look for in the Undo list. The group's own name is unaffected. |
| 4 | The report's JSON carries the two new records (13 properties, not 11). | Leaving them out of the JSON; only the PASS/FAIL lines would show them. | The gate reads the JSON, and the raw numbers are worth having there. The existing `Json_HasShape` assertion was changed accordingly. |
| 5 | The three pre-checks (read-only, linked, document key) refuse the **whole batch** before a transaction, with the reason on every row. | Refusing row by row inside the group. | The order says the batch is refused before anything starts. No transaction is opened, so nothing can be half-written. |
| 6 | The failures preprocessor takes its options from the transaction (`transaction.GetFailureHandlingOptions()`), because `FailureHandlingOptions` has no public constructor in Revit 2025. | `new FailureHandlingOptions()` (does not compile). | This is also Revit's own documented pattern. |
| 7 | `FixCandidates.Read` finds the target from where the parameter really is (`lookup.IsTypeParameter`), while the preview's scope label comes from the issue (M3.1's `Fixes.cs`, which this order may not change). | - | If a rule and `ParameterReader` ever disagree about where a parameter lives, the preview's scope label would be wrong. Noted, not fixed here. |
| 8 | The self-test's `MeasureFixBatch` plants the stale row by changing its `OldValue` in the plan it opens, so the executor skips it at step 5. | Changing the model's value after the preview. | The row is skipped for the reason the order wants ("changed since the preview") without touching the model. |
| 9 | `FixCandidates.Read` counts the instances of a type once per type id, in a dictionary for that call. | Counting per issue (2,718 times for CL-02). | The order says to count once per type id, because CL-02 can have 2,718 findings. |

Decisions 2, 5, 6 and 8 follow the order's wording. Decisions 1, 3, 4, 7 and 9 are mine.

## 5. Verification

```
cmd /d /c "dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false --no-incremental && dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false"
C:\Users\<you>\BIM Guard\src\ModelGuard\UI\ModelGuardWindow.xaml.cs(423,19): warning CS8602: Dereference of a possibly null reference. [C:\Users\<you>\BIM Guard\src\ModelGuard\ModelGuard.csproj]
  ModelGuard -> C:\Users\<you>\BIM Guard\src\ModelGuard\bin\Release\net8.0-windows\ModelGuard.dll
  ModelGuard.Tests -> C:\Users\<you>\BIM Guard\tests\ModelGuard.Tests\bin\Release\net8.0\ModelGuard.Tests.dll
  ModelGuard2 -> C:\Users\<you>\BIM Guard\src\ModelGuard2\bin\Release\net8.0-windows\ModelGuard2.dll
Build succeeded.
    1 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   659, Skipped:     0, Total:   659, Duration: 801 ms - ModelGuard.Tests.dll (net8.0)
```

```
git diff --name-only mg2/m3-fix...HEAD
src/ModelGuard/Services/BatchExecutor.cs
src/ModelGuard/Services/FixCandidates.cs
src/ModelGuard/Services/ParameterFixer.cs
src/ModelGuard2/Commands/SelfTestCommand.cs
src/ModelGuard2/Dashboard/BatchMessage.cs
src/ModelGuard2/Dashboard/SelfTestReport.cs
src/ModelGuard2/UI/DashboardHost.cs
src/ModelGuard2/UI/PreviewWindow.xaml
src/ModelGuard2/UI/PreviewWindow.xaml.cs
tests/ModelGuard.Tests/BatchMessageTests.cs
tests/ModelGuard.Tests/ModelGuard.Tests.csproj
tests/ModelGuard.Tests/SelfTestReportTests.cs
docs/agent-orders/M3.2.report.md
docs/reports/2026-11-04-m3-2-batch-executor.md

git rev-list --count mg2/m3-fix..HEAD
1
```

```
git grep -n "new ApprovedBatch(" -- src
src/ModelGuard2/Dashboard/ApprovalGate.cs:85:        return new Approval(true, "", new ApprovedBatch(held.Plan with { Changes = approved }, docKey, scanId));

git grep -n "IntegerValue" -- src
(no output)

git grep -nE "new TransactionGroup" -- src
src/ModelGuard/Services/BatchExecutor.cs:42:        using var group = new TransactionGroup(doc, approved.Plan.UndoName(rows.Count));
```

- Build: `0 Error(s)`, warnings: 1, and it is the old one the handoff names (`CS8602` in
  `src/ModelGuard/UI/ModelGuardWindow.xaml.cs`). No new warning.
- Tests: 637 → 659, all passing. One existing assertion changed (the JSON property count 11 → 13), no test skipped
  or deleted.
- In Revit: **not run** — there is no Revit step in this order. The gate checklist is in
  `docs/agent-orders/M3.2.report.md` section 5, with the method and the line for every step.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| A modal WebView2 cannot start inside Revit's API context (review focus 6). | `PreviewWindow.Show` → `ShowDialog` → `StartBrowser` | The window shows "ModelGuard could not start the preview (WebView2): …" instead of the page | The page is created on `Loaded` and `ShowDialog` runs a nested dispatcher pump, so the await can finish on Revit's main thread. If it still fails, the fallback (a WPF `DataGrid`, same token, same gate) is the orchestrator's decision — **not built here**. |
| A group failure is reported as applied changes. | `BatchExecutor.Execute` | The banner says "45 changes applied" when nothing was written | Every failure path sets `groupProblem`, rolls the group back, rewrites the applied rows as Error and sets `applied = 0`. The reviewer should read `BatchExecutor.cs:81-87` and `:198-217`. |
| A token is opened for an older scan (review M3-006). | `DashboardHost.FixBatch` | A batch fixes elements that are no longer in the list | The snapshot is taken before the work is queued, and the first statement inside the Revit call compares `_scanId` and `_scannedDocKey` with it (`DashboardHost.cs:474`). A new scan also closes every token. |
| One transaction per row is too slow for 2,718 rows (review focus 3). | `BatchExecutor.ApplyRow` | The `fix-batch-size CL-02` line fails on the 60-second limit | The self-test measures exactly this (`SelfTestBatchTiming`). The plan's fallback is batches of 500 rows per transaction with a per-row retry only for a failing batch. |
| A row's value is not what the preview showed. | `BatchExecutor.ApplyRow` step 5 | A row applied over a value the user never saw | The old value is compared with `ParameterReader.Display` immediately before the write; a mismatch skips the row with "changed since the preview (was '…', now '…')". The self-test plants exactly this case. |
| Revit posts a warning that becomes a dialog mid-batch (SAFE-04). | `RowFailures.PreprocessFailures` | A Revit failure dialog during a batch | The preprocessor deletes warnings and records them; an error is recorded and rolls back that row only. It never calls `ResolveFailure`, never deletes elements and never shows a dialog. |
| 1.0's single fix changes behaviour (D12). | `ParameterFixer.Preflight` | A different message or a different refusal in 1.0 | Only the control flow moved: the same checks and the same words. The 1.0 tests all still pass. |
| A value that looks like HTML reaches the page as markup. | `BatchMessage.Build` | Markup rendered in the pane | `System.Text.Json` escapes it, and the page sets values with `textContent`. Pinned by `Build_ValuesAreJsonEscaped`. |

## 7. What the reviewer must check

Specific and checkable. Each line names a file and a claim that can be falsified.

1. `src/ModelGuard/Services/BatchExecutor.cs`: it is the **only** code that opens a `TransactionGroup`. Check with
   `git grep -nE "new TransactionGroup" -- src` — one hit, in `BatchExecutor.cs`.
2. `src/ModelGuard/Services/BatchExecutor.cs`: the group is never left open on any path. Read `Execute` from the
   `using var group` to the end: the `try` covers `Start`, the loop and the end of the group; the `catch` sets the
   group problem; the failure block calls `TryRollBack`, which rolls back only when the group has started and not
   ended.
3. `src/ModelGuard/Services/BatchExecutor.cs`: a group failure never leaves a row reported as applied. Read
   `GroupFailureResults`: an applied row becomes Error "undone because the batch failed: …", a row never reached
   becomes Error "the batch stopped: …", and `applied = 0` follows the call.
4. `src/ModelGuard/Services/BatchExecutor.cs`: each row is re-checked against the model before it is written. Read
   `ApplyRow` and check the eight steps in order against the order's list.
5. `src/ModelGuard/Services/ParameterFixer.cs`: the messages 1.0 showed are word for word the same. Compare the
   strings in `PreflightProblem` with the ones in the previous `Preflight` (the order says no behaviour change).
6. `src/ModelGuard2/UI/DashboardHost.cs`: the queued-scan check is the **first** statement inside the Revit call, and
   the snapshot it compares against is taken before the work is queued. Read `FixBatch` from the snapshot to the
   `_revit.Run` callback.
7. `src/ModelGuard2/UI/DashboardHost.cs`: the document instance is read once and used for the candidates, the plan
   and the write, and it is checked again before the write (`doc.IsValidObject` and the active document).
8. `src/ModelGuard2/UI/PreviewWindow.xaml.cs`: the page can never write on its own. Read `Apply`: it asks the gate,
   and only the gate's approval sets `DialogResult = true`. A refusal posts `{"type":"refused"}` and the window stays
   open.
9. `src/ModelGuard2/UI/PreviewWindow.xaml.cs`: the window's X closes the token. Read `OnClosed`: it calls
   `_gate.Close(_token)` when the window was not already answered.
10. `src/ModelGuard2/Dashboard/SelfTestReport.cs`: the two new lines' PASS rules match the order's list exactly, and
    an existing report without the records has no extra line. Check `FixBatchLine`, `FixBatchTimingLine` and
    `NoFixBatch_NoLine`.
11. `src/ModelGuard2/Commands/SelfTestCommand.cs`: the two measurements roll back. Check that both call
    `BatchExecutor.Execute` with a read-back callback, and that the host never passes one.
12. `git diff --name-only mg2/m3-fix...HEAD` lists exactly the fourteen files above, and
    `git rev-list --count mg2/m3-fix..HEAD` prints `1`.
13. `src/ModelGuard2/ModelGuard2.csproj` is **not** in the file list: the order said it should need no change.

## 8. Not done, and follow-ups

- The pane's Fix button, the banner, the delta display and the History tab are order **M3.4b** (`dashboard.html`).
  The `batch` message is built here and sent to the page; nothing renders it yet.
- Deletions are refused as Error ("deletions arrive in M4"), not implemented (D9).
- The CSV change log is M4.3; rescanning only some checks is M5.3.
- `Fixes.cs`, `ApprovalGate.cs`, `PreviewMessages.cs` and `preview.html` are untouched, as the order requires.
- Worksharing is postponed; the ownership checks stay inside `PreflightProblem` and are exercised by no gate step.
- The fallback preview (a WPF `DataGrid` instead of the WebView2 page) is **not** built: the order says that is the
  orchestrator's decision if the modal WebView2 fails at the gate.

## 9. Evidence

- Commit(s): `<sha> Batch executor, fix candidates, modal preview window and the fix-batch self-test`
- Tests: 659 passing, up from 637 — 6 new `BatchMessageTests` and 16 new `SelfTestReportTests`. The executor, the
  candidates and the preview window are checked by the gate checklist instead, which is in
  `docs/agent-orders/M3.2.report.md` section 5.
- Related orders / reports: `docs/agent-orders/M3.2.md`, `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md`
  (D1–D6, D11, D12, "Safety rules, mapped to the design", "Contracts", "Message flow", "Review Focus"),
  `docs/agent-orders/M3.3b.md` and `docs/reports/2026-11-04-m3-3b-approval-gate.md` (the gate this one feeds),
  `docs/agent-orders/M3.3a.md` and `docs/reports/2026-11-04-m3-3a-preview-page.md` (the page this one shows).
