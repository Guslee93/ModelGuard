# Agent orchestration for M3–M5

Agreed 27 Oct 2026, after M2. Revised 27 Oct 2026 after a review and a fix note (see "What changed in this revision").
About 19 tasks are left (M3 7 work orders, M4 7, M5 6). To save Claude tokens, Claude stops building and becomes the
**orchestrator**: it writes work orders, checks what comes back, and runs the gates. Codex and smaller models do the
building. Every agent follows `AGENTS.md` at the repository root.

**Which document wins:** this file decides *who builds what* and *how work is handed over*. The master plan
(`2026-10-26-modelguard-2-build.md`) decides *what a task contains*. Where the two disagree about a tier or an order
number, this file is right; where they disagree about content, the master plan is right.

## Who does what

| Tier | Who | Gets | Never gets |
|---|---|---|---|
| **O** Orchestrator | Claude (Opus), one short session per milestone | Work orders, merging agent branches into the milestone branch, the gate (self-test log, reviews, lesson) | Building code, reading whole files outside a review |
| **X** Codex | claudex-loop runner (`codex-build`, `inspect`) | Revit-free logic and its tests; plan drafts; one inspection per gate | Revit UI work it can't test |
| **S** Small agent | Antigravity agents (fast model), or a Claude Haiku/Sonnet subagent | Mechanical work with an existing pattern to copy: HTML/CSS, collectors like an existing one, docs, extra tests, the pyRevit seed script | Anything in the write path (executor, approval token), safety decisions |
| **S+** Strong agent | Antigravity with its strongest model, or Sonnet | Revit-side classes that follow a written design (e.g. the batch executor) | Changing the design or the safety rules |
| **G** Gustav | You | Revit gate runs (Self-test button), decisions marked ❓, merge OK | Code |

Two orders are safety-critical and get more attention than the rest: the **batch executor** (M3.2) and the
**approval token with its re-validation** (M3.3b). For those two, O writes the contract, and O reads the whole file at
the gate. That is O's one allowed whole-file read — the token decides whether the page can ever write, so its owner
must not be the only author.

## Routing

The **Depends on** column is the authority for ordering; the group letter only says what may run at the same time.
Groups: A (M3 contracts and page), A2 (token, after A's logic), A3 (write path, after A2), B1 (M4 contracts), B2 (M4
collectors, only after B1 has merged), C (M5, independent).

