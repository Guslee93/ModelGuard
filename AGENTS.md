# Rules for every agent working on ModelGuard

Read this before you change anything. It applies to Claude, Codex, Antigravity agents and any other model.

## What this is

ModelGuard is a Revit 2025 add-in (C# 12, .NET 8) that checks BIM models. Two add-ins live side by side:
`src/ModelGuard` (1.0, must keep working) and `src/ModelGuard2` (2.0, being built). Tests: `tests/ModelGuard.Tests` (xUnit).
The owner is Gustav, an architect learning to code: write plain English, no jargon without a one-line explanation.

## Your job comes from a work order

- Work only on the work order you were given: `docs/agent-orders/<ID>.md`. Its **Files** list, plus your own report
  `docs/agent-orders/<ID>.report.md` and — if the change is big — one change report in `docs/reports/`, is the only set
  of files you may change. If you need another file, stop and write that in your report.
- Work on the branch the order names (`agent/<ID>`), created from the milestone branch it names. Never commit to
  `master`, never merge, never push, never rewrite history.
- When done, write `docs/agent-orders/<ID>.report.md`: what you changed, the exact test and build output lines, the
  output of the two checks below, and anything you were unsure about. Then commit once, with a plain sentence as the
  message.

## Change reports

A change is **big** when any of these is true:

- it touches more than one file;
- it changes anything in the write path, a safety rule (SAFE-01…07), the settings format, or a build/release file;
- it changes `AGENTS.md`, a plan, a work order, or how agents are routed;
- it changes roughly more than 50 lines in total.

For every big change, write `docs/reports/<yyyy-mm-dd>-<slug>.md` from `docs/reports/_TEMPLATE.md` and commit it in the
**same single commit** as the change, on the same branch. It cannot go in a later commit: "Before you hand in" allows
exactly one commit, so a report in a second commit would fail that check. The report is not a summary for Gustav — it is
what the orchestrator checks the work against. Claude reads it at every hand-in and at every gate, and the milestone log
records that it was read.

A small change (a typo, a comment, one variable renamed inside one file) needs no report. Say `no report: trivial` in
the commit body instead, so the orchestrator knows the absence is deliberate.

## Done means

Every order ends the same way:

1. `dotnet build ModelGuard.sln -c Release` → `0 Error(s)` and no new warnings.
2. `dotnet test ModelGuard.sln -c Release` → every test passes and the count went up, or stayed the same if the order
   adds no testable code. A skipped or deleted test is a failure.
3. ModelGuard 1.0 still builds and its tests still pass.

Then one of these, depending on the order's **Order type**:

- **Revit-free order:** new logic has tests written first (red, then green). Revit-free code goes in `Models/`,
  `Dashboard/` or a pure service so it can be unit-tested; Revit API calls stay in thin classes.
- **Revit-side order:** there is no Revit test runner, so unit tests cannot prove the work. The order carries a
  **Gate checklist** instead: the exact in-Revit steps and the expected self-test log lines. Make the code match that
  checklist on paper — name each step, the method that serves it, and what could make it fail. The orchestrator runs
  the checklist in Revit at the gate, and a failure there comes back to you as a fix note.

## Before you hand in

Run both and paste both outputs in the report. They are how the orchestrator knows you stayed inside your order
(replace `<milestone>` with the branch named at the top of the order, e.g. `mg2/m3-fix`):

- `git diff --name-only <milestone>...HEAD` → only the files listed in your order's **Files**.
- `git rev-list --count <milestone>..HEAD` → `1` (exactly one commit).

## If something goes wrong

- You cannot build, or a test you did not touch fails: stop and report it. Do not fix unrelated code to get green.
- You need a file outside your **Files** list: stop and report it. Do not edit it.
- You started on the wrong branch: say so in the report. Do not try to move commits; the orchestrator re-issues the
  order.
- You disagree with the order's design: implement it as written and put the disagreement in the report. Design changes
  go through the orchestrator, not through a diff.

## Never

- Never open, save or sync a Revit model. Only Gustav (or the orchestrator, at a gate) runs Revit.
- Never write to the model outside an approved preview batch (SAFE-01). Every write batch is one TransactionGroup
  named `ModelGuard: <check> (<n> changes)` and is assimilated (SAFE-02). Linked models are read-only (SAFE-05).
  ModelGuard makes no network calls (SAFE-06). Isolation only touches the "ModelGuard" 3D view (SAFE-07).
- Never add a NuGet package, a network call, telemetry, or a file outside the repository.
- Never commit project data: PDFs, `.rvt` files, `docs/baseline/`, anything from a real client model.
- Never use `ElementId.IntegerValue`: use `ElementId.Value` (64-bit).

## Code style

Match the surrounding code: XML doc comments on public members that say *why*, short methods, `record`s for data,
names in full words. UI text in English; every finding names its rule, current value, expected value and why.

## Where things are

- Product spec: `docs/MODELGUARD2-PRD.md`. Master plan and status: `docs/superpowers/plans/2026-10-26-modelguard-2-build.md`,
  `docs/STATUS.md`. How agents are routed: `docs/superpowers/plans/2026-10-27-agent-orchestration.md`.
- The dashboard page is one embedded file: `src/ModelGuard2/Web/dashboard.html` (no build step, no CDN).
