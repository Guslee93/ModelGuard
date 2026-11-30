# Change report: The approval gate

**Date:** 2026-11-04 · **Branch:** `agent/M3.3b` @ `f4eb271` · **Built by:** X (Minimax M3.1 Flash)

One report per big change (the definition is in `AGENTS.md`). Write it for a reviewer who has not seen the diff.

## 1. What this change does

ModelGuard 2.0's milestone 3 lets the user fix many elements in one go. The danger is not the writing — that is
order M3.2's job — but the moment between: a message from an HTML page in a WebView2 pane asking ModelGuard to
change a model. A page is not a trusted caller. If a page could say "apply" and be believed, then anything that can
speak to the pane could change a model.

This change puts a gate in between. When ModelGuard has built a plan of changes and is about to show it to the user,
it hands the preview page a **single-use token**: 128 random bits, 32 hex characters, issued by
`System.Security.Cryptography.RandomNumberGenerator`. The page sends the token back with its Apply. The gate then
checks, in a fixed order: that the message is an Apply for this token and is understood; that the token is still open;
that the document and the scan are the ones the plan was built for; that at least one row is ticked; that every row
number is a row of that plan and appears once; and that every value can actually be written. **Anything wrong refuses
the whole submission.** A refusal leaves the token open so the user can correct a value and press Apply again; a
success uses the token up and returns an `ApprovedBatch` holding only the rows the user sent, with their values.