| Task | Tier | Group | Depends on | Notes |
|---|---|---|---|---|
| M3.0 Plan + harden | O writes, X reviews | – | – | Safety-critical: O writes the M3 plan, then Codex review mode checks it against SAFE-01…05 before any order is written |
| M3.1 Fix contracts (`Fixes.cs`, providers CL-02/MM-01/FR-01) | X | A | M3.0 | Pure logic; the 47-rows-2-unticked test from the PRD |
| M3.4a `ScanDelta.Compare` | X | A | M3.0 | Same work order as M3.1 |
| M3.3a Preview page (`preview.html`) | S | A | M3.0 | Copy the dashboard's style; sample JSON in the order |
| M3.3b Approval token + re-validation (C#) | O contract, X builds | A2 | M3.1 | `security-review` by O at the gate; O reads this file in full |
| M3.2 Batch executor | S+ builds, O reviews (`code-review` high) | A3 | M3.1, M3.3b | The only class that writes batches. Revit-side order: gate checklist, no unit tests |
| M3.4b Rescan banner + History entry | S | A3 | M3.2 | Page + host wiring like the existing stale banner |
| M3 gate | G runs, O reads | – | all M3 | Self-test gains a fix-batch line; no workshared test (worksharing postponed — master plan, "Postponed: worksharing"); `code-review` high, two rounds |
| M4.1 Contracts: duplicates, fire class, format repair | X | B1 | – | One order. Collectors cannot compile against contracts that do not exist, so they wait for this to merge. ❓ fire class format (Y6) from Gustav first — FR-02's fire-class comparison needs it |
| M4.2 + M4.3 + M4.7 + M4.8 Exception rules, change-log rows, score accuracy | X | B1 | – | One order (the master plan's merged M4 Codex work) |
| M4.1 Collectors | S | B2 | B1 merged | **At most two orders**: (a) duplicate, fire-class and format collectors plus the shared helper they all use; (b) the small MH/CS/RM collectors. Not one order per check — ten agents on `Rules/` cost more in merges than they save |
| M4.4 Delivery checks in the pane | S | B2 | B1 merged | |
| M4.5 Demo seed script (pyRevit) | S, G runs it | C | – | Independent of B; can start at M4.0. Uses the fire class format chosen in M4.1 for its sample values |
| M4 gate | G runs, O reads | – | all M4 | Seeded counts per check in the self-test; Codex inspection + `code-review` medium |
| M5.1 Visual pass | S (Antigravity, frontend) | C | M4 gate | O runs `impeccable` critique once, S applies it |
| M5.2 HTML report | X | C | M4 gate | |
| M5.3 Performance | G supplies a ~50,000-element model, O measures | – | M4 gate | |
| M5.4 README + portfolio text | S drafts, O `humanizer` pass | C | M5.1 | |
| M5.5 Recording | G | – | M5.1–M5.4 | |
| M5.6 Release | X whole-branch review, O `code-review` high | – | all | |

## How a milestone runs

1. **O** (fresh session): reads this file, the milestone section of the master plan and the last gate's open points;
   writes the milestone's work orders into `docs/agent-orders/` from `_TEMPLATE.md`; creates the milestone branch
   (`mg2/m3-fix`, `mg2/m4-checks`, `mg2/m5-polish`) from `master` and commits the orders there. For M3, M3.0 comes
   first: the safety plan is written and hardened before the M3.1/M3.3a/M3.4a orders exist, because those orders are
   only as good as the plan behind them.
2. **Agents**: each order runs in its own git worktree, so parallel agents never touch the same checkout:
   `git worktree add ".claude/worktrees/<ID>" -b "agent/<ID>" "mg2/<milestone>"`, then open that folder in Antigravity
   (or give it to Codex). Keep the quotes — the repository path contains a space. Remove it when the order is merged:
   `git worktree remove ".claude/worktrees/<ID>"`. Tell the agent only: *"Do docs/agent-orders/<ID>.md. Follow
   AGENTS.md."*
3. **Hand-in check** (O, a few commands per order — this is the whole review for S orders):
   - `git -C ".claude/worktrees/<ID>" rev-list --count "mg2/<milestone>..HEAD"` → `1`.
   - `git diff --name-only "mg2/<milestone>...agent/<ID>"` → only the files in the order's **Files**, plus its report.
   - Build and the full test suite on the branch: `0 Error(s)`, all tests pass, and the test count went up, or stayed
     the same if the order adds no testable code (the wording of `AGENTS.md`, "Done means").
   - Read the order's report and, for a big change, the change report in `docs/reports/` (see `AGENTS.md`). A missing
     report is a failed hand-in, not a note. Skim the diff of the listed files; read code in full only for M3.2 and
     M3.3b.
   Pass → merge `agent/<ID>` into the milestone branch (no squash: the order's commit message is the record). Fail →
   one fix note appended to the order, back to the same agent. A second failure moves the order one tier up (S → S+
   → O).
4. **Gate**: G runs the Self-test in Revit; O reads the JSON, runs the reviews the routing table names, one fix round
   (by X or S), confirms every change report in the milestone was read and acted on, updates STATUS, gives the lesson,
   merges into `master` after G's OK.

## If a hand-in goes wrong

| What happened | What O does |
|---|---|
| Commits on the wrong branch | Do not cherry-pick. Delete `agent/<ID>`, recreate it from the milestone branch, re-issue the order unchanged |
| Agent merged, pushed or rewrote history | Stop. Read `git reflog` and `git branch -vv`, repair locally, re-issue the order with the rule restated |
| Files outside the order's **Files** were changed | Reject. Name them in the fix note. If the file really is needed, amend the order's Files first, then let the agent continue |
| Build green but the order's tests are missing or weakened | Reject. A lower test count, a skipped test or a deleted assertion is a failure, not a pass |
| Two parallel orders touched the same file | Reject the later hand-in. One of them goes to O to reconcile, and the routing table gets a "depends on" note so it cannot happen again |
| Order abandoned halfway | Keep the report as the record, delete `agent/<ID>`, move the order up a tier |

## Milestone log

One line per order, appended to `docs/agent-orders/<milestone>.log.md` when the order is merged. Without it there is no
way to tell whether the tiering is saving anything. The **Report read** column records that O opened the order's report
and, for a big change, the change report in `docs/reports/` — `trivial` if the change was small enough to need none.

```
| Order | Tier | First pass | Opus minutes | Rework rounds | Report read | Note |
|---|---|---|---|---|---|---|
| M3.1 | X | pass | 4 | 0 | yes | 47-row test green first time |
```

## Token rules for the orchestrator

- No building, no whole-file reads outside reviews, no screenshots between gates.
- Work orders carry everything an agent needs (files, interfaces, test names, sample data), so agents don't ask back.
- Reports must paste the build and test summary lines and both hand-in checks; O trusts them only after one re-run on
  merge.
- Model choice in the Claude app: Opus for M3.0 review and the gates, Sonnet for writing orders and merging.

## What changed in this revision (27 Oct)

- Group B split into B1 (contracts) and B2 (collectors): collectors cannot compile against contracts that do not exist.
- M4 collectors capped at two orders, with the shared helper in the first, instead of one order per check.
- The approval token is O's contract and X's implementation; O reads it in full at the gate.
- Y4 (workshared model, second user) is a blocker for M3.0, not a surprise at the M3 gate. *Postponed later the same
  day — see "Fix note" below and the master plan, "Postponed: worksharing".*
- Added the hand-in check, "If a hand-in goes wrong" and the milestone log.
- Worktree paths are quoted and kept under `.claude/worktrees/`; the repository path contains a space.
- Order counts and the M5 owners now match the master plan.

### Fix note (27 Oct, after the review)

One line per change in the fix note for `25786d9`/`4e5ce23`:

- A big change's report goes in the **same single commit** as the change. `AGENTS.md` no longer says "or immediately
  after it", because "Before you hand in" allows exactly one commit per hand-in.
- ❓ The fire class format (Y6) moved from the M4.5 row to the M4.1 contracts row: FR-02's fire-class comparison needs
  it before anything can use it. M4.5 now only says it uses the format M4.1 fixes.
- Hand-in check step 3 now uses the wording of `AGENTS.md`: the test count "went up, or stayed the same if the order
  adds no testable code", instead of "did not go down".
- Worksharing is postponed (Gustav, 27 Oct — ModelGuard is made to work for one user first). Y4 is no longer a blocker,
  the M3 gate no longer tests a workshared model or an element owned by another user, and the master plan collects the
  deferred items under "Postponed: worksharing". The code stays: M2's borrowed-view fallback and the M3.2 executor's
  per-element skip, because Revit refuses an edit on an element another user has borrowed.
- This fix note arrives with a change report in `docs/reports/`, in the same commit.
