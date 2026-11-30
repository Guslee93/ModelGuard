# Milestone log: `mg2/m3-fix`

One line per order, appended when the order is merged into `mg2/m3-fix` (format from
`docs/superpowers/plans/2026-10-27-agent-orchestration.md`, "Milestone log").

Order of work: M3.1 and M3.3a in parallel → M3.3b → M3.2 → M3.4b → gate.

| Order | Tier | First pass | Opus minutes | Rework rounds | Report read | Note |
|---|---|---|---|---|---|---|
| M3.1 | X | fail (sandbox build), then pass | ~15 | 1 (environment, not code) | yes | First run blocked: MSBuild can't start helper nodes in Codex's sandbox — fixed with `-m:1 -nodeReuse:false`. 597 tests (+40). Codex can't commit under the runner, so O committed. Provider keeps the fire settings from `Plan`: callers must reuse that instance |
| M3.3a | S (Minimax) | pass | ~10 | 0 | yes | Page only, no C#. 597 tests unchanged, 0 errors, no new warning. Gate lines 1-7 checked by the agent in a browser (not re-run by the orchestrator). No `innerHTML` at all; element column also shows the parameter name; "Set all" overwrites typed values (as the order says) |
| M3.3b | X (Minimax) | pass | ~10 | 0 | yes | Approval gate, safety-critical; ApprovalGate.cs read in full. 637 tests (+40), 0 errors, no warnings. One `new ApprovedBatch(`. Agent moved its branch onto the new milestone tip after a docs commit landed (no code affected); one of its own tests was wrong first time and was fixed. Judgement calls: duplicate row uses the "not in this preview" text; missing candidate is refused; approved plan keeps plan row order |
| M3.2 | S+ (Minimax) | pass | ~15 | 0 | yes | Batch executor, safety-critical; BatchExecutor, FixCandidates, DashboardHost.FixBatch and PreviewWindow read in full. 659 tests (+22), 0 errors, no new warning. One `new TransactionGroup`. Not run in Revit: gate lines 1-10 open; main risk is a modal WebView2 inside the API call (fallback table is Gustav's call). Judgement calls: type-parameter test uses the target, short "read-only" wording, one existing JSON-count assertion updated (11 to 13) |
| M3.4b | S (Minimax) | pass | ~5 | 0 | yes | Page only, dashboard.html. Browser checks by the agent, not re-run by the orchestrator. One behaviour change beyond the order: a non-busy `status` message now also clears the page's busy state (so a refused Fix cannot leave the pane stuck). `innerHTML` and `http` hit counts unchanged versus mg2/m3-fix |
| M3 gate | O (Claude) | fail, then pass | ~30 | 1 | yes | Revit run 4 Nov 15:24–15:53 on ClientModel, never saved. Preview stayed empty: `PreviewWindow` used `TryGetWebMessageAsString` on object messages; fixed by O in `5398023`. Every other line passed. Findings: CL-02 batch raises CL-11 (+15) and CL-03 (+20); preview footer not sticky |