Two smaller changes come with it, both needed by later orders: the pane's check rows now say whether a check can be
fixed at all (`fixable`), so order M3.4b knows where to show a Fix button; and a pane request can name the check it
is about, so the window knows which plan to build.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard2/Dashboard/ApprovalGate.cs` (new), `src/ModelGuard2/Dashboard/PreviewMessages.cs` (new), `src/ModelGuard2/Dashboard/PageRequest.cs`, `src/ModelGuard2/Dashboard/DashboardData.cs` |
| Tests (`tests/`) | yes | `tests/ModelGuard.Tests/ApprovalGateTests.cs` (new), `tests/ModelGuard.Tests/PreviewMessagesTests.cs` (new), `tests/ModelGuard.Tests/PageRequestTests.cs`, `tests/ModelGuard.Tests/DashboardDataTests.cs`, `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` |
| Docs / plans / orders | yes | `docs/agent-orders/M3.3b.report.md` (new), `docs/reports/2026-11-04-m3-3b-approval-gate.md` (new) |
| Safety path (preview, token, batch, transactions) | **yes** | `src/ModelGuard2/Dashboard/ApprovalGate.cs` — the token and the whole check; `src/ModelGuard2/Dashboard/PreviewMessages.cs` — the message the page sends. **No Revit code, no transaction and no batch writing is touched** (that is order M3.2) |
| Build, release, settings format | no | — |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `src/ModelGuard2/Dashboard/ApprovalGate.cs` | New. Holds the open plans, issues tokens, and decides whether an Apply may proceed. | The order says a message from a page must never be enough on its own (SAFE-01, plan decision D2). This is that gate. |
| `src/ModelGuard2/Dashboard/PreviewMessages.cs` | New. `RowChoice`, `PreviewRequest` (+ `Parse`), `Approval`, and `PreviewData.Build`. | What the page sends and what the page is shown, in one place, with no Revit types so it can be unit-tested. |
| `src/ModelGuard2/Dashboard/PageRequest.cs` | One new field `string Check` as the **last** parameter, read from `"check"` like `filter`. | The pane names the check a bulk fix is for, so the window knows which plan to build. `PageRequest` is only ever built by `Parse`, so no caller breaks. |
| `src/ModelGuard2/Dashboard/DashboardData.cs` | `CheckRow` gains `bool Fixable` as its **last** parameter; the value is `FixProviders.For(Id) != null && Open > 0`. | The pane's Fix button must appear only where a fix is possible. |
| `tests/ModelGuard.Tests/ApprovalGateTests.cs` | New: 26 tests. | The gate is safety-critical, so every rule and every refusal is pinned down by a test. |
| `tests/ModelGuard.Tests/PreviewMessagesTests.cs` | New: 12 tests. | The messages have to be read safely and have to match what the page expects. |
| `tests/ModelGuard.Tests/PageRequestTests.cs` | One new test `Parse_Check`. | The new field is read, and a missing or wrongly typed one still gets a safe default. |
| `tests/ModelGuard.Tests/DashboardDataTests.cs` | One new test `CheckRow_FixableOnlyForProvidersWithOpenFindings`; one existing `CheckRow` construction updated because the record gained a parameter. | The `fixable` rule, and the JSON name the page reads. |
| `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` | Two added `Compile` lines for `ApprovalGate.cs` and `PreviewMessages.cs`. | The test project compiles the Revit-free source files directly, so the new files need to be listed like `PageRequest.cs`. |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | The six rules are checked in the order the order lists them, and the first failure decides the message. | Checking the token first because it is cheapest. | The user is told about the thing most likely to be wrong (a message that is not an Apply for this token) rather than about a token that is fine. |
| 2 | A duplicate row number is refused with the same "Row <n> is not in this preview" wording as an unknown row. | A separate message, e.g. "Row 3 was sent twice." | The order gives one message for the whole rule. The wording may read as "unknown row" when it is really a repeat. |
| 3 | A row whose candidate cannot be found is refused ("no matching element for this row"), not approved unchecked. | Approving it, because the provider could not complain about a missing candidate. | The gate never approves a value it could not check. In practice it cannot happen, because a plan's rows all come from candidates. |
| 4 | The token is removed from the open list **before** the approval is returned. | Leaving it and relying on a "used" flag. | One dictionary, one rule: a token is either open or it is not. |
| 5 | The approved plan keeps the plan's row order and the plan's skipped list; only `Changes` is narrowed to the submitted rows, with `NewValue` set to the trimmed submitted value and `Selected = true`. | Building a fresh plan from scratch. | The executor (order M3.2) gets a plan it can trust: the same plan, with only the approved rows in it. |
| 6 | A row of kind `Delete` skips the value checks. | Checking the value like every other row. | The order says a Delete row needs no value check here. Deletions are refused by the executor in M3 anyway (plan D9). |
| 7 | `PreviewRequest.Parse` keeps the rows it could read and marks the message malformed when any row entry was bad. | Dropping the bad row silently. | The order's interface says exactly this, and the gate then refuses the whole message, so nothing is applied in part. |
| 8 | `PreviewData.Build` writes the JSON field names out in the code instead of using a naming policy. | Using `JsonNamingPolicy.SnakeCaseLower` like `DashboardData`. | This message goes to a different page than the dashboard, and the two do not have to change together. |
| 9 | The approved plan is `held.Plan with { Changes = approved }`, so `CheckId`, `CheckName` and `Skipped` are carried over untouched. | Copying the fields one by one. | Less to get wrong; the skipped elements still reach the user. |
| 10 | `Fixable` uses the row's `Open` (findings that are neither passing nor accepted), not the raw failing count. | Using `Failing`. | The pane's Fix button appears only where there is something to fix, matching what the row shows. |

Decisions 1, 2, 6 and 7 follow the order's wording. Decisions 3, 4, 5, 8, 9 and 10 are mine.

## 5. Verification

Paste the commands and their summary lines. Do not paraphrase them.

```
cmd /d /c "dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false --no-incremental && dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false"
C:\Users\<you>\BIM Guard\src\ModelGuard\UI\ModelGuardWindow.xaml.cs(423,19): warning CS8602: Dereference of a possibly null reference. [C:\Users\<you>\BIM Guard\src\ModelGuard\ModelGuard.csproj]
  ModelGuard -> C:\Users\<you>\BIM Guard\src\ModelGuard\bin\Release\net8.0-windows\ModelGuard.dll
  ModelGuard.Tests -> C:\Users\<you>\BIM Guard\tests\ModelGuard.Tests\bin\Release\net8.0\ModelGuard.Tests.dll
  ModelGuard2 -> C:\Users\<you>\BIM Guard\src\ModelGuard2\bin\Release\net8.0-windows\ModelGuard2.dll
Build succeeded.
    1 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   637, Skipped:     0, Total:   637, Duration: 607 ms - ModelGuard.Tests.dll (net8.0)
