# Change report: the five M3 work orders

**Date:** 2026-10-27 · **Branch:** `mg2/m3-fix` @ `58e7541` (parent) · **Built by:** O

## 1. What this change does

Writes the five M3 work orders from the reviewed M3 plan, so Codex and the Antigravity agents can build the fix loop
without asking back: M3.1 (fix contracts, three providers, scan delta), M3.3a (preview page), M3.3b (approval gate),
M3.2 (batch executor, candidates, modal preview window, host wiring, fix-batch self-test) and M3.4b (Fix button,
banner, delta, History). It also records Gustav's decision to keep FR-01 in M3, adjusts two contracts found while
writing the orders, and starts the milestone log. No code changes.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | no | |
| Tests (`tests/`) | no | |
| Docs / plans / orders | yes | five orders, milestone log, M3 plan, this report |
| Safety path (preview, token, batch, transactions) | **yes** (design only) | M3 plan contracts; M3.2, M3.3b orders |
| Build, release, settings format | no | |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `docs/agent-orders/M3.1.md` | New order, tier X | Contracts and providers come first; everything else compiles against them |
| `docs/agent-orders/M3.3a.md` | New order, tier S | Preview page; runs parallel to M3.1 (no shared files) |
| `docs/agent-orders/M3.3b.md` | New order, tier X, O's contract | The token gate; safety-critical |
| `docs/agent-orders/M3.2.md` | New order, tier S+ | The only writer; safety-critical; gate checklist with 10 lines |
| `docs/agent-orders/M3.4b.md` | New order, tier S | Pane side of the loop |
| `docs/agent-orders/mg2-m3-fix.log.md` | New, empty log | Orchestration plan, "Milestone log" |
| `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md` | `readBackThenRollBack` callback instead of `bool rollBackAfter`; `Approve` takes the whole `PreviewRequest` with `Malformed`, refusal keeps the token open; FR-01 decision recorded | The self-test must read values back before the rollback; a malformed row must refuse, not vanish; a user who typed one bad value can correct it |
| `docs/reports/2026-10-27-m3-work-orders.md` | This report | Big change |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | FR-01 stays in M3 with typed values and Set all — **Gustav** | Wait for M4.1 | — |
| 2 | Refused Apply keeps the token open — Claude | Burn the token on any refusal | A tampered page could retry; it still can't pass the checks, and the token dies on Apply, Cancel, close and rescan |
| 3 | Self-test plants one stale row (OldValue changed before `Open`) to prove a per-row skip — Claude | A real locked element (not available on ClientModel) | Proves the skip path only at step 5, not a Revit refusal at `Commit` |
| 4 | Self-test times every CL-02 row (rolled back), Pass ≤ 60 s — Claude | Measure by hand | Fails the gate if per-row transactions (D4) are slow; that is the intended signal |
| 5 | `BatchMessage` (Revit-free JSON builder) added to M3.2 with tests — Claude | JSON built inline in the host | One more file in the S+ order |
| 6 | The group-failure path and the queued-scan check are proven on paper and by O's full read, not by tests — Claude after review | A Revit test runner | A bug there shows only at the gate or later |

## 5. Verification

```
runner.py review … --resume round 3, feedback: plan changes + all five orders → REVISE (M3-005 high, M3-006/007/008 medium)
runner.py review … --resume round 4 → APPROVED, plan_sha256 37e5a518…18c5
runner.py check … --approval round 5 → "Approval matches the current plan."
Files lists: M3.1 ∩ M3.3a = ∅ (Codex checked the same)
```

| Finding | Disposition |
|---|---|
| M3-005 a group failure after 45 commits would still report 45 applied | Accepted: `Assimilate` status checked; on group failure every Applied row becomes Error, `RolledBack`, Applied 0 |
| M3-006 a Scan queued before a Fix makes the Fix open a token for old-scan issues | Accepted: snapshot before queuing, refusal at the start of the dispatcher call; gate-table row + O reads it |
| M3-007 timing could pass with every row skipped; stale check counted any skip | Accepted: timing records applied/skipped/rolled back; stale row checked by its own row number and value; negative tests |
| M3-008 plan and orders disagreed (sample file, 47 vs 48 rows, BatchMessage) | Accepted: plan synced; M3.2 order authoritative for checklist detail |

- Build / tests: not run — no code changed.
- In Revit: not run.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| M3.2 is large for one S+ order | M3.2 | Hand-in fails twice | Moves up a tier (orchestration "If a hand-in goes wrong") |
| Modal WebView2 | M3.2 | Order stops at its first step | Fallback decided by O |
| Sample data in the pages is hand-made | M3.3a, M3.4b | Page works on sample, not on C#'s JSON | Both JSON schemas are written once in M3.3b/M3.2 and copied verbatim into the page orders |

## 7. What the reviewer must check

1. `M3.3b.md` `PreviewData` schema equals `M3.3a.md` "C# → page" schema field for field.
2. `M3.2.md` `BatchMessage` schema equals `M3.4b.md` "C# → page" schema.
3. `M3.1.md` and `M3.3a.md` Files lists share no file.
4. M3 plan "Contracts" and the orders use the same signatures (`Execute(Document, ApprovedBatch, Action<Document>?)`, `Approve(…, PreviewRequest)`).
5. Every order's Depends on matches the orchestration routing table (M3.3b on M3.1; M3.2 on M3.1 and M3.3b, plus M3.3a for the embedded page).

## 8. Not done, and follow-ups

- Running the orders: create the worktrees and hand them out (orchestration plan, "How a milestone runs" step 2).
- ❓ still open: D4's per-row transactions, measured by the `fix-batch-size` self-test line.

## 9. Evidence

- Related: `docs/reports/2026-10-27-m3-plan.md`, `docs/superpowers/plans/2026-10-27-agent-orchestration.md`.
