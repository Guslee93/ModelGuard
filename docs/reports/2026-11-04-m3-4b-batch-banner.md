# Change report: Fix button, applied-batch banner, delta and History in the pane

**Date:** 2026-11-04 · **Branch:** `agent/M3.4b` @ `d230ca5` · **Built by:** S (Minimax M3.1 Flash)

One report per big change (the definition is in `AGENTS.md`). Write it for a reviewer who has not seen the diff.

## 1. What this change does

ModelGuard 2.0's dashboard pane gains the start and the end of the fix loop. On a check row that can be fixed there is
now a small **Fix n…** button: it sends the request for a batch of every open finding of that check, and it does not
isolate the row when it is pressed. After C# has run the batch, the pane shows what happened: a **banner** ("45 changes
applied · Ctrl+Z undoes all"), the **change** it made — the drop per check and the new score on the score card — the
rows that did **not** go through, and a **History** entry for the batch.

This is a page-only change. C# already sends the message (order M3.2, `BatchMessage.cs`), and the page already knows
which checks can be fixed (order M3.3b, the `fixable` flag on a check row). The page draws what C# sends and asks C#
to work; it never decides what to change and never writes to the model.

Two properties shape the code. First, every value that arrives in a message — the banner text, the element names, the
messages, the undo name — is written with `textContent`, never with `innerHTML`, because a name or a message can
contain text that looks like HTML and it must be shown, not run. Second, the change the banner reports is bound to the
scan it belongs to, so a delta is never left on screen next to a scan that did not produce it.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard2/Web/dashboard.html` (one file, HTML/CSS/JS) |
| Tests (`tests/`) | no | — (no C# in this order, so no test to add; the count stays 659) |
| Docs / plans / orders | yes | `docs/agent-orders/M3.4b.report.md`, `docs/reports/2026-11-04-m3-4b-batch-banner.md` |
| Safety path (preview, token, batch, transactions) | **no** | — (the page asks for a batch; C# still owns the token, the preview and the writes) |
| Build, release, settings format | no | — |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `src/ModelGuard2/Web/dashboard.html` | The whole change: CSS for the banner, the badge, the toggle, the score delta and the History; the matching HTML; and the JS that draws them and sends `fix-batch`. | The order is a page-only order; this is the only file in its Files list. |
| `docs/agent-orders/M3.4b.report.md` | The order's hand-in report. | Required by `AGENTS.md`. |
| `docs/reports/2026-11-04-m3-4b-batch-banner.md` | This report. | Required: the change touches more than one file. |

Inside `dashboard.html`, the parts:

| Part | What it does |
|---|---|
| CSS | `.mg-stale.mg-batch` (green when a batch was applied) and `.is-warn` (amber when nothing was), `.mg-delta.is-warn` (a rise), `.mg-batch-rows` / `.mg-batch-list` (the skipped/failed toggle), `.mg-score-delta` (the `76 → 82` line) and `.mg-fix` (the button). The existing colour tokens are reused; no new colour. |
| HTML | A batch banner and a skipped/failed `<details>` toggle under the status line; a `#score-delta` line in the score card; an empty header cell in the checks table for the Fix button; a `History` card at the end of the page. |
| JS — `fixCheck` | Sends `{cmd:'fix-batch', scan, check, keys}` with the keys of every open finding of that check, and shows the page as busy. |
| JS — `showBatch` | Draws the banner, the skipped/failed rows, the delta and the History entry from the `batch` message. |
| JS — `drawChecks` / `drawScore` | Put the change badge next to the check's open count, and the `before → after` line on the score card. |
| JS — `receive` | The message handler's body moved into a function, with `window.mgReceive = receive;` set before the `if (!host)` early return, and a new `batch` branch. |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | A `status` message whose `kind` is not `busy` ends the page's busy state. | Leaving it to the host's `busy(false)` only (M3.2's host does not send one when a batch is cancelled or refused, so the pane would stay stuck busy). Changing the host instead (outside this order's Files list). | The page stops being busy a moment earlier than the host says. Nothing the user sees is wrong; if the reviewer prefers the gap closed in the host, one line in `dashboard.html` comes out. |
| 2 | The delta is bound to a scan id: it is cleared by the next `data` message from a different scan. | Clearing the delta on any `data` message (the rescan's own `data` arrives *before* the `batch` message, so the delta would never show). A timer (the order does not ask for one). | A delta can survive a scan that is not a batch rescan only if that scan keeps the same id, which C# does not do. |
| 3 | The History is a new `mg-card` section at the bottom of the page. | A tab (the page has no tabs, so the order's "follow the page's existing pattern" points to a section). | The History is below the fold on a small screen; M5.1 is the visual polish pass. |
| 4 | The Fix button sends every open finding of the check, not only the findings the current filter shows. | Sending only the filtered rows. | The batch is the whole check even when the list is filtered. The button's label says how many findings it covers. |
| 5 | The `send` helper is left as it is, so the console shows the message as an object. | Logging JSON, which would make gate line 2 readable at a glance. | The orchestrator has to expand the object in the browser panel; the exact payload was proved with a scratch copy that logs JSON. Changing `send` would change what the existing per-issue fix, isolate, select and export print, and the order says not to change those. |
| 6 | The success banner is green (`mg-stale.mg-batch`), and `applied: 0` switches it to amber (`is-warn`). | Reusing the stale banner's amber for the success case (it would look like a warning). | Only colours; the order names the warning style for `applied: 0` and says nothing about the success colour. |
| 7 | A batch with `applied: 0` has **no** delta at all (`batchDelta = null`). | Showing a delta of zero. | The page says nothing about a change that did not happen, which is what gate line 5 asks for. |
| 8 | The History is in memory only. | Writing it to disk. | The History is lost when Revit closes. The order says so; the CSV change log is M4.3. |

## 5. Verification

```
cmd /d /c "dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false --no-incremental && dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false"
C:\Users\<you>\BIM Guard\src\ModelGuard\UI\ModelGuardWindow.xaml.cs(423,19): warning CS8602: Dereference of a possibly null reference. [C:\Users\<you>\BIM Guard\src\ModelGuard\ModelGuard.csproj]
  ModelGuard -> C:\Users\<you>\BIM Guard\src\ModelGuard\bin\Release\net8.0-windows\ModelGuard.dll
  ModelGuard.Tests -> C:\Users\<you>\BIM Guard\tests\ModelGuard.Tests\bin\Release\net8.0-windows\ModelGuard.Tests.dll
  ModelGuard2 -> C:\Users\<you>\BIM Guard\src\ModelGuard2\bin\Release\net8.0-windows\ModelGuard2.dll
Build succeeded.
    1 Warning(s)
    0 Error(s)
Passed!  - Failed:     0, Passed:   659, Skipped:     0, Total:   659, Duration: 713 ms - ModelGuard.Tests.dll (net8.0)
```

```
git diff --name-only mg2/m3-fix...HEAD
docs/agent-orders/M3.4b.report.md
docs/reports/2026-11-04-m3-4b-batch-banner.md
src/ModelGuard2/Web/dashboard.html

git rev-list --count mg2/m3-fix..HEAD
1
```

```
# gate line 7: the same grep on the milestone and on my file
Select-String -Path <(git show mg2/m3-fix:src/ModelGuard2/Web/dashboard.html) -Pattern 'http'  → 2 matching lines
Select-String -Path src/ModelGuard2/Web/dashboard.html -Pattern 'http'                          → 2 matching lines
NEW lines containing http (not in baseline): 0
LINES gone from baseline: 0
```

```
git grep -n "innerHTML" -- src/ModelGuard2/Web/dashboard.html
src/ModelGuard2/Web/dashboard.html:13:!function(t,n){"object"==typeof exports&&"undefined"!=typeof module?n(exports):"function"=...
```

One hit, line 13: the d3 bundle the page has always carried. The same grep on `mg2/m3-fix` gives the same single
line, so my change adds no `innerHTML` — the new values (banner, names, messages, undo name) are all written with
`textContent`.
```

- Build: `0 Error(s)`, warnings: 1 — the old `CS8602` in ModelGuard 1.0 that the handoff already names. **No new
  warning.**
- Tests: 659 → 659, all passing. No test was changed, skipped or deleted. ModelGuard 1.0 still builds and passes.
- In the page: the browser gate lines 1–5 and 7 were run on scratch copies of the page outside the repository (the
  browser panel cannot type into the developer console, so the copies feed themselves a hand-written sample). The
  copies were deleted and were never in the repository. The evidence is in `docs/agent-orders/M3.4b.report.md`.
- In Revit: **not run.** There is no Revit test runner, and I never open or save a model. This is the orchestrator's
  step at the M3 gate, together with M3.2's gate lines 4–6.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| The page says it is busy and the host never takes it out of busy, if the host's own `busy(false)` is the only way out | `dashboard.html`, the `status` branch of `receive` | The pane stays on "Preparing the fix for …" with every button disabled | Closed by decision 1: a `status` message that is not `busy` ends the busy state. |
| The delta stays on screen next to a scan it does not belong to | `dashboard.html`, `showBatch` and the `data` branch of `receive` | A `−45` badge next to a check whose open count was not changed by a batch | The delta carries the scan id it belongs to and is cleared by the next `data` message from a different scan. |
| A name or a message that looks like HTML is executed | `dashboard.html`, `showBatch` | An alert, or a request for an image in the network log | Every value from a message is written with `textContent`; the page contains no `innerHTML` with data. Checked in the browser with `<img src=x onerror=alert(1)>`: shown as text, no alert, no image request. |
| The page's message shape drifts from what C# reads | `dashboard.html`, `fixCheck` | C# answers "Nothing to fix for CL-02." | The shape was checked against `PageRequest.Parse` (order M3.3b) and `DashboardHost.FixBatch` (order M3.2): `cmd`, `scan`, `check`, `keys`. |
| The batch banner shows a count that does not match what was written | `dashboard.html` vs `BatchMessage.cs` | The banner text differs from C#'s own banner | The page shows C#'s `banner` string as it arrives; it does not build its own count. |

## 7. What the reviewer must check

1. `src/ModelGuard2/Web/dashboard.html`: the Fix button exists **only** on a row whose `fixable` is true, and its
   click handler calls `stopPropagation()` — a row click must not also isolate the row.
2. `src/ModelGuard2/Web/dashboard.html`: the `fix-batch` message carries `scan`, `check` and the keys of **every**
   open finding of that check; compare it with `PageRequest.Parse` and `DashboardHost.FixBatch`.
3. `src/ModelGuard2/Web/dashboard.html`: every value that comes out of a message is written with `textContent`; the
   page has no `innerHTML` with data.
4. `src/ModelGuard2/Web/dashboard.html`: `window.mgReceive` is assigned **before** the `if (!host) { … return; }` line,
   and it is the same function the page registers for messages from Revit — one code path, not two.
5. `src/ModelGuard2/Web/dashboard.html`: a `batch` with `applied: 0` shows the warning style and **no** delta, and a
   `batch` with `applied > 0` shows `−45` on the check row and `76 → 82` on the score card.
6. `src/ModelGuard2/Web/dashboard.html`: the new `status` branch that ends the busy state (decision 1). This is the
   one behaviour that is not in the order; it must not break the existing busy handling of Scan and the per-issue fix.
7. `git diff --name-only mg2/m3-fix...HEAD`: only `src/ModelGuard2/Web/dashboard.html` and the two reports;
   `git rev-list --count mg2/m3-fix..HEAD` is `1`.
8. `grep -n "http" src/ModelGuard2/Web/dashboard.html`: no new hits against `mg2/m3-fix` (SAFE-06).

## 8. Not done, and follow-ups

- The batch itself, the preview window, the approval token and the writes: order M3.2, already merged. This order
  only asks the page for them.
- The CSV change log and a History that survives closing Revit: order M4.3.
- The visual polish of the new banner, the History card and the Fix button: order M5.1.
- Any C# change, including the host sending `busy(false)` when a batch is cancelled or refused: out of scope here
  (see decision 1).

## 9. Evidence

- Commit(s): `<sha> Pane shows a Fix button per fixable check, the applied-batch banner, the delta and a History entry`
- Tests: unchanged at 659 — no test was added, changed, skipped or deleted (the order adds no C#). The browser
  evidence is the gate lines in `docs/agent-orders/M3.4b.report.md`, section 5.
- Related orders / reports: `docs/agent-orders/M3.4b.md`, `docs/agent-orders/M3.4b.report.md`,
  `docs/agent-orders/M3.3b.report.md` (the `fixable` flag), `docs/agent-orders/M3.2.report.md` (the `batch` message),
  `docs/reports/2026-11-04-m3-4b-batch-banner.md`.