```

```
cmd /d /c "dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false --filter "FullyQualifiedName~ApprovalGateTests|FullyQualifiedName~PreviewMessagesTests""
Passed!  - Failed:     0, Passed:    38, Skipped:     0, Total:    38, Duration: 99 ms - ModelGuard.Tests.dll (net8.0)
```

```
git diff --name-only mg2/m3-fix...HEAD
src/ModelGuard2/Dashboard/ApprovalGate.cs
src/ModelGuard2/Dashboard/DashboardData.cs
src/ModelGuard2/Dashboard/PageRequest.cs
src/ModelGuard2/Dashboard/PreviewMessages.cs
tests/ModelGuard.Tests/ApprovalGateTests.cs
tests/ModelGuard.Tests/DashboardDataTests.cs
tests/ModelGuard.Tests/ModelGuard.Tests.csproj
tests/ModelGuard.Tests/PageRequestTests.cs
tests/ModelGuard.Tests/PreviewMessagesTests.cs
docs/agent-orders/M3.3b.report.md
docs/reports/2026-11-04-m3-3b-approval-gate.md

git rev-list --count mg2/m3-fix..HEAD
1
```

```
git grep -n "new ApprovedBatch(" -- src
src/ModelGuard2/Dashboard/ApprovalGate.cs:85:        return new Approval(true, "", new ApprovedBatch(held.Plan with { Changes = approved }, docKey, scanId));

git grep -n "using Autodesk" -- src/ModelGuard2/Dashboard/ApprovalGate.cs src/ModelGuard2/Dashboard/PreviewMessages.cs
(no output)

git grep -n "Random\|Guid" -- src/ModelGuard2/Dashboard/ApprovalGate.cs
src/ModelGuard2/Dashboard/ApprovalGate.cs:109:        RandomNumberGenerator.Fill(bytes);

