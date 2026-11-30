# Change report: fix note on the orchestration review — report in one commit, fire class routing, worksharing postponed

**Date:** 2026-10-27 · **Branch:** `mg2/m3-fix` @ `<this commit>` · **Built by:** Cline (acting as O, documents only)
**Fix note for:** `25786d9` ("Agent orchestration reviewed") and `4e5ce23` ("Give every big change a report").

## 1. What this change does

Gustav reviewed the two orchestration commits and sent five corrections. Four are contradictions or wrong routing in the
documents an orchestrator and every agent work from; the fifth is a product decision — **worksharing is postponed**, and
ModelGuard is built for one user first. Without this fix note an agent would follow a plan that asks for one commit and
a report in a second one, the fire-class format would sit in the wrong milestone row, and the M3 gate would depend on a
workshared test model that does not exist. No product code, no test and nothing in the write path changes: the code that
already handles a borrowed view and a borrowed element stays exactly as it is.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | no | – |
| Tests (`tests/`) | no | – |
| Docs / plans / orders | **yes** | `AGENTS.md`, both plans, `docs/STATUS.md`, this report |
| Safety path (preview, token, batch, transactions) | **no code** — but which gate checks borrow/ownership changed (M3 gate) | master plan, orchestration plan |
| Build, release, settings format | no | – |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `AGENTS.md` | "Change reports": a big change's report must be in the **same single commit** as the change; the words "or immediately after it" are gone, with the reason written out ("Before you hand in" allows exactly one commit) | The two rules contradicted each other, so every big change would fail its own hand-in check |
| `docs/superpowers/plans/2026-10-27-agent-orchestration.md` | Routing table: ❓ fire class format (Y6) moved from the M4.5 row to the **M4.1 contracts row**; M4.5 now only says it uses the format M4.1 fixes. M3 gate row: no workshared test. Hand-in check step 3: the test count "went up, or stayed the same if the order adds no testable code". Header says the file was revised after a review *and* a fix note. "What changed in this revision": one line per change under a new "Fix note" heading, and the old Y4 bullet is marked as postponed later the same day | FR-02's fire-class comparison needs the format *before* any sample value can use it, so the blocker belongs on M4.1; the hand-in wording now matches `AGENTS.md` word for word; worksharing is no longer a blocker |
| `docs/superpowers/plans/2026-10-26-modelguard-2-build.md` | New section **"Postponed: worksharing (decision 27 Oct)"** listing Y4, WS-01 owner skips and borrowed-view testing, with where the code stands today. M3.0 loses the Y4 prerequisite; the M3 gate loses the workshared test and the "owned by another user" test; the roadmap M3 gate no longer says "borrowed skipped and named"; global constraint WS-01 and the "safety work is never cut" paragraph point at the new section; M3.2 notes why the per-element skip stays; the Y4 to-do is marked postponed | One place now records what waits for a second user, so no gate can fail for it and nothing is silently dropped |
| `docs/STATUS.md` | The M3–M5 orchestration row records the fix note; the M3–M5 "Planned" row no longer says Y4 blocks M3.0 and states the postponement instead | STATUS must not name a blocker that no longer exists |
| `docs/reports/2026-10-27-fix-note-report-and-worksharing.md` | This report | `AGENTS.md`, "Change reports" |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | The report goes in the same commit as the change, and "immediately after" is deleted (Gustav's fix note, via `AGENTS.md`) | Allow two commits and relax "Before you hand in" to "one commit plus its report" | One commit per hand-in is what makes the check cheap; relaxing it costs the orchestrator a second diff to read for every order |
| 2 | The fire-class format (Y6) is a **M4.1** blocker, not M4.5 (Gustav) | Leave it on M4.5 and let M4.1 guess a format | M4.1 would build `FireClass.Parse/Compare` against a guessed format and the collector would be rewritten |
| 3 | Worksharing is postponed; ModelGuard works for one user first (Gustav, 27 Oct) | Keep Y4 as an M3.0/M3 gate blocker and wait for a second user; or delete the worksharing code | If a second user appears, the deferred items are still written down in one section and the per-element skip already survives a borrowed element |
| 4 | The borrowed-view fallback (M2) and the executor's per-element skip stay in the code | Strip them out because they cannot be tested today | Revit refuses an edit on an element another user has borrowed, so without the skip one borrowed element would fail a whole batch |

## 5. Verification

```
dotnet build ModelGuard.sln -c Release
  ModelGuard -> ...\src\ModelGuard\bin\Release\net8.0-windows\ModelGuard.dll
  ModelGuard.Tests -> ...\tests\ModelGuard.Tests\bin\Release\net8.0\ModelGuard.Tests.dll
  ModelGuard2 -> ...\src\ModelGuard2\bin\Release\net8.0-windows\ModelGuard2.dll

Build succeeded.
    1 Warning(s)
    0 Error(s)
```

```
dotnet test ModelGuard.sln -c Release --nologo
Passed!  - Failed:     0, Passed:   557, Skipped:     0, Total:   557, Duration: 618 ms - ModelGuard.Tests.dll (net8.0)
```

```
Select-String -Pattern 'Y4|M3\.6|workshared test' over every tracked .md file
  docs/OPEN-QUESTIONS.md:60                       (1.0 history, 12 Oct: MG-11 preflight note — untouched)
  docs/STATUS.md:78                               (1.0 history section, kept as history — untouched)
  docs/reports/2026-10-27-agent-orchestration-review.md:12, 34, 37, 124  (the record of commit 25786d9 — superseded by this report, not rewritten)
  docs/superpowers/plans/2026-10-26-modelguard-2-build.md:138, 147, 192   (the M3 gate "postponed" note, the new section, the Y4 to-do)
  docs/superpowers/plans/2026-10-27-agent-orchestration.md:43, 120, 136   (the M3 gate row, the historical bullet marked postponed, the fix-note line)
  docs/STATUS.md:14                               (the postponement itself)
```

- Build: `0 Error(s)`, 1 warning (`CS8602` in `src/ModelGuard/UI/ModelGuardWindow.xaml.cs(423)`) — pre-existing, not new.
- Tests: 557 before → 557 after, 0 failed, 0 skipped. Docs only, no testable code added, so the count stays the same.
- ModelGuard 1.0: built in the same solution run (`ModelGuard -> ... ModelGuard.dll`) and its tests are part of the 557.
- In Revit / in the page: not run — no product code changed.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| The old change report still says Y4 blocks M3.0 | `docs/reports/2026-10-27-agent-orchestration-review.md` (section 8) | An orchestrator reads only that report and waits for a workshared model | That report is the record of `25786d9`; this report supersedes the claim, and the orchestration plan's Y4 bullet now says "postponed later the same day" |
| `docs/OPEN-QUESTIONS.md` and the 1.0 history in `STATUS.md` still ask for a workshared test model | `docs/OPEN-QUESTIONS.md:60`, `docs/STATUS.md:78` | A reader treats the 1.0 preflight note as an open M3 task | Both are dated history (12 Oct / 1.0 MVP) and outside this fix note's files; named here so the orchestrator can decide |
| The M3 gate now has no borrow/ownership coverage at all | master plan, M3 gate | A batch touching another user's element in a real workshared project | The executor's per-element skip (SAFE-04) is the behaviour; the evidence is written down under "Postponed: worksharing" |
| WS-01 says the owner is *named*, the executor only skips | master plan, "Postponed: worksharing" row WS-01 | A skipped row in the preview with no owner named | Stated as a known gap in that section; `ParameterFixer.Preflight` already names the owner for single fixes |
| Deleting "immediately after" leaves no rule for a report the orchestrator edits after a merge | `AGENTS.md`, "Change reports" | An orchestrator appends its own report with no rule for it | The one-commit rule is about an agent's hand-in; the orchestrator writes on its own branch and is not handing in to itself |

## 7. What the reviewer must check

1. `AGENTS.md` lines 31–35: the report must be in the same commit, and the words "or immediately after it" appear
   nowhere in the file — searching `AGENTS.md` for "immediately" returns nothing.
2. `docs/superpowers/plans/2026-10-27-agent-orchestration.md` routing table: "fire class format" appears in the M4.1
   row and **not** in the M4.5 row; M4.5 says "Uses the fire class format chosen in M4.1".
3. Same file, "How a milestone runs" step 3: the sentence reads "went up, or stayed the same if the order adds no
   testable code", matching `AGENTS.md` "Done means" point 2. The words "did not go down" survive only in the fix-note
   bullet that records what it replaced — not in the hand-in check itself.
4. Same file, "What changed in this revision": five bullets under the "Fix note" heading (one per change), and the older
   Y4 bullet is marked postponed instead of left as a live blocker.
5. `docs/superpowers/plans/2026-10-26-modelguard-2-build.md`: a section titled "Postponed: worksharing (decision 27 Oct)"
   exists between the M3 gate and M4, and its table has exactly three rows (Y4, WS-01, borrowed-view testing).
6. Same file: the M3 gate line contains no "workshared test" and no "owned by another user" and M3.0 has no Y4
   prerequisite — while the M3.2 line still contains "SubTransaction per element" and "SAFE-04".
7. `docs/STATUS.md` lines 13–14: the M3–M5 row names the postponement and no longer says "Y4 ... blocks M3.0".
8. No file outside the fix note's set changed: the diff for this commit lists only `AGENTS.md`, the two plans,
   `docs/STATUS.md` and this report.

## 8. Not done, and follow-ups

- **This fix note arrived as a message, not as `docs/agent-orders/<ID>.md`,** so it has no order ID and no
  `<ID>.report.md`; this change report is the record instead. If the orchestrator wants a report per order, it should
  give this note an ID retroactively.
- **`docs/OPEN-QUESTIONS.md` (MG-11) and the 1.0 history in `docs/STATUS.md` still mention the workshared test model.**
  They are history and outside this fix note's files; a one-line "postponed" pointer there is a follow-up.
- **The M3 gate now proves one user only.** Borrow and ownership coverage returns when worksharing does; the deferred
  list lives in the master plan's "Postponed: worksharing" section.
- **The old change report's Y4 claims were left as written** — reports are records of the commit they describe, and this
  one supersedes them.

## 9. Evidence

- Commit: this one — "Fix note on the orchestration review: report in one commit, fire class on M4.1, worksharing
  postponed" (5 files: `AGENTS.md`, both plans, `docs/STATUS.md`, this report)
- Branch: `mg2/m3-fix`, one commit on top of `4e5ce23` (no new branch, no merge, no push)
- Tests: none added or changed — `ModelGuard.Tests` 557 passed, 0 failed, 0 skipped
- Build: `0 Error(s)`, 1 pre-existing warning
- Related: `docs/reports/2026-10-27-agent-orchestration-review.md` (the change this is a fix note for)


