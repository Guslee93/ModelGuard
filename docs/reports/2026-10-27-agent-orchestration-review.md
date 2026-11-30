# Change report: agent orchestration for M3–M5, revised after review

**Date:** 2026-10-27 · **Branch:** `mg2/m3-fix` @ `25786d9` · **Built by:** Cline (acting as O, documents only)
**Review unit:** `25786d9` (the change) together with this report (a follow-up commit, so the SHA of the pair differs).

## 1. What this change does

The plan that decides which model builds which M3–M5 task (`docs/superpowers/plans/2026-10-27-agent-orchestration.md`)
claimed to be ready to run, but five things in it would have failed in practice: M4 collectors were scheduled in
parallel with the contracts they compile against; the report file that `AGENTS.md` demands was not in any order's
allowed file list; Revit-side orders could never satisfy "tests written first"; nothing checked that an agent stayed on
its branch or touched only its files; and the workshared test model (Y4) that the M3 gate needs was not flagged as a
blocker.

This change fixes those, adds a failure table and a milestone log, and makes the two documents state which one wins
where they disagree. It changes no product code, no test, and nothing in the write path. It also adds a **change
report** convention so every future big change arrives with a document Claude must check.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | no | – |
| Tests (`tests/`) | no | – |
| Docs / plans / orders | **yes** | `AGENTS.md`, `docs/STATUS.md`, `docs/agent-orders/_TEMPLATE.md`, both plans, `docs/reports/` (new) |
| Safety path (preview, token, batch, transactions) | no code — but the **rules** for who may build it changed (M3.2, M3.3b) | orchestration plan |
| Build, release, settings format | no | – |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `AGENTS.md` | Report file added to the allowed file set; "Done means" split into Revit-free and Revit-side; added "Before you hand in" (two git checks), "If something goes wrong" (four rules), "Change reports" (definition of a big change, location, who reads it) | Removes three contradictions that would have cost a round trip per order, and gives the orchestrator a cheap way to police scope and a written artifact to review |
| `docs/superpowers/plans/2026-10-27-agent-orchestration.md` | Header states which document wins; routing table now has Group + Depends on; B split into B1/B2; M4 collectors capped at two orders; token is O's contract + X's build, read in full at the gate; Y4 a M3.0 blocker; hand-in check spelled out as commands and now requires reading the order and change reports; the gate confirms every change report was acted on; the milestone log gains a "Report read" column; new "If a hand-in goes wrong" and "What changed in this revision" | The plan is executable only if dependencies and hand-over rules are explicit; the ordering flaw and the fan-out cost were the two things most likely to waste the milestone, and a report nobody is required to open is wasted work |
| `docs/agent-orders/_TEMPLATE.md` | Added Order type, Depends on, report in Create, Gate checklist for Revit-side orders, branch-creation step, hand-in checks and the change-report line in Steps/Done when, neighbouring-order line in Out of scope | An order is the agent's whole world; anything missing there becomes a question back to the orchestrator |
| `docs/superpowers/plans/2026-10-26-modelguard-2-build.md` | Pointer to the orchestration file; `.claudex/work-orders/` replaced by `docs/agent-orders/`; M4's "one Codex order" restated as two B1 orders; M5.1 and M5.4 builder tags aligned; M3.0 notes the Y4 dependency | Two documents describing two different work-order mechanisms is exactly how an agent ends up editing the wrong file |
| `docs/STATUS.md` | New row "M3–M5 orchestration ✅ Done (27 Oct)"; the planned row now names Y4 as a blocker | Status must not read "planned" once the routing is settled and the branch exists |
| `docs/reports/_TEMPLATE.md` | **New.** Nine sections: what it does, scope, file-by-file, decisions, verification, risks, reviewer checks, not done, evidence | The user's requirement: every big change arrives with a report Claude has to check |
| `docs/reports/2026-10-27-agent-orchestration-review.md` | **New.** This report | – |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | The orchestration plan decides *who builds what*; the master plan decides *what a task contains* | One merged document; master plan as the single source | A tier and a task description could drift again, and an agent gets two orders for one file |
| 2 | Group B split into B1 (contracts) → B2 (collectors) | Keep one parallel group | Collectors would not compile, and every one of them would fail on its first build |
| 3 | M4 collectors capped at two orders | One order per check (the original) | Merge cost and duplicated helpers; with the cap, two collectors may conflict and one goes to O to reconcile |
| 4 | Approval token: O writes the contract, X implements, O reads the file in full at the gate | X owns it end to end; O builds it | If X misreads the contract, the page might write without C# re-validation — the one failure the whole design exists to prevent. Mitigation: O's full read + `security-review` |
| 5 | Revit-side orders are proved by a gate checklist, not by unit tests | Build a Revit test runner first | A Revit-side defect reaches the gate instead of the hand-in. Accepted: a runner would cost more than the milestone |
| 6 | "Big change" is defined by file count, safety/settings/build paths, and ~50 lines, not by judgement | Every commit gets a report; only merges get one | Trivial commits without a report could be read as non-compliance — the `no report: trivial` commit-body line is the escape hatch |
| 7 | Worktrees live at `.claude/worktrees/<ID>`, quoted | `../mg-<ID>` as originally written | The repo path contains a space; unquoted commands break. Worktrees inside the repo are gitignored (`.gitignore` line 10) so they never get committed |
| 8 | M5.1/M5.4 builders changed to S to match the routing table | Keep Claude as builder, change the routing table | The visual pass and README are cheap-tier work by intent; if S produces poor UI, the fix is one re-issue, not a redesign |

## 5. Verification