git grep -n "IntegerValue" -- src
(no output)
```

- Build: `0 Error(s)`, warnings: 1, and it is the old one the handoff names (`CS8602` in
  `src/ModelGuard/UI/ModelGuardWindow.xaml.cs`). No new warning.
- Tests: 597 → 637, all passing. No existing test was changed, skipped or deleted.
- In Revit: not run — there is no Revit step in this order. In the page: the real JSON that `PreviewData.Build`
  produces was fed to the real `preview.html` in the browser and renders correctly; the full evidence is in
  `docs/agent-orders/M3.3b.report.md`, section 6.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| A token could be guessed or repeated. | `ApprovalGate.NewToken` | Two `Open` calls giving the same token, or a token that is not 32 hex characters | 128 bits from `RandomNumberGenerator`, never `Random` and never `Guid`. Pinned by `TokensAreUniqueAnd32Hex` over 1,000 tokens. |
| A refused submission could apply part of itself. | `ApprovalGate.Approve` | A plan approved with fewer rows than were sent, or with a row the user did not send | Every rule returns a refusal before anything is built; the approved plan is built only after all of them pass. |
| A refused submission could close the token, leaving the user stuck. | `ApprovalGate.Approve` | The user correcting a value and getting "no longer valid" | A refusal does not touch the open list; only a success removes the token. Pinned by `Refusal_KeepsTokenOpen`. |
| A message from another window, another document or an older scan could be accepted. | Rules 1–3 | An apply landing on a model the user was not looking at | The token is bound to the document key and the scan id; the gate compares both. Pinned by `OtherDocument_Refused` and `OtherScan_Refused`. |
| An Auto row's value could be changed in the page. | The value loop | A value that is not the one the rule decided being written | An Auto row must carry the plan's value exactly. Pinned by `AutoRowValueChanged_Refused`. |
| A value could be written that the rule would not accept. | `provider.ValueProblem` | A value like a not-rated fire rating reaching the model | The same provider instance that built the plan validates the value. Pinned by `SuggestedRowInvalidValue_RefusedNamingRow`. |
| The gate could be bypassed by another path. | The whole `src/` tree | `new ApprovedBatch(` outside `ApprovalGate.cs` | One hit in the whole tree, checked at hand-in and again at the gate. |
| The page and C# could disagree about the message shape. | `PreviewData.Build` vs `preview.html` | The page showing an empty table, or a missing field | Checked end to end in the browser with the real C# output (report section 6). |

## 7. What the reviewer must check

Specific and checkable. Each line names a file and a claim that can be falsified.

1. `src/ModelGuard2/Dashboard/ApprovalGate.cs`: the token comes from `RandomNumberGenerator` and nothing else.
   Check with `git grep -n "Random\|Guid" -- src/ModelGuard2/Dashboard/ApprovalGate.cs` — one hit, and it names
   `RandomNumberGenerator`. Then check that no `Random` (the class) or `Guid.NewGuid()` is used anywhere.
2. `src/ModelGuard2/Dashboard/ApprovalGate.cs`: a refusal never approves and never removes the token. Read
   `Approve` in full: every early return is `Refuse(...)`, and `_open.Remove(token)` happens only on the success
   path, after all six rules have passed.
3. `src/ModelGuard2/Dashboard/ApprovalGate.cs`: the six rules are checked in the order the order lists them, and each
   has the exact `Problem` text the order gives. The table in `docs/agent-orders/M3.3b.report.md` section 5 maps each
   rule to its line and its test; check a few against `docs/agent-orders/M3.3b.md`.
4. `src/ModelGuard2/Dashboard/ApprovalGate.cs`: the approved plan holds only the submitted rows, with the submitted
   (trimmed) values and `Selected = true`, and the skipped list unchanged. Check
   `Approve_ValidSubmission_ReturnsOnlySubmittedRows` and `Approved_KeepsTheSkippedElements`.
5. `src/ModelGuard2/Dashboard/PreviewMessages.cs`: no value from the model reaches the page as markup.
   `PreviewData.Build` serialises with `System.Text.Json` (which escapes `<`, `>` and `&`), and the page sets every
   value with `textContent`. Check `Build_ValuesAreJsonEscaped`: a value `</script><b>x</b>` must come back as the
   same string and the JSON must not contain `</script>`.
6. `src/ModelGuard2/Dashboard/PreviewMessages.cs`: a row entry that cannot be read makes the whole message malformed
   rather than being applied in part. Check `Parse_BadRowEntry_Malformed`.
7. `src/ModelGuard2/Dashboard/DashboardData.cs`: `fixable` is true only for a check ModelGuard can fix that still has
   open findings. Check `CheckRow_FixableOnlyForProvidersWithOpenFindings` and the JSON name `"fixable"`.
8. `src/ModelGuard2/Dashboard/PageRequest.cs`: `Check` is the **last** positional parameter and is read from
   `"check"` like `filter`. Check `Parse_Check`, and check that `DashboardHost.cs` still compiles unchanged (it only
   ever calls `PageRequest.Parse`).
9. `src/ModelGuard/Models/Fixes.cs` is unchanged, and so is `src/ModelGuard2/Web/preview.html`. Check with
   `git diff --name-only mg2/m3-fix...HEAD`.
10. `git rev-list --count mg2/m3-fix..HEAD` prints `1`, and the file list is exactly the eleven files above.

## 8. Not done, and follow-ups

- No Revit code. The window that shows the preview page, the host wiring, the executor that writes, and the
  self-test are order **M3.2** (`BatchExecutor.cs`, `FixCandidates.cs`, `PreviewWindow.xaml`, `DashboardHost`).
- The pane's Fix button, the applied-batch banner and the History entry are order **M3.4b**.
- `CheckRow.Fixable` and `PageRequest.Check` are only fields here; nothing reads them yet. M3.4b and M3.2 will.
- The gate is not yet connected to anything: no caller opens a token or approves one. That is M3.2's job, and until
  then the gate is a safety net with no road leading to it.

## 9. Evidence

- Commit(s): `<sha> Approval gate: Apply needs a single-use plan token and every row is checked again`
- Tests: `ApprovalGateTests` (26), `PreviewMessagesTests` (12), `PageRequestTests.Parse_Check`,
  `DashboardDataTests.CheckRow_FixableOnlyForProvidersWithOpenFindings` — 637 passing in total, up from 597.
- Related orders / reports: `docs/agent-orders/M3.3b.md`, `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md`
  (D2, D3, D8 and "Contracts"), `docs/agent-orders/M3.3a.md` (the preview page this gate feeds),
  `docs/reports/2026-11-04-m3-3a-preview-page.md`.
