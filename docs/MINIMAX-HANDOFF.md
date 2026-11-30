# ModelGuard 2.0, Milestone 3: handoff plan for Minimax M3.1 Flash

Written 4 Nov 2026. Owner: Gustav (an architect learning to code, so write plain English in every report and explain any
technical word in one line).

You are an implementing agent. You build **four work orders, one at a time**, then you stop. You do not merge, you do
not push, and you never open Revit. Read this whole file first, then do Part 3 one order at a time.

---

## Part 1: Where the project stands

ModelGuard is a Revit 2025 add-in (C# 12, .NET 8) that checks BIM models. Two add-ins sit side by side:

- `src/ModelGuard` is version 1.0. It must keep building and its tests must keep passing.
- `src/ModelGuard2` is version 2.0, being built now. It shows a dashboard page (HTML in a WebView2 pane) inside Revit.
- Tests are in `tests/ModelGuard.Tests` (xUnit). Right now: **597 tests pass**.

| Milestone | What it is | State |
|---|---|---|
| M1 | Engine, check catalogue, health score | Done and merged |
| M2 | Dockable pane, one-click isolate view | Done and merged |
| **M3** | **Fix loop: preview the changes, approve, apply as one undo step** | **In progress (this file)** |
| M4 | More checks, exceptions, change log, demo model | Not started |
| M5 | Polish, HTML report, performance, README, release | Not started |

### M3 in one picture

The user clicks **Fix** on a check in the pane. A preview window lists every change (old value, new value, why). The
user unticks rows or edits values and presses **Apply**. A C# "gate" checks a single-use token and re-checks every row.
An "executor" writes the rows as **one** Revit undo step. The pane shows a banner "45 changes applied · Ctrl+Z undoes all".

### M3 order status

| Order | What | Type | Status |
|---|---|---|---|
| M3.1 | Data contracts and fix providers (CL-02, MM-01, FR-01) | Revit-free | **Done and merged** on `mg2/m3-fix` |
| M3.3a | `preview.html`, the preview page | Revit-free, HTML only | **To do, step 1** |
| M3.3b | `ApprovalGate` (C#, safety-critical) | Revit-free | **To do, step 2** |
| M3.2 | Batch executor, preview window, host wiring, self-test | Revit-side | **To do, step 3** |
| M3.4b | Pane Fix button, banner, delta, History | Revit-free, HTML only | **To do, step 4** |
| M3 gate | Gustav runs the checklist in Revit | Human | After step 4 |

The full specification of each order is already written. **Those files are the truth. This file only tells you the
order of work and how to behave.** If this file and an order disagree, the order wins; say so in your report.

- `docs/agent-orders/M3.3a.md`
- `docs/agent-orders/M3.3b.md`
- `docs/agent-orders/M3.2.md`
- `docs/agent-orders/M3.4b.md`
- Design behind all of them: `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md`
- Rules for every agent: `AGENTS.md` (repository root). Read it before step 1.

---

## Part 2: Rules you must not break

These come from `AGENTS.md`. Breaking one makes the order fail review.

1. **Work only on the order you are given.** Change only the files in that order's **Files** list, plus its two report
   files. Need another file? **Stop and write that in your report.** Do not edit it.
2. **One branch per order:** `agent/<ID>`, created from `mg2/m3-fix`. Never commit to `master` or `main`. Never merge.
   Never push. Never rewrite history (no `reset --hard`, `rebase`, `commit --amend`, `push --force`).
3. **Exactly one commit per order**, with a plain-sentence message (the order gives it). The change report goes in that
   same commit, not a later one.
4. **Never open, save or sync a Revit model.** You cannot run Revit code. Revit-side work is proven on paper (a table in
   your report); Gustav proves it in Revit at the gate.
5. **Do not add** a NuGet package, a network call, telemetry, or a file outside the repository. No `http` in HTML files
   (ModelGuard makes no network calls, SAFE-06).
6. **Never use `ElementId.IntegerValue`.** Use `ElementId.Value` (64-bit).
7. **Never commit** PDFs, `.rvt` files, `docs/baseline/`, or anything from a client model. The folders `explainer/` and
   `video-mockup/` are untracked and are **not yours**: never `git add` them. Use `git add <exact file>` for every file;
   never `git add .` or `git add -A`.
8. **Never skip, delete or weaken a test** to get green. A test you did not touch that fails: stop and report it.
9. **Implement the order as written.** If you disagree with the design, build it as written and put your disagreement in
   the report.
10. **Never change the files an order marks "Out of scope".** For example M3.2 must not edit `Fixes.cs`,
    `ApprovalGate.cs`, `PreviewMessages.cs` or `preview.html`.

Code style: match the code around you. XML doc comments on public members that say *why*. Short methods. `record`s for
data. Names in full words. UI text in English. Every finding names its rule, current value, expected value and why.

---

## Part 3: The work, in order

### Before you start (once)

```bash
cd "C:/Users/<you>/BIM Guard"
git status --short          # expect only: ?? explainer/ and ?? video-mockup/
git branch --show-current   # expect: mg2/m3-fix
git log --oneline -3        # expect the top commit to be "M3.1 logged, and a note in the M3.3b and M3.2 orders..."
test -f src/ModelGuard/Models/Fixes.cs && echo "M3.1 present"
```

If anything differs, **stop and tell Gustav**. Do not try to repair it.

**The milestone branch can move while you work** (docs commits, merges of earlier orders). Before you start an order, and again before you commit, run `git log --oneline -3 mg2/m3-fix`. Never move or reset your branch to follow it; if it moved, say so in the report and the orchestrator will merge it.

### The build and test command (use it every time)

```bash
cd "C:/Users/<you>/BIM Guard"
dotnet build ModelGuard.sln -c Release
dotnet test ModelGuard.sln -c Release
```

What good looks like:

- Build: `0 Error(s)`. One warning already exists (`CS8602` in `UI/ModelGuardWindow.xaml.cs`). It is old; a **new**
  warning is a failure.
- Tests: `Failed: 0`, and the `Passed` number is at least the number before you started (597 now).
- Version 1.0 builds and passes as part of the same solution.

If the build fails with a message about MSBuild helper nodes or "node reuse" (this happened in another agent's sandbox),
use this instead:

```bash
cmd /d /c "dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false && dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false"
```

If the build still fails and the cause is not your own change: **stop and report**.

### The loop for every order (A to G)

For each order do these seven things, in this order:

- **A.** Read `AGENTS.md`, then the order file in full, then the matching section of the design plan.
- **B.** Check the prerequisites named at the top of the order ("Depends on" and the files that must exist). Missing: stop.
- **C.** `git switch -c agent/<ID> mg2/m3-fix`, then `git branch --show-current` to confirm.
- **D.** Build it. For code orders, **tests first**: write the tests, run them, see them **fail (red)**, then write the
  code until they pass (green). Paste the red and green output into the report.
- **E.** Run the full build and test command. Compare the test count with the count before you started.
- **F.** Run the two hand-in checks (below) plus any extra check the order lists. Paste all outputs into the report.
- **G.** Write `docs/agent-orders/<ID>.report.md` and `docs/reports/<yyyy-mm-dd>-<slug>.md` (copy the layout from
  `docs/reports/_TEMPLATE.md`; for the report use `docs/agent-orders/_TEMPLATE.md` as a guide). Then commit **once**.

#### The two hand-in checks (paste both outputs)

```bash
git diff --name-only mg2/m3-fix...HEAD     # must list ONLY files in the order's Files list (plus the two reports)
git rev-list --count mg2/m3-fix..HEAD      # must print exactly 1  (run it AFTER the commit)
```

Run the first one before committing too, using `git status --short`, so a stray file is caught early. If it shows a
file that is not in the order, unstage it (`git restore --staged <file>`) and delete or revert your change to it.

#### How to commit

```bash
git add <each file from the order's Files list, one by one>
git add docs/agent-orders/<ID>.report.md docs/reports/<the change report file>
git commit -m "<the plain sentence from the order's last step>" -m "Co-Authored-By: Minimax M3.1 Flash <noreply@minimax.io>"
```

Then **STOP the order**. Tell Gustav: "Order `<ID>` is done on branch `agent/<ID>`. Please review and merge it into
`mg2/m3-fix`, then tell me to continue." **Do not start the next order until Gustav says the previous one is merged.**
Each later order checks that files from the earlier ones exist on `mg2/m3-fix`.

---

### Step 1: Order M3.3a, the preview page

- Spec: `docs/agent-orders/M3.3a.md`. Branch: `agent/M3.3a`. Depends on: nothing.
- Type: **HTML only. No C#.** Test count must stay at **597** (no testable code).
- Files: create `src/ModelGuard2/Web/preview.html`; modify `src/ModelGuard2/ModelGuard2.csproj` (one `EmbeddedResource`
  line, given in the order); the two report files.
- Commit message: `Preview page for fix batches, embedded in ModelGuard 2.0`

Hard rules from the order (the easiest to get wrong):

- One single file. Copy the style from `src/ModelGuard2/Web/dashboard.html`. No `<link>`, no `<script src>`, no CDN, no
  `http` anywhere in the file.
- **Never `innerHTML` with data.** Use `textContent` or an input's `.value`. A parameter value may be
  `<img src=x onerror=...>`; it must appear as plain text.
- Send the `plan` string back **exactly** as received. Never build or change it.
- A row with an empty value cannot be ticked.
- Without Revit (`window.chrome.webview` missing) render the built-in sample (47 rows, 3 skipped, one evil `<img>` value)
  and log `console.log('[ModelGuard] would send', msg)`. Add `window.mgReceive = (msg) => ...`.

Check yourself, in a browser (open the file from disk), all seven lines of the order's **Gate checklist**, then run:

```bash
grep -n "http" src/ModelGuard2/Web/preview.html          # must print nothing
grep -n "innerHTML" src/ModelGuard2/Web/preview.html     # only lines with fixed markup, no data
```

In the report, state which gate line you checked and how, one by one.

---

### Step 2: Order M3.3b, the approval gate

- Spec: `docs/agent-orders/M3.3b.md`. Branch: `agent/M3.3b`. Depends on: M3.1 (already merged).
- Type: **Revit-free C#, tests first.** The test count **must go up** from the number you started with.
- **Safety-critical.** The reviewer reads `ApprovalGate.cs` in full. Take your time.
- Commit message: `Approval gate: Apply needs a single-use plan token and every row is checked again`

Key points (the order has the full list; do all of it):

- Token = 16 bytes from `System.Security.Cryptography.RandomNumberGenerator`, lower-case hex, 32 characters.
  **Never** `Random`, **never** `Guid.NewGuid()` in `ApprovalGate.cs`.
- `Approve` refuses in the exact order the order lists, with the exact `Problem` text. A refusal keeps the token open;
  a success uses it up.
- `new ApprovedBatch(` may appear **only** in `ApprovalGate.cs`.
- No `using Autodesk` in the new files (they stay Revit-free so they can be unit-tested).
- Keep the provider instance that built the plan with the token. Never call `FixProviders.For` again to validate.
- Do not change `Fixes.cs`. If its contract blocks you, stop and report.
- Existing tests: adjust one only if it no longer compiles (the order says which), and never weaken it.

Extra checks to paste in the report:

```bash
git grep -n "new ApprovedBatch(" -- src       # exactly one hit, in ApprovalGate.cs
git grep -n "using Autodesk" -- src/ModelGuard2/Dashboard/ApprovalGate.cs src/ModelGuard2/Dashboard/PreviewMessages.cs   # nothing
git grep -n "Random\|Guid" -- src/ModelGuard2/Dashboard/ApprovalGate.cs    # only RandomNumberGenerator
```

---

### Step 3: Order M3.2, executor, preview window, host wiring, self-test

- Spec: `docs/agent-orders/M3.2.md`. Branch: `agent/M3.2`. Depends on: M3.1, M3.3a and M3.3b all merged. Check that
  `Models/Fixes.cs`, `Dashboard/ApprovalGate.cs` and `Web/preview.html` exist; if one is missing, stop.
- Type: **Revit-side.** You cannot run it. The test count must go up (new `BatchMessageTests` and `SelfTestReportTests`).
- **The most safety-critical order of the project.** `BatchExecutor` becomes the only code that writes a fix batch.
- Commit message: `Batch executor, fix candidates, modal preview window and the fix-batch self-test`

This is the largest order. Work in the order's own sequence, and build after each piece:

1. `PreviewWindow` first, with a temporary hard-coded sample plan. Build it. In the report, explain how the modal window
   gets its message pump inside the `RevitDispatcher` call. **Remove the temporary code before committing.** If you
   find WebView2 cannot work in a modal window opened from an external-event handler, **stop and report**; the
   fallback is Gustav's decision.
2. `ParameterFixer` split (`PreflightProblem`). Messages stay word for word. 1.0 behaviour must not change.
3. `FixCandidates.Read`.
4. `BatchMessage` and its tests (tests first).
5. `BatchExecutor.Execute`, exactly as written: one `TransactionGroup` named by `UndoName`, one `Transaction` per row,
   a bad row skips **only** that row, the group is never left open on any path, and a group failure turns every Applied
   row into Error and sets `RolledBack = true` (never report changes that were undone).
6. `DashboardHost` wiring: take **one snapshot** of the scan state, then **one** `_revit.Run(...)`, with the first-line
   stale-scan check and the document check.
7. Self-test records and `SelfTestCommand` (tests for `SelfTestReport` first).

Rules specific to this order:

- The only code that may open a `TransactionGroup` is `BatchExecutor`. Never ask Revit to resolve a failure, delete or
  ungroup elements, or show a dialog.
- Linked models are read-only. Reading `doc.IsLinked` happens before anything starts.
- `ElementId.Value`, never `IntegerValue`.
- Do not touch `Fixes.cs`, `ApprovalGate.cs`, `PreviewMessages.cs` or `preview.html`.

Extra checks to paste in the report:

```bash
git grep -n "new ApprovedBatch(" -- src       # only ApprovalGate.cs
git grep -n "IntegerValue" -- src             # nothing
git grep -n "TransactionGroup\|new Transaction(" -- src/ModelGuard/Services src/ModelGuard2   # list every hit, say why each is allowed
```

The report must contain the **per-gate-line table** the order asks for: for each of the 10 gate lines, the method that
serves it and the one thing most likely to make it fail. Add two extra rows: the group-failure path (review M3-005)
and the queued-scan check (review M3-006), naming the exact lines that implement each.

---

### Step 4: Order M3.4b, the pane banner

- Spec: `docs/agent-orders/M3.4b.md`. Branch: `agent/M3.4b`. Depends on: M3.2 merged.
- Type: **HTML only, one file** (`src/ModelGuard2/Web/dashboard.html`). Test count stays the same.
- Commit message: `Pane shows a Fix button per fixable check, the applied-batch banner, the delta and a History entry`

Key points:

- Every value from a message is set with `textContent`. No `innerHTML` with data.
- No new `<link>`, `<script src>`, CDN or `http`.
- Move the message handler body into `receive(m)` and set `window.mgReceive = receive;` **before** the
  `if (!host) { ... return; }` line. Behaviour inside Revit must not change.
- Do not change how the existing per-issue Fix, isolate, select or export work.
- Check gate lines 1 to 5 and 7 yourself in a browser by feeding messages with `mgReceive(...)` (write a small sample
  `data` object by hand and do not commit it). Run `grep -n "http" src/ModelGuard2/Web/dashboard.html` and compare with
  the hits on `mg2/m3-fix`: there must be no new ones.

---

## Part 4: If something goes wrong

| Situation | What to do |
|---|---|
| Build fails and your change is not the cause | Stop. Report the exact error text. Do not fix unrelated code. |
| A test you did not touch fails | Stop. Report it. |
| You need a file that is not in the order's Files list | Stop. Name the file and why in your report. |
| A prerequisite file is missing from `mg2/m3-fix` | Stop. Tell Gustav which one. |
| You started on the wrong branch | Say so in the report. Do not move commits. |
| You disagree with the design | Build it as written. Put the disagreement in the report. |
| The `git diff --name-only` check shows an extra file | Revert your change to that file, then run the check again. |
| The commit count is not 1 | Stop. Do not rewrite history. Tell Gustav; the order will be re-issued. |
| You are unsure about anything in Revit behaviour | Do not guess. Write it as a question in the report. |

Never "fix" a problem by weakening a safety rule (SAFE-01 to SAFE-07), skipping a test, or editing a file outside the order.

---

## Part 5: After step 4, the M3 gate (this is for Gustav)

Minimax stops here. Gustav (or the orchestrating Claude session) does the following:

1. Merge `agent/M3.3a`, `agent/M3.3b`, `agent/M3.2`, `agent/M3.4b` into `mg2/m3-fix` one at a time, in that order, and
   read each order's change report in `docs/reports/` before each merge. Append one line per order to
   `docs/agent-orders/mg2-m3-fix.log.md`.
2. Run the 10-line gate checklist in `docs/agent-orders/M3.2.md` and the lines of `docs/agent-orders/M3.4b.md` in Revit,
   on the ClientModel **local copy, never saved**. Read the self-test log in `Documents\ModelGuard\selftest` first.
3. Any failure comes back to Minimax as a short fix note on the same order.
4. When the gate passes: update `docs/STATUS.md`, merge `mg2/m3-fix` into `master`.
5. M4 and M5 each need their own detailed plan and work orders first (see
   `docs/superpowers/plans/2026-10-26-modelguard-2-build.md`). They are not part of this handoff.

---

## Part 6: Report layout (use for every `<ID>.report.md`)

Write in plain English. Gustav is an architect, not a programmer. Include:

1. **What I changed:** a short list of files and what each does, one line each.
2. **Tests:** count before, count after, and the red (failing) and green (passing) output lines.
3. **Build output:** the `Build succeeded` and `0 Error(s)` / warning lines, verbatim.
4. **Hand-in checks:** the output of both commands, plus the order's extra greps.
5. **Gate lines:** for each gate line of the order, how it was checked (browser orders) or which method serves it and
   what could break it (Revit orders).
6. **Unsure about / disagree with:** anything you were not sure of, anything you built as written but would design
   differently.
7. **Stopped early?** If you stopped before finishing, say where and why.

---

## Part 7: Milestone M4 (added 4 Nov 2026)

M3 is done and merged into `master`. M4 works exactly like Part 3, with these differences:

- **Milestone branch:** `mg2/m4-demo` (not `mg2/m3-fix`). Use it in every command: `git switch -c agent/<ID> mg2/m4-demo`,
  `git diff --name-only mg2/m4-demo...HEAD`, `git rev-list --count mg2/m4-demo..HEAD`.
- **Test count before M4:** 659.
- **Order of work, one at a time, wait for the merge after each:**
  1. `docs/agent-orders/M4.1.md`: FR-02, a door rated lower than its host wall (tests first).
  2. `docs/agent-orders/M4.3.md`: the CSV change log (tests first).
  3. `docs/agent-orders/M4.5.md`: the demo seed script (pyRevit, Python; no C#, test count unchanged).
- M4.1 and M4.3 each touch one or two Revit-side lines; write the gate table in the report as in M3.2.
- **Lesson from the M3 gate:** a WebView2 message posted as an object must be read with `e.WebMessageAsJson`, not
  `TryGetWebMessageAsString`. Unit tests could not catch it; the Revit gate did. If you touch page ↔ C# messages,
  check both sides use the same form.
