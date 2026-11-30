# ModelGuard 2.0 Build Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (Claude coordinates in this session) with claudex-loop:codex-build for every task marked **Builder: Codex**. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn today's ModelGuard (rules + HTML dashboard add-in) into the PRD's 2.0: a dockable pane that runs 22 checks, scores the model, isolates findings in a ModelGuard 3D view, and fixes them in previewed batches with one undo.

**Architecture:** Rules stay read-only and hand plain facts to Revit-free code in `src/ModelGuard/Models` and `src/ModelGuard2/Dashboard`, which is where all decisions and tests live. The HTML dashboard moves from its window into a dockable pane (WebView2). Every model change passes a C#-issued preview and runs through `RevitDispatcher` inside one TransactionGroup.

**Tech Stack:** C# 12, .NET 8, Revit 2025 API, WebView2 (from Revit's folder), HTML/CSS/D3, xUnit, System.Text.Json.

**Spec:** `docs/MODELGUARD2-PRD.md` (v1.2, copied from `\\Mac\Home\Downloads\ModelGuard-2.0-PRD.md`). Read sections 7, 8, 11 and 12 before any task.

**Decisions taken on 2026-10-26 (from Gustav):**
- The ruleset **extends the existing settings files** (global `ModelGuard.settings.json` + `<model>.modelguard.json`). No new format and no migration. So the PRD's "ruleset path in Extensible Storage" is dropped: the project file is found by name next to the model, as today.
- **ModelGuard 1.0 keeps working** through every milestone. Its tests stay green and it stays installed until 2.0 is demo-ready.
- **Codex runs through the claudex-loop runner**, after adding `windows.sandbox = "unelevated"` to `~/.codex/config.toml` (Task 0).
- **The demo model is built by a pyRevit seed script** that Gustav runs (M4).

**Scope cut, decided 4 Nov 2026 (Gustav, after an assessment of what the demo needs).** The finish line is the PRD's
90-second recording (PRD section 14): Check → Isolate → Fix → Undo on a demo model, plus a README. Everything that the
recording does not show moves to 2.1. This replaces the PRD's goal G1 ("every check runs the full loop") and the
acceptance criteria of M4 and M5 in PRD section 13 for the first release.