```
> dotnet build ModelGuard.sln -c Release --nologo
  Build succeeded.
  C:\...\src\ModelGuard\UI\ModelGuardWindow.xaml.cs(423,19): warning CS8602: Dereference of a possibly null reference.
      1 Warning(s)
      0 Error(s)
  Time Elapsed 00:00:09.06

> dotnet test ModelGuard.sln -c Release --no-build
  Passed!  - Failed: 0, Passed: 557, Skipped: 0, Total: 557, Duration: 747 ms

> Select-String -Path 'docs\**\*.md','AGENTS.md' -Pattern 'claudex/work-orders|one order per check|after A'
  (no output — no stale references left)

> git diff --stat            (before the commit)
  AGENTS.md                                     |  45 ++++--
  docs/STATUS.md                                |   3 +-
  docs/agent-orders/_TEMPLATE.md                |  28 ++++-
  docs/superpowers/plans/2026-10-26-...build.md |  14 +-
  docs/superpowers/plans/2026-10-27-...md       | 124 +++++++++++++++------
  5 files changed, 160 insertions(+), 54 deletions(-)
```

- Build: `0 Error(s)`; the one warning (`CS8602`, `ModelGuardWindow.xaml.cs:423`) is pre-existing in ModelGuard 1.0 and
  is not touched by this change.
- Tests: `557` before and after (this change adds no code), all passing, none skipped.
- In Revit: **not run** — no product code changed. The next Revit run is the M3 gate.
- Branch hygiene: `mg2/m3-fix` created from `master` (`eddd433`); the stale `mg2-m1-engine` worktree was removed after
  `git status` showed it clean; `git worktree list` now shows only the main checkout, the M2 worktree and the cleanup
  worktree.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| The routing file and the master plan drift apart again | the two plans | A task with two different tiers in one reading | Both files now name which one wins; the "What changed" list is the place to record the next revision |
| Hand-in checks are a manual step O can skip under time pressure | orchestration §"How a milestone runs" step 3 | An order merged with 2 commits, or an extra file in `git diff --name-only` | The two commands are one paste each; the S-tier review is nothing else, so skipping them leaves no review at all |
| Revit-side work has no automated proof until the gate | M3.2, M3.3b, M4 collectors | A Revit defect found at the gate, after the branch is "done" | Gate checklists must be specific (`_TEMPLATE.md` asks for click paths and expected self-test lines); O reads M3.2 and M3.3b in full |
| The milestone log is defined but no file exists yet | `docs/agent-orders/<milestone>.log.md` | Nobody creates it, so the tiering is never measured | Create `mg2-m3-fix.log.md` with the header row when the first order merges |
| `docs/STATUS.md` says the orchestration is ✅ Done before Codex has reviewed it | `docs/STATUS.md` line 13 | Status contradicts the review outcome | This report is the review input; if the reviewer rejects something, the STATUS row changes with the fix |
| Two "report" mechanisms now exist: `<ID>.report.md` for an order, `docs/reports/<date>-<slug>.md` for a change | `AGENTS.md` | An agent writes one and not the other, or duplicates both | They answer different questions: an order report is the agent's hand-in; a change report is the reviewer's checklist |

## 7. What the reviewer must check

1. `AGENTS.md`: no rule contradicts another. "Files is the only set you may change" must now include the report paths,
   and "Done means" must not require unit tests from a Revit-side order.
2. `docs/superpowers/plans/2026-10-27-agent-orchestration.md`: every row's **Depends on** is satisfiable — no order
   depends on something scheduled later, and no consumer of a type is scheduled before the order that creates it.
3. Same file: the tier of every write-path task. M3.2 must be S+ **with O review**; M3.3b must have O as the author of
   the contract; neither may be S.
4. Same file, "How a milestone runs" step 3: the hand-in commands are correct git for a worktree (`git -C`, the
   three-dot diff) and would actually catch a second commit and a stray file.
5. `docs/superpowers/plans/2026-10-26-modelguard-2-build.md`: the M4 paragraph matches the routing table (two B1
   orders, at most two B2 orders), and no `.claudex/work-orders/` reference survives anywhere in `docs/` or `AGENTS.md`.
6. `docs/agent-orders/_TEMPLATE.md`: a Revit-side order filled in from it is not forced to invent unit tests, and a
   Revit-free order cannot skip them.
7. `docs/reports/_TEMPLATE.md`: section 7 forces falsifiable claims rather than "looks good"; section 5 demands pasted
   output rather than a summary.
8. `docs/STATUS.md` line 13: the claim "work orders not written yet" is true — `docs/agent-orders/` contains only
   `_TEMPLATE.md`.

## 8. Not done, and follow-ups

- **M3 work orders are not written.** Their own process requires M3.0 (the safety plan, then Codex review mode) first;
  writing them now would encode guesses about the preview and approval-token design.
- **No milestone log file yet** — `docs/agent-orders/mg2-m3-fix.log.md` should be created when the first M3 order merges.
- **No Codex review of this change yet.** The plan calls for Codex review mode on M3.0; this change should ride along with
  that review rather than get its own round.
- **Y4 (workshared model, second user) is still outstanding** and blocks M3.0 from closing.

## 9. Evidence

- Commit: `25786d9` "Agent orchestration reviewed: dependencies, hand-in checks and failure rules" (5 files, +160/−54)
- Branch: `mg2/m3-fix`, created from `master` @ `eddd433`
- Test run: `ModelGuard.Tests` — 557 passed, 0 failed, 0 skipped
- Build: `0 Error(s)`, 1 pre-existing warning
- Review input for: M3.0 (Codex review mode) and the gate review of `mg2/m3-fix`