| 2.0 contains | Deferred to 2.1 (not dropped) |
|---|---|
| M1 and M2 as built; M3 fix loop (CL-02, MM-01, FR-01 with fixes) | M4.1 collectors except FR-02: CL-04, CL-07, MH-02/03/04/05/06/07, CS-01/02/03, RM-04 fixes |
| FR-02 door rating below host wall (Guided, explained, no fix) | **All deletion fixes** (MH-03, MH-06, RM-04): the riskiest writes (SAFE-03), not worth it for the first release |
| M4.3 CSV change log (minimal) | M4.2 exceptions stored in the model (Extensible Storage) |
| M4.5 demo seed script and model | M4.4 delivery checks in the pane (they work in 1.0) |
| M4.8 score scope per check, only if the demo score looks wrong | M4.7 Revit warnings in the score; M5.3 50,000-element model and list virtualisation; M5.2 extended report (reuse 1.0's HTML self-check report instead); worksharing (already postponed) |
| M5.1 light visual pass, M5.4 README, M5.5 recording, M5.6 release | |

Reasoning: 32 checks already exist and report; only three need the fix loop to tell the story. Process weight follows
risk: write-path orders (M3.3b, M3.2) keep work orders, change reports and Codex review; read-only checks use short
orders with no change report.

---

## How the work is shared

| Who | Does |
|---|---|
| **Claude** | Writes each milestone's detailed plan and each Codex work order; does all Revit API wiring (collectors, transactions, views, Extensible Storage, dockable pane, WebView2), the HTML page, safety decisions and docs; inspects Codex's output and runs the tests; teaches after each milestone. |
| **Codex** | Builds Revit-free logic and its xUnit tests from a work order (`claudex-loop:codex-build`, in a git worktree), and gives an independent read-only review of each finished milestone and of every safety-critical plan. |
| **Gustav** | Makes the decisions marked **You**, supplies project data, approves merges, records the demo. (Since M2 Claude runs the gate's Revit test through the self-test log and computer use; Gustav steps in where two users or his own data are needed.) |

**Rule of thumb for Codex:** a task goes to Codex when its whole contract fits in a signature list plus a test table and it needs no Revit. Everything that touches `Autodesk.Revit.*`, safety or the page goes to Claude.

**Who builds what, and how work is handed over,** lives in `2026-10-27-agent-orchestration.md` (tiers, routing, work
orders, gates). This plan says what each task contains. Where the two disagree about a tier or an order number, the
orchestration file wins.

## Skills used, and where

| Skill | Used for | Where |
|---|---|---|
| `writing-plans` | This plan, and the detailed plan written at the start of M2, M3, M4 and M5 | Start of each milestone |
| `claudex-loop:claudex-loop` (plan review mode) | Hardening the M3 plan (the write path) with an independent Codex review before any code | M3 start |
| `claudex-loop:codex-build` | Every task marked **Builder: Codex** | All milestones |
| `claudex-loop:codex-review` | Independent review of each milestone branch before merge | Every gate |
| `claudex-loop:claudex-route` | Getting unstuck or a second opinion on a hard Revit API question | When needed |
| `using-git-worktrees` | One worktree per milestone branch (Codex needs a clean checkout; the repo has untracked folders) | Every milestone |
| `test-driven-development` | Every Revit-free task: failing test first | All Codex tasks, Claude's Revit-free tasks |
| `systematic-debugging` | Any failure Gustav reports from Revit | Every Revit test round |
| `verification-before-completion` | Before saying a task or gate is done: run the tests and the build, read the output | Every task |
| `code-review` (medium; high for M3 and the v2.0.0 release) | Claude-side review of each milestone diff, alongside Codex's | Every gate |
| `security-review` | The page → C# message boundary, before the first write path ships | M3 |
| `simplify` | Clean-up pass after the catalogue grows | End of M4 |
| `impeccable` | Visual and UX polish of `dashboard.html` and `preview.html` against the PRD's visual spec | M5 (and a light pass in M2) |
| `dataviz` | Score card, severity counts, trend line | M2 score card, M5 trend |
| `humanizer` | README and portfolio text | M5 |
| `understand-explain` | Explaining key files during the lesson at each gate | Every gate |
| `finishing-a-development-branch` | Merging each milestone branch into `master` | Every gate |

Skills deliberately not used: `openspec-*` (a second planning system next to this one would split the source of truth), `subagent-driven-development` (Codex already acts as the second builder; extra Claude subagents cost tokens for little gain here), computer use except at gates (the self-test log replaces most screenshots), and `brainstorming` (the PRD already settles the design).

## Working agreement for every task

1. Work in the milestone's worktree, never on `master`.
2. **Codex task:** Claude writes a work order from `docs/agent-orders/_TEMPLATE.md` into `docs/agent-orders/<ID>.md` (committed, so every agent in a worktree sees it) → `codex-build` → hand-in check from the orchestration file (one commit, only the listed files, build and tests re-run) → fix rounds at most 2, then Claude takes over.
3. **Claude task:** test first wherever the code is Revit-free; Revit code is tested at the milestone gate, not task by task.
4. Proof for every task: `dotnet test tests/ModelGuard.Tests` passes and `dotnet build ModelGuard.sln -c Release` shows `0 Error(s)`.
5. Commit after every task with a message that matches the repo's style (plain sentence, no prefix) and the Co-Authored-By line.
6. New Revit-free files must be added to `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` as `<Compile Include=... Link=...>`, and must not reference `Autodesk.Revit`.

## Token rules (from 27 Oct, after M2 Task 3)

About 29 tasks were left when these were agreed; they apply to the rest of M2 and to M3–M5.

1. **Revit is tested only at gates.** Between tasks: build, unit tests, and the page in the browser pane with sample data.
2. **Gates read the self-test log first** (`Self-test` button, built in M2 Task 7; JSON in `Documents\ModelGuard\selftest`). Each milestone adds its own lines to it (M3: a fix batch and its undo; M4: the seeded counts per check). Computer use only for what the log can't show, with few screenshots at scale ≤ 0.6; `mcp-server-for-revit` first if it connects.
3. **A fresh session per milestone** (or per one or two big tasks). This plan, the milestone plan and memory are the brief.
4. **Codex builds every Revit-free piece**, including its tests; Codex parts of one milestone go in one work order where they don't depend on each other.
5. **Reviews:** one Codex inspection per gate and `code-review` medium, one fix round. M3's write path and the release keep `code-review` high and two rounds.
6. **Small tasks are merged** (done below and in the M2 plan).
7. **Model:** Sonnet or lower effort for mechanical tasks (moving code, small collectors, docs); Opus for M3's safety design and the gates.
8. **Short replies;** the lesson and its 3 questions come once per milestone, at the gate.

Safety work is never cut to save tokens: previews, one-undo batches and the approval token stay. Worksharing is
postponed rather than cut — see "Postponed: worksharing" below M3.

## Global Constraints

- Revit 2025 only, .NET 8, `ElementId.Value` (64-bit) for all IDs.
- "No write to the model without a preview the user has approved in that session." (SAFE-01)
- "Each batch runs in one TransactionGroup named "ModelGuard: <check> (<n> changes)" and is assimilated." (SAFE-02)
- "Linked models are read-only." (SAFE-05) · "ModelGuard makes no network calls." (SAFE-06) · Isolation "uses a dedicated "ModelGuard" 3D view" (SAFE-07)
- Elements owned by another user are Skipped and named with the owner (WS-01). Not tested in Revit until worksharing
  resumes — see "Postponed: worksharing".
- Severity weights: Critical 5, Warning 2, Info 0. Default pass threshold 90.
- No bundled standard content: code tables come from the user's files.
- UI copy in English; every finding names its rule, current value, expected value and why.
- ModelGuard 1.0 builds, runs and passes its tests after every task.

## Review Focus (M1)

1. A misspelled check ID in a ruleset (`"CL02"`) must give a named error, not be silently ignored. Test: Task 6 `UnknownCheckId_IsNamedProblem`.
2. One folded "parameter missing on 300 doors" issue must count as 300 failures, not 1, or the score lies. Test: Task 5 `FoldedIssue_CountsEveryElement`.
3. A model where the TFM parameter does not exist at all must not score 100. Test: Task 5 `SetupIssue_ScoresAsFailedModelCheck`.
4. A model where nothing was in scope must not show "100 / passes". Test: Task 4 `NothingScored_ScoreIsNull`.
5. A project file that disables one check must keep the global file's other overrides. Test: Task 6 `ProjectOverride_MergesWithGlobalChecks`.

---

# Roadmap: all milestones

Each milestone ends at a **gate**: tests and build green → the Revit test (self-test log + a few screenshots) → Codex review + Claude `code-review` → fixes → a short lesson and 3 questions (Concept → Revit example → your code → why it matters) → merge with `finishing-a-development-branch`.

| Milestone | Branch | Detailed plan | Gate (from PRD section 13) |
|---|---|---|---|
| M1 Engine | `mg2/m1-engine` | **Below, in full** | Same findings as today on ClientModel; score shown; invalid ruleset gives a named error |
| M2 Pane + isolate | `mg2/m2-pane` | Written at M2 start, after the spike | Pane stays open; own isolate work < 1 s, total recorded; user views never changed; overrides removed on close |
| M3 Fix loop | `mg2/m3-fix` | Written at M3 start, hardened with claudex-loop | 47-element bulk fix = one undo; unticked rows unchanged; delta shown. Worksharing (borrowed elements) is postponed, see "Postponed: worksharing" |
| M4 Catalogue | `mg2/m4-checks` | Written at M4 start | Every 2.0 check seeded, fails before, passes after; exceptions survive save/reopen; every change in the CSV log |
| M5 Polish + demo | `mg2/m5-polish` | Written at M5 start | Visual spec met; report opens standalone; recording ≤ 90 s; README done |

## M2 — Pane + isolate (detailed plan: `2026-10-26-modelguard-2-m2-pane.md`)

Status 27 Oct: M2 plan Tasks 1–7 done; gate (Task 8) run on 27 Oct, results in `SCAN-BASELINE.md` section 7; merged into `master` 27 Oct. The rest was re-cut to M2 plan Tasks 4–8 (pane replaces window; Codex planner; isolate from the page; self-test command; gate). The list below is the original outline.

- [x] **M2.1 Spike: WebView2 in a dockable pane** — Builder: Claude. `src/ModelGuard2/UI/DashboardPane.xaml(.cs)` (WPF `Page` implementing `IDockablePaneProvider`), registered in `App.OnStartup` with a fixed `DockablePaneId` GUID. WebView2 user-data folder: `%LOCALAPPDATA%\ModelGuard\WebView2`. Loads the embedded `dashboard.html`. **You:** in Revit, open a model, show the pane, dock it, switch documents, restart Revit. Go/no-go: if WebView2 cannot live in the pane, stop and decide with Gustav (fallback: keep the modeless window and do isolate/fix there).
- [x] **M2.2 One host for page traffic** — Builder: Claude. Move message handling out of `DashboardWindow.xaml.cs` into `src/ModelGuard2/UI/DashboardHost.cs`, used by the pane; the ribbon button toggles the pane; `DashboardWindow` is deleted. Page reloads with the active document's scan (`ViewActivated` / `DocumentClosed`).
- [x] **M2.3 Isolation planner** — Builder: Codex. `src/ModelGuard2/Dashboard/IsolationPlan.cs`: from element boxes (plain doubles, feet) and severities → section box padded by 1 m, colour per severity, and "next element" cycling. Unit tests.
- [x] **M2.4 ModelGuard 3D view** — Builder: Claude. `src/ModelGuard/Services/IsolationView.cs`: find or create View3D "ModelGuard", apply section box and overrides (critical red, warning amber, rest halftone), select the elements, zoom. Remove overrides when the pane closes. Never touch another view. This writes a view, not user elements: its own transaction named "ModelGuard: isolate" (to be confirmed in the M2 plan against SAFE-01).
- [x] **M2.5 Page interactions** — Builder: Claude. Row click isolates the check, a second click zooms to the next element, element double-click selects; Up/Down/Enter keys; score card from M1. Light `impeccable` pass.
- [x] **M2.6 Measure** — **You:** run isolate on ClientModel; Claude reads the timing log (target: own work < 1 s, total recorded).
- [x] **M2 gate.** Run 27 Oct (own work < 1 s met except the isolate that creates the view; Codex REVISE + code-review medium, one fix round in `c7af07f`); merged into `master` 27 Oct.

## M3 — Fix loop (task list; detailed plan is safety-critical)

- [x] **M3.0 Plan + harden** — Claude writes the M3 plan; `claudex-loop` review mode with Codex as reviewer before any code. No workshared-model prerequisite: worksharing is postponed (see "Postponed: worksharing"). Done 27 Oct: `2026-10-27-modelguard-2-m3-fix.md`, Codex APPROVED in round 3 (4 findings fixed). Note: the executor uses one Transaction per row, not SubTransactions (M3 plan D4).
- [ ] **M3.1 Fix contracts** — Builder: Codex. `src/ModelGuard/Models/Fixes.cs`: `ProposedChange`, `BatchPlan` (named so it doesn't clash with today's `Services.FixPlan`), `IFixProvider` taking Revit-free `FixCandidate` facts. Providers: CL-02 (Auto: ',' → '.', trim, from `TfmDiagnosis`), MM-01 (Suggested: target level), FR-01 format (Auto). Test table includes the PRD scenario: 47 rows, 2 unticked → 45.
- [ ] **M3.2 Fix executor** — Builder: Claude. `src/ModelGuard/Services/BatchExecutor.cs`: TransactionGroup "ModelGuard: <check> (<n> changes)", one Transaction, a SubTransaction per element so one failure skips one element (SAFE-04 — this is also what happens to an element another user has borrowed, since Revit refuses that edit), `IFailuresPreprocessor` that logs, worksharing preflight reused from `ParameterFixer`, Assimilate. The only class that writes batches.
- [ ] **M3.3 Preview dialog + approval token** (merged 27 Oct) — Builder: Claude, then `security-review`. `src/ModelGuard2/Web/preview.html` + modal host: ticked rows, editable new value for Suggested, skipped rows with reason and owner, "One Ctrl+Z undoes all", `Apply n`. Apply is accepted only with a plan ID that C# issued for that preview in this session; C# re-validates every value. The page can never write on its own.
- [ ] **M3.4 Re-run + delta** — Builder: Codex (`ScanDelta.Compare(before, after)` on M1's `CheckTally` lists → per-check and score deltas; can go in the same work order as M3.1) + Claude (automatic rescan, banner "45 changes applied · Ctrl+Z undoes all", History tab entry).
- [ ] **M3 gate** — self-test gains a fix-batch line (apply a 47-row CL-02 batch to a copy, read back, undo, read back). No workshared test and no "owned by another user" test: both are postponed (see below). `code-review` high, two rounds.

## Postponed: worksharing (decision 27 Oct)

Gustav decided on 27 Oct that ModelGuard is made to work for **one user first**. Worksharing is postponed, not dropped:
these items leave the M3 gate and come back when a second user is available. Until then no gate may fail for them.

| Item | What it means | Where the code stands today |
|---|---|---|
| **Y4** — a workshared test model with a second user | Nothing about ownership can be run in Revit without it | Nothing to test yet; this is the item Gustav supplies when worksharing resumes |
| **WS-01** — elements owned by another user are Skipped and named with the owner | A fix batch must not try to edit an element someone else has checked out | `ParameterFixer.Preflight` already names the owner and refuses a single fix (`OwnedByOtherUser`); the M3.2 executor's per-element skip keeps a batch alive around such an element, but the skip does not name the owner yet |
| Borrowed-view testing | An isolate that cannot use the "ModelGuard" 3D view because another user owns it, with two Revit sessions running | M2's fallback is built and counted as a result (`IsolationPlan.ForOwnership` → select instead of change the view, `abe0797`); the two-session case is untested |

The code serving these stays as it is. Revit refuses an edit on an element borrowed by another user anyway, so the
executor's per-element `SubTransaction` skip (SAFE-04) is the right behaviour for one user today and for many users
later.

## M4 — Demo scope: FR-02, change log, demo model (cut down on 4 Nov 2026)

The original M4 (all missing checks, exceptions, delivery checks in the pane, score accuracy) is deferred to 2.1, see
"Scope cut" above. What stays, in this order:

Work orders (4 Nov): `docs/agent-orders/M4.1.md`, `M4.3.md`, `M4.5.md` on branch `mg2/m4-demo`; log `mg2-m4-demo.log.md`.

- [ ] **M4.1 FR-02 door below host wall** — Codex (Revit-free): `FireClass.Parse/Compare` (needs **You: Y6**, the fire class format). Claude or S+ (Revit side): the collector that reads the host wall's rating. Guided level: explained, no fix. The only new check in 2.0.
- [ ] **M4.3 Change log (minimal)** — Codex: `ChangeLog` CSV rows (timestamp, user, model, check ID, element ID, parameter, old, new, batch ID) in `Documents\ModelGuard\logs\<model>.csv`; Claude: write one set of rows after every batch. No History tab beyond the in-memory list from M3.4b.
- [ ] **M4.5 Demo seed script** — `tools/demo-seed/seed_demo.py` (pyRevit): a small 3-level building in an empty metric project with the cases the recording needs (47 doors with `,` in the TFM code and 5 with none, MMI gaps, doors EI 30 in EI 60 walls, a few warnings). **You:** run it (needs **Y5** and **Y7**). Then `docs/DEMO-MODEL.md` with the expected count per check.
- [ ] **M4.8 Score scope per check** — only if the demo score looks wrong (Codex M1 gate finding MG2-R05). Skip otherwise.
- [ ] **M4 gate** — the demo model through the self-test (expected counts from `docs/DEMO-MODEL.md`) and one full loop by hand: scan → isolate CL-02 → Fix → Ctrl+Z.
- [ ] **Optional, decide after the M3 gate:** CS-01 unpinned grids with an Auto "pin" fix. Small, safe, a second fix to show. Not required.

### Deferred to 2.1 (kept here so nothing is lost)

M4.1 rest (CL-04 + CL-07 `DuplicateFinder`, MH-02 own check, MH-03, MH-04, MH-05, MH-06, MH-07, CS-01 unless chosen above, CS-02, CS-03, RM-04 delete, FR-01 extra format repair), M4.2 exceptions, M4.4 delivery checks in the pane,
M4.7 warnings in the score. Original task text is in git history (commit before this note).

## M5 — Polish and demo (cut down on 4 Nov 2026)

- [ ] **M5.1 Visual pass (light)** — Builder: S. One `impeccable` critique by Claude, the agent applies the polish to the score card, the check list, the preview and the banner; follows Revit's light/dark theme. No trend line.
- [ ] **M5.3 Performance, measured not built** — record own-work and total times on ClientModel and the demo model with the self-test log, and state them honestly in the README. No 50,000-element model, no list virtualisation (2.1).
- [ ] **M5.4 README and portfolio text** — Builder: S drafts, then Claude `humanizer` pass: what it does, architecture diagram, how it was built with Claude and Codex. This is the interview material.
- [ ] **M5.5 Recording** — **You:** the 90 s storyboard from PRD section 14, the 15 s GIF and 4 screenshots. For the HTML report beat, open 1.0's existing HTML self-check report (M5.2 extended report is 2.1).
- [ ] **M5.6 Release** — final Codex whole-branch review, `code-review` high, `verification-before-completion`, merge, tag `v2.0.0`. Retire or keep 1.0 (**You**).

Deferred to 2.1: M5.2 extended HTML report, the 50,000-element performance work.

## Your to-dos (decisions and data)

| # | To-do | Needed by |
|---|---|---|
| Y1 | Before M1: run today's dashboard add-in on ClientModel and **Export CSV** (the baseline for the M1 gate) | Task 0 |
| Y2 | Approve merging `bep-checks` into `master` | Task 0 |
| Y3 | Revit test at each gate (steps written by Claude) | Every gate |
| Y4 | A workshared test model with a second user | Postponed (27 Oct) — see "Postponed: worksharing"; not needed for M3 |
| Y5 | ✅ 4 Nov (Claude, on Gustav's word): `++01=NNNN.nnn%BBB.nnn`; `TFM` and `Plasserings-ID` instance, `Systemforekomst-ID` and `Komponenttype-ID` type, as on Gustav's project | M4.5 |
| Y6 | ✅ 4 Nov (Gustav): `EI30`, no space. ModelGuard reads `EI 30`, `EI2 30-Sa` etc. too, and writes `EI30` | M4.1 |
| Y7 | ✅ 4 Nov (Claude, on Gustav's word): the default allowed list 000…700, target 400 | M4.5 |
| Y8 | ~~A large (~50k elements) model~~ — dropped 4 Nov (2.1) | — |
| Y9 | Public GitHub repo or not; a target date for the recording | M5 |
| Y10 | Keep or retire 1.0 after release | M5.6 |

---

# M1 Engine: detailed tasks

**What M1 adds:** every issue gets a check ID from the PRD catalogue, the ruleset can turn checks off and change their severity, and the dashboard shows the health score from PRD section 7. No change to what is found.

**Catalogue additions beyond the PRD** (the PRD gets these in Task 1):
- `CL-10` TFM not on the project's approved code list (Critical, Guided). Today's TFM rule already finds this, and it is neither CL-02 nor CL-05.
- `SET-01` Setup problem: parameter missing or ambiguous, or the code list cannot be read (Critical, Guided, model-level). A missing parameter is a setup fault, not 300 data faults.
- `RM-01` and `RM-03` move from 2.1 into 2.0 because they are already built.
- `DL-01`…`DL-05` for the existing delivery checks (file name, units, coordinates, links and imports, sheet numbers). All Report level and model-level; not scored until M4.4 puts them in the scan.

### Task 0: Set up

**Builder:** Claude + You. **Files:** `~/.codex/config.toml`, `.gitignore`, `docs/MODELGUARD2-PRD.md` (already copied).

- [ ] **Step 1:** You: Y1 (export the baseline CSV to `docs/baseline/m1-before.csv`; the folder is gitignored if it holds project data) and Y2.
- [ ] **Step 2:** Append to `~/.codex/config.toml` (create it if missing):
  ```toml
  [windows]
  sandbox = "unelevated"
  ```
- [ ] **Step 3:** Verify: `codex exec -s read-only "Print the first line of README.md"`. Expected: the README's first line, no "blocked by policy".
- [ ] **Step 4:** Merge `bep-checks` into `master` (fast-forward). Add `.claudex/` and `docs/baseline/` to `.gitignore`. Commit the PRD and this plan.
- [ ] **Step 5:** Create the worktree `mg2/m1-engine` from `master` (`using-git-worktrees`).
- [ ] **Step 6:** Run `dotnet test tests/ModelGuard.Tests`. Expected: `Passed: 351`. Run `dotnet build ModelGuard.sln -c Release`. Expected: `0 Error(s)`.

### Task 1: Check catalogue

**Builder:** Codex. **Files:**
- Create: `src/ModelGuard/Models/CheckCatalogue.cs`
- Test: `tests/ModelGuard.Tests/CheckCatalogueTests.cs`
- Modify: `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` (link the new file)
- Modify (Claude, after the build): `docs/MODELGUARD2-PRD.md` section 8 gets CL-10, SET-01, the DL group, and RM-01/RM-03 moved to 2.0

**Interfaces:**
- Produces:
  ```csharp
  namespace ModelGuard.Models;
  public enum Severity { Info, Warning, Critical }
  public enum FixLevel { Report, Guided, Suggested, Auto }
  public enum CheckLevel { Element, Model }
  public sealed record CheckDefinition(string Id, string Name, string Group, Severity Severity, FixLevel FixLevel, CheckLevel Level);
  public static class CheckCatalogue
  {
      public static IReadOnlyList<CheckDefinition> All { get; }
      public static CheckDefinition? Find(string id);   // exact, case-sensitive ("CL-02")
  }
  ```

Contents of `All`: the 22 checks with "2.0" in PRD section 8 (Id, name, severity and fix level copied from the tables; where the PRD gives two fix levels, use the first), plus CL-10, SET-01, RM-01 (Critical, Suggested), RM-03 (Warning, Suggested), DL-01 File name (Warning, Report, Model), DL-02 Units (Critical, Report, Model), DL-03 Coordinates (Critical, Report, Model), DL-04 Links and imports (Warning, Report, Model), DL-05 Sheet numbers (Warning, Report, Model). MH-01's severity "By type" is stored as Warning. Group = the PRD group name ("Classification and coding", "MMI", "Fire", "Rooms and areas", "Model health", "Coordination and setup", "Setup", "Delivery"). Level is Model only for SET-01 and DL-* (they describe the whole file); every other check lists elements, so it is Element.

- [ ] **Step 1: Write the failing tests**
  ```csharp
  [Fact] public void Ids_AreUnique() => Assert.Equal(CheckCatalogue.All.Count, CheckCatalogue.All.Select(c => c.Id).Distinct().Count());
  [Fact] public void Ids_FollowPattern() => Assert.All(CheckCatalogue.All, c => Assert.Matches(@"^[A-Z]{2,3}-\d{2}$", c.Id));
  [Theory]
  [InlineData("CL-01")] [InlineData("CL-02")] [InlineData("CL-03")] [InlineData("CL-04")] [InlineData("CL-05")]
  [InlineData("CL-07")] [InlineData("CL-08")] [InlineData("MM-01")] [InlineData("MM-02")] [InlineData("FR-01")]
  [InlineData("FR-02")] [InlineData("RM-04")] [InlineData("MH-01")] [InlineData("MH-02")] [InlineData("MH-03")]
  [InlineData("MH-04")] [InlineData("MH-05")] [InlineData("MH-06")] [InlineData("MH-07")] [InlineData("CS-01")]
  [InlineData("CS-02")] [InlineData("CS-03")]
  public void Prd20Check_IsInCatalogue(string id) => Assert.NotNull(CheckCatalogue.Find(id));
  [Fact] public void Cl02_IsCriticalAuto() { var c = CheckCatalogue.Find("CL-02")!; Assert.Equal(Severity.Critical, c.Severity); Assert.Equal(FixLevel.Auto, c.FixLevel); }
  [Fact] public void Fr02_IsCriticalGuided() { var c = CheckCatalogue.Find("FR-02")!; Assert.Equal((Severity.Critical, FixLevel.Guided), (c.Severity, c.FixLevel)); }
  [Fact] public void Mh04_IsInfo() => Assert.Equal(Severity.Info, CheckCatalogue.Find("MH-04")!.Severity);
  [Fact] public void Set01_IsModelLevelCritical() { var c = CheckCatalogue.Find("SET-01")!; Assert.Equal((Severity.Critical, CheckLevel.Model), (c.Severity, c.Level)); }
  [Fact] public void UnknownOrLowercase_IsNull() { Assert.Null(CheckCatalogue.Find("XX-99")); Assert.Null(CheckCatalogue.Find("cl-02")); }
  ```
- [ ] **Step 2:** `dotnet test tests/ModelGuard.Tests --filter "FullyQualifiedName~CheckCatalogueTests"`. Expected: FAIL (does not compile: `CheckCatalogue` not defined).
- [ ] **Step 3:** Implement `CheckCatalogue` as above.
- [ ] **Step 4:** Run the same filter. Expected: PASS. Then the full suite: `Passed: 351 + new`.
- [ ] **Step 5:** Commit: "Check catalogue: IDs, severity and fix level for every 2.0 check".

### Task 2: Check ID mapping

**Builder:** Codex (same work order as Task 1 is fine). **Files:**
- Create: `src/ModelGuard/Models/CheckIds.cs`
- Test: `tests/ModelGuard.Tests/CheckIdsTests.cs`

**Interfaces:**
- Consumes: `CheckCatalogue.Find`, `TfmProblem` (`Models/TfmDiagnosis.cs`), `RoomProblemKind` (`Models/RoomCheck.cs`), `WarningKind` (`Models/WarningKinds.cs`).
- Produces:
  ```csharp
  public enum ParameterRuleKind { Tfm, Mmi, Requirement, RequirementWithCodeList }
  public enum ParameterOutcome { NotFound, Ambiguous, Empty, NotAllowed, NotApproved, ValueProblem }
  public static class CheckIds
  {
      public const string DoorFireRating = "FR-01";
      public const string Setup = "SET-01";
      public static string ForParameter(ParameterRuleKind rule, ParameterOutcome outcome, TfmProblem tfm = TfmProblem.None);
      public static string ForRoom(RoomProblemKind kind);
      public static string ForWarning(WarningKind kind);
      public static IReadOnlyList<string> Covered(ParameterRuleKind rule, bool hasCodeList, bool hasTarget);
  }
  ```

Mapping (this table is the test):

| Rule | Outcome | Check |
|---|---|---|
| any | NotFound, Ambiguous | SET-01 |
| Tfm | Empty | CL-01 |
| Tfm | NotApproved | CL-10 |
| Tfm | ValueProblem + Malformed | CL-02 |
| Tfm | ValueProblem + PartsMismatch / PartMissing | CL-03 |
| Tfm | ValueProblem + Empty | CL-01 |
| Mmi | Empty, NotAllowed | MM-01 |
| Mmi | ValueProblem | MM-02 |
| Requirement | Empty, NotAllowed, NotApproved, ValueProblem | CL-08 |
| RequirementWithCodeList | Empty, NotAllowed, NotApproved, ValueProblem | CL-05 |
| Room | NotPlaced, NotEnclosed, Redundant → RM-04 · NoNumber, DuplicateNumber → RM-01 · NoName → RM-03 | |
| Warning | DuplicateInstances → MH-02 · every other kind → MH-01 | |

Any combination not in the table maps to the rule's main check: Tfm → CL-02, Mmi → MM-01 (for example Tfm + NotAllowed → CL-02). Test it with `ForParameter_UnlistedFallsBackToMainCheck`.

`Covered`: Tfm → CL-01, CL-02, CL-03 (+ CL-10 if `hasCodeList`); Mmi → MM-01 (+ MM-02 if `hasTarget`); Requirement → CL-08; RequirementWithCodeList → CL-05. SET-01 is never in `Covered` (Task 5 always scores it).

- [ ] **Step 1:** Write `[Theory]` tests with one `InlineData` per table row, named `ForParameter_MapsOutcome`, `ForRoom_MapsKind`, `ForWarning_MapsKind`, `Covered_ListsChecks`; plus `EveryMappedId_IsInCatalogue`, which loops over every enum combination and asserts `CheckCatalogue.Find(id) != null`.
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~CheckIdsTests"`. Expected: FAIL (not defined).
- [ ] **Step 3:** Implement with `switch` expressions.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: "Map every rule outcome to a catalogue check ID".

### Task 3: Rules tag their issues

**Builder:** Claude (touches the Revit rules). **Files:**
- Modify: `src/ModelGuard/Models/ModelIssue.cs` (add `CheckId`; `FoldMissing`, `MissingFromCategory`, `CodeListUnavailable` set it)
- Modify: `src/ModelGuard/Rules/IValidationRule.cs` (`RuleResult.Covers`)
- Modify: `src/ModelGuard/Rules/RequiredParameterRule.cs`, `TfmValidationRule.cs`, `MmiValidationRule.cs`, `PropertyRequirementRule.cs`, `DoorFireRatingRule.cs`, `RoomRule.cs`, `RevitWarningsRule.cs`
- Modify: `src/ModelGuard/Services/ModelScanner.cs` (copy `Covers` into `RuleSummary`), `src/ModelGuard/Services/IssueCsvExporter.cs` (add a "Check" column, last, so existing columns and spreadsheets built on them don't shift)
- Test: `tests/ModelGuard.Tests/ModelIssueCheckIdTests.cs`, update `IssueCsvExporterTests.cs`

**Interfaces:**
- Consumes: `CheckIds` (Task 2).
- Produces:
  ```csharp
  public class ModelIssue { public string CheckId { get; init; } = ""; ... }
  public class RuleResult  { public List<string> Covers { get; } = new(); ... }
  public class RuleSummary { public IReadOnlyList<string> Covers { get; init; } = Array.Empty<string>(); ... }
  ```
- `RequiredParameterRule` gets `protected abstract ParameterRuleKind Kind { get; }`; it picks the `ParameterOutcome` where it already picks the problem text (lines 78–91), and `TfmValidationRule` reports `NotApproved` where it finds an unapproved code (around line 134).

- [ ] **Step 1: Write the failing tests** (Revit-free, on `ModelIssue`):
  ```csharp
  [Fact] public void FoldMissing_SetsSetupCheckId()   // a fold of "parameter not found" issues → one issue with CheckId "SET-01" and ElementCount = n
  [Fact] public void CodeListUnavailable_IsSetup() => Assert.Equal("SET-01", ModelIssue.CodeListUnavailable("TFM classification", "TFM", "x.csv", "missing", 3).CheckId);
  [Fact] public void CsvExport_LastColumnIsCheck()    // header ends with ";Check" and a CL-02 issue's row ends with ";CL-02"
  ```
- [ ] **Step 2:** Run. Expected: FAIL (`CheckId` not defined).
- [ ] **Step 3:** Implement the properties, then tag every `new ModelIssue` in the rules with `CheckIds.*` and fill `result.Covers` in each rule (DoorFireRating: FR-01; Rooms: RM-01, RM-03, RM-04; Warnings: MH-01, MH-02; parameter rules: `CheckIds.Covered(...)`).
- [ ] **Step 4:** Run the full suite and the build. Expected: all pass, `0 Error(s)`. `grep -n "new ModelIssue" src/ModelGuard/Rules/*.cs` shows `CheckId =` next to every hit.
- [ ] **Step 5:** Commit: "Every issue carries its catalogue check ID".

### Task 4: Health score

**Builder:** Codex. **Files:**
- Create: `src/ModelGuard/Models/HealthScore.cs`
- Test: `tests/ModelGuard.Tests/HealthScoreTests.cs`

**Interfaces:**
- Consumes: `Severity` (Task 1).
- Produces:
  ```csharp
  public sealed record CheckTally(string CheckId, int InScope, int Failing, int Accepted = 0);
  public sealed record ScoreResult(int? Score, int Threshold, bool Passes, int Critical, int Warning, int Info);
  public static class HealthScore
  {
      public static int Weight(Severity severity);   // Critical 5, Warning 2, Info 0
      public static ScoreResult Compute(IReadOnlyList<CheckTally> tallies, Func<string, Severity> severityOf, int threshold);
  }
  ```
Rules: p = clamp((InScope − Failing + Accepted) / InScope, 0, 1). Tallies with InScope 0 or weight 0 are left out of the score. Score = round-half-away-from-zero(100 × Σ w·p / Σ w), in decimal; capped at 99 while any scored tally has an open finding (added after review: 1 failure in 200 must not show 100). Nothing scored → `Score` null and `Passes` false. The Critical/Warning/Info counts are open findings: max(Failing − Accepted, 0), summed by severity, Info included.

- [ ] **Step 1: Write the failing tests**
  ```csharp
  [Fact] public void OneCriticalCheck_TenPercentFailing_Is90()      // ("CL-02",100,10) Critical → Score 90, Critical 10
  [Fact] public void WeightsBySeverity()                             // Critical (10,5) + Warning (10,0) → 64  (4.5/7)
  [Fact] public void InfoIsCountedNotScored()                        // Info (10,10) + Critical (10,0) → Score 100, Info 10
  [Fact] public void EmptyScope_IsLeftOut()                          // Critical (0,0) + Warning (10,5) → 50
  [Fact] public void Accepted_CountsAsPassing()                      // Critical (10,4,4) → 100, Critical 0
  [Fact] public void MoreFailingThanScope_ClampsToZero()             // Critical (10,12) → 0
  [Fact] public void NothingScored_ScoreIsNull()                     // [] → Score null, Passes false
  [Theory] [InlineData(89,false)] [InlineData(90,true)]
  public void Threshold_Decides(int score, bool passes)              // one Critical tally built to give `score`, threshold 90
  ```
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~HealthScoreTests"`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: "Health score from PRD section 7".

### Task 5: Tallies from a scan

**Builder:** Codex (after Task 3 is merged into the worktree). **Files:**
- Create: `src/ModelGuard/Models/CheckTallies.cs`
- Test: `tests/ModelGuard.Tests/CheckTalliesTests.cs`
- Modify (Claude): PRD section 7: "Model-level checks count as one element in scope: failing if any finding is open."

**Interfaces:**
- Consumes: `ModelIssue.CheckId`, `ModelIssue.ElementCount`, `ModelIssue.IsModelCheck`, `RuleSummary.Covers`, `RuleSummary.ElementsChecked`, `CheckCatalogue` (Level), `CheckTally`.
- Produces: `public static IReadOnlyList<CheckTally> CheckTallies.From(IReadOnlyList<RuleSummary> summaries, IReadOnlyList<ModelIssue> issues, Func<string, bool> isEnabled);`

Rules: for every enabled ID in any `Covers`, InScope = the largest `ElementsChecked` among the summaries that cover it. Failing = the number of distinct `ElementId`s among its element issues, plus `ElementCount` of each folded issue (`IsCategoryIssue`). Model-level checks (catalogue Level Model, SET-01 included) get InScope 1 and Failing 1 if any issue has that ID, else 0. SET-01 is always present. An issue whose ID is in no `Covers` still produces a tally (InScope = Failing), so nothing found is ever dropped.

- [ ] **Step 1: Write the failing tests**
  ```csharp
  [Fact] public void CoveredCheckWithNoIssues_PassesFully()     // TFM covers CL-01..03, 50 checked, 0 issues → three tallies (50,0)
  [Fact] public void SameElementTwiceInOneCheck_CountsOnce()    // two CL-02 issues on element 7 → Failing 1
  [Fact] public void FoldedIssue_CountsEveryElement()           // one CL-01 folded issue, ElementCount 300 → Failing 300
  [Fact] public void SetupIssue_ScoresAsFailedModelCheck()      // one SET-01 issue → ("SET-01",1,1)
  [Fact] public void SetupAlwaysPresent()                       // no issues → ("SET-01",1,0)
  [Fact] public void DisabledCheck_IsLeftOut()                  // isEnabled("CL-03") false → no CL-03 tally
  [Fact] public void UncoveredIssue_StillTallied()              // a "MH-02" issue with no summary covering it → ("MH-02",1,1)
  ```
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~CheckTalliesTests"`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run. Expected: PASS.
- [ ] **Step 5:** Commit: "Count pass rates per check from a scan".

### Task 6: Ruleset section in the settings

**Builder:** Codex. **Files:**
- Modify: `src/ModelGuard/Models/ValidationSettings.cs` (new `Ruleset` property, `Normalize`, `Validate`)
- Test: `tests/ModelGuard.Tests/RulesetSettingsTests.cs`
- Modify (Claude, after the build): `docs/SETTINGS.md` (a "Ruleset" section), `docs/examples/example-project.modelguard.json` (a commented example)

**Interfaces:**
- Consumes: `CheckCatalogue`, `Severity`.
- Produces:
  ```csharp
  public class RulesetSettings
  {
      public string Name { get; set; } = "";
      public int ScoreThreshold { get; set; } = 90;
      public Dictionary<string, CheckOverride> Checks { get; set; } = new();
      public bool IsEnabled(string checkId);          // override ?? true
      public Severity SeverityOf(string checkId);     // override ?? catalogue default ?? Warning
  }
  public class CheckOverride { public bool? Enabled { get; set; } public Severity? Severity { get; set; } }
  // ValidationSettings: public RulesetSettings Ruleset { get; set; } = new();
  ```
JSON shape:
```json
"Ruleset": { "Name": "Demo project", "ScoreThreshold": 90, "Checks": { "MH-04": { "Severity": "Info" }, "CL-03": { "Enabled": false } } }
```
`Validate()` adds, with these exact texts: `Ruleset.Checks.<id>: unknown check ID.` and `Ruleset.ScoreThreshold: must be 0–100, was <n>.` `Normalize()` replaces a null `Checks` with an empty dictionary and drops null overrides. The existing `MergeInto` already merges objects key by key.

- [ ] **Step 1: Write the failing tests**
  ```csharp
  [Fact] public void Defaults_AreThreshold90_AllEnabled()
  [Fact] public void Override_ChangesSeverity()                 // {"Checks":{"MH-04":{"Severity":"Critical"}}} → SeverityOf("MH-04") Critical
  [Fact] public void LowercaseSeverity_Parses()                 // "severity": "warning"
  [Fact] public void UnknownCheckId_IsNamedProblem()            // "CL02" → Validate() contains "Ruleset.Checks.CL02: unknown check ID."
  [Fact] public void ThresholdOutOfRange_IsNamedProblem()       // 120 → "Ruleset.ScoreThreshold: must be 0–100, was 120."
  [Fact] public void ProjectOverride_MergesWithGlobalChecks()   // global disables CL-03; project sets MH-04 Info → both apply
  [Fact] public void MissingRulesetSection_KeepsOldFilesValid()  // the example-project example parses and Validate() has no Ruleset problems
  ```
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~RulesetSettingsTests"`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the full suite. Expected: PASS, including every existing `ValidationSettingsTests`.
- [ ] **Step 5:** Commit: "Ruleset section: enable checks, override severity, score threshold".

### Task 7: Score in the dashboard data

**Builder:** Codex. **Files:**
- Modify: `src/ModelGuard2/Dashboard/DashboardData.cs`
- Test: `tests/ModelGuard.Tests/DashboardDataTests.cs` (add cases)

**Interfaces:**
- Consumes: `CheckTallies.From`, `HealthScore.Compute`, `RulesetSettings`.
- Produces: `DashboardInput` gains `RulesetSettings Ruleset` (last parameter, default `new()`); `DashboardModel` gains `ScoreRow Score` and `List<CheckRow> Checks`; `IssueRow` gains `string CheckId, string Severity`.
  ```csharp
  public sealed record ScoreRow(int? Score, int Threshold, bool Passes, int Critical, int Warning, int Info);
  public sealed record CheckRow(string Id, string Name, string Group, string Severity, string FixLevel, int InScope, int Open);
  ```
`Checks` is sorted by severity (Critical first), then by Open (descending), then by Id. Added during the build: no score unless an element-level, weighted check had something in scope (otherwise SET-01 alone makes an empty scan score 100), and `IssueRow.Key` stays the issue's index in the full scan, because `DashboardWindow` looks keys up there to select and fix.

- [ ] **Step 1:** Tests: `Build_FillsScore` (a scan with 10 TFM elements, 1 CL-02 issue → Score 90, Critical 1), `Build_ChecksSortedBySeverityThenOpen`, `Build_DisabledCheckHidden`, `Json_HasScoreAndChecks` (`ToJson` contains `"score":` and `"checks":`).
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~DashboardDataTests"`. Expected: FAIL.
- [ ] **Step 3:** Implement. Disabled checks: drop their issues and tallies inside `Build`.
- [ ] **Step 4:** Run the full suite. Expected: PASS.
- [ ] **Step 5:** Commit: "Dashboard data carries the health score and per-check rows".

### Task 8: Show it, and keep the last valid ruleset

**Builder:** Claude. **Files:**
- Modify: `src/ModelGuard2/UI/DashboardWindow.xaml.cs` (pass `settings.Ruleset`; keep the last settings that loaded and validated; on failure show the error and scan with the last valid one)
- Modify: `src/ModelGuard2/Web/dashboard.html` (score card: score / 100, "passes at <threshold>", three severity counts that filter the list on click; check list grouped by check ID; an error banner for an invalid ruleset that names the field or line)
- Modify: `src/ModelGuard/UI/ModelGuardWindow.xaml.cs` only if 1.0 stops building (it ignores the new data)

- [ ] **Step 1:** Implement. The error banner shows the `Validate()` text or the JSON error message (System.Text.Json messages already carry `LineNumber`).
- [ ] **Step 2:** Build, run the full suite. Expected: all green.
- [ ] **Step 3:** `deploy.ps1` (Revit closed). **You:** run the M1 test steps below.
- [ ] **Step 4:** Commit: "Dashboard shows the health score; an invalid ruleset keeps the last valid one".

**Revit test steps for Gustav (M1):**
1. Open ClientModel and run ModelGuard 2.0. The score card shows a score, "passes at 90" and three counts. Click "critical": only critical rows remain.
2. Export CSV to `docs/baseline/m1-after.csv`. Claude compares it with `m1-before.csv`: the same rows apart from the new Check column.
3. In the project file, add `"Ruleset": { "Checks": { "CL-03": { "Enabled": false } } }` and scan: CL-03 disappears and the score changes.
4. Change it to `"CL03"` and scan: a banner names `Ruleset.Checks.CL03`, and the results from step 3 stay.
5. Remove a closing `}`: the banner names the line, and the last valid results stay.
6. Open ModelGuard 1.0: it works as before.

### Task 9: M1 gate

- [ ] **Step 1:** `verification-before-completion`: full suite, build, and the CSV comparison from step 2 above.
- [ ] **Step 2:** `codex-review` of `master..mg2/m1-engine` and Claude `code-review` (high). Fix the confirmed findings and re-run the tests.
- [ ] **Step 3:** Update `docs/STATUS.md` (M1 done, test count) and record the M1 counts in `docs/SCAN-BASELINE.md`.
- [ ] **Step 4:** Lesson: the rule/score split (Concept → Revit example → `CheckTallies` and `HealthScore` → why it makes the score testable without Revit), then 3 questions. Wait for the answers.
- [ ] **Step 5:** `finishing-a-development-branch`: merge into `master` after Gustav approves.
- [ ] **Step 6:** Start M2: write `docs/superpowers/plans/<date>-modelguard-2-m2-pane.md` with `writing-plans`, beginning with the M2.1 spike.
