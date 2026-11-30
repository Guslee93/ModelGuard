# Change report: Preview page for fix batches

**Date:** 2026-11-04 · **Branch:** `agent/M3.3a` @ `<commit>` · **Built by:** S (Minimax M3.1 Flash)

One report per big change (the definition is in `AGENTS.md`). Write it for a reviewer who has not seen the diff.

## 1. What this change does

ModelGuard 2.0's milestone 3 is the fix loop: the user clicks **Fix** on a check, sees every proposed change, unticks
what they do not want, and presses **Apply**. This change builds the page that shows that list. It is a single HTML
file, `src/ModelGuard2/Web/preview.html`, embedded in the add-in next to the dashboard.

The page draws a header (`Preview · CL-02 TFM format`), a one-line count ("47 changes proposed · 3 skipped"), a table
with one row per proposed change (tick box, element name and ID, scope, old value, new value, the reason), a greyed
list of the elements that were skipped, and a footer with `Cancel` and `Apply n`. Rows that ModelGuard can fix by
itself ("Auto") show their new value as text. Rows that need a human decision ("Suggested") show an empty text field the
user fills in. A row with an empty value cannot be ticked. The page never writes to the model: it sends `ready`,
`apply` and `cancel` to C#, and C# decides what is allowed.

Two safety properties shape the code. First, every value that arrives from Revit is written with `textContent` or an
input's `value`, never with `innerHTML`, because a parameter value can contain text that looks like HTML and it must
be shown, not run. Second, the `plan` token is echoed back byte for byte, exactly as it arrived, because C# uses it to
match the answer to the plan it handed out.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard2/Web/preview.html` (new), `src/ModelGuard2/ModelGuard2.csproj` (one line) |
| Tests (`tests/`) | no | — (no C# in this order, so no test to add) |
| Docs / plans / orders | yes | `docs/agent-orders/M3.3a.report.md` (new), `docs/reports/2026-11-04-m3-3a-preview-page.md` (new) |
| Safety path (preview, token, batch, transactions) | **yes** | `src/ModelGuard2/Web/preview.html` — the preview page itself; no token, no batch and no Revit write is touched |
| Build, release, settings format | yes | `src/ModelGuard2/ModelGuard2.csproj` — one `EmbeddedResource` line, so the page ships inside the add-in |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `src/ModelGuard2/Web/preview.html` | New file (19 KB). One HTML file with inline CSS and inline JavaScript. Holds the header, the "Set all" bar, the table, the skipped list, the warning line and the footer. | The order asks for one self-contained page: no `<link>`, no `<script src>`, no CDN, so it can be embedded and opened from disk with no build step and no network (SAFE-06). |
| `src/ModelGuard2/ModelGuard2.csproj` | One added line: `<EmbeddedResource Include="Web\preview.html" LogicalName="ModelGuard2.preview.html" />` | Order M3.2 opens the page from the add-in, so it has to travel inside it. The line is placed next to the dashboard's own line. |
| `docs/agent-orders/M3.3a.report.md` | New: the hand-in report for this order. | Required by `AGENTS.md`. |
| `docs/reports/2026-11-04-m3-3a-preview-page.md` | New: this report. | Required because the change touches more than one file. |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | No `innerHTML` anywhere; every cell is built with `createElement` + `textContent`, the table is emptied with `replaceChildren()`. | Clearing the table with `innerHTML = ''`, which the order allows as "fixed markup". | None for safety. The reviewer should expect one grep hit for `innerHTML`, and it is a comment. |
| 2 | The parameter name sits on the muted line under the element name, next to the ID (`352114 · TFM`). | A seventh column for the parameter; or dropping the parameter. | The element column carries one extra piece of text. One line to change if the reviewer wants the column exactly as the order words it. |
| 3 | An empty old value is shown as an empty italic cell, using the dashboard's own `.mg-empty-val` style. | Showing the word "(empty)", as the dashboard's issue list does. | A blank cell where the dashboard would say "(empty)". |
| 4 | "Set all" overwrites every Suggested row, including rows the user filled in by hand. | Only filling the rows that are still empty. | This is what the order says ("it fills every Suggested row's field"). A user who types a value and then presses "Set all" loses their value. |
| 5 | The whole row is disabled while an Apply is in flight (tick boxes and text fields too), not only the two footer buttons. | Only disabling the two buttons, as the order's wording says. | Slightly more than asked. It stops the user editing the plan while C# is checking it. |
| 6 | Outside Revit the page builds its own sample (47 rows, 3 skipped, one HTML-looking value) and logs every message with `console.log('[ModelGuard] would send', msg)`. | No sample, so the page would be blank outside Revit. | The order asks for exactly this sample and exactly this log line, so a tester sees the page in a browser. |
| 7 | `mgReceive` is assigned to the same function that handles messages from Revit (`receive`), so the console route and the Revit route run the same code. | Two separate handlers. | One code path to trust. The order names `window.mgReceive` as the tester's entry point. |

Decisions 1, 3, 4 and 6 are the order's own wording. Decisions 2 and 5 are mine, and are flagged in the hand-in report.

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
Passed!  - Failed:     0, Passed:   597, Skipped:     0, Total:   597, Duration: 807 ms - ModelGuard.Tests.dll (net8.0)
```

```
git status --short
 M src/ModelGuard2/ModelGuard2.csproj
?? docs/MINIMAX-HANDOFF.md
?? explainer/
?? src/ModelGuard2/Web/preview.html
?? video-mockup/
```

```
git diff --name-only mg2/m3-fix...HEAD
docs/agent-orders/M3.3a.report.md
docs/reports/2026-11-04-m3-3a-preview-page.md
src/ModelGuard2/ModelGuard2.csproj
src/ModelGuard2/Web/preview.html

git rev-list --count mg2/m3-fix..HEAD
1
```

```
git grep -n "http" -- src/ModelGuard2/Web/preview.html
(no output)

git grep -n "innerHTML" -- src/ModelGuard2/Web/preview.html
src/ModelGuard2/Web/preview.html:180:    td.textContent = text;                 // never innerHTML: a value may look like HTML.
```

- Build: `0 Error(s)`, warnings: 1, and it is the old one the handoff names (`CS8602` in
  `src/ModelGuard/UI/ModelGuardWindow.xaml.cs`). No new warning.
- Tests: 597 → 597, all passing. No test was changed, skipped or deleted.
- In Revit: not run — there is no Revit step in this order. In the page: all seven gate lines were checked in the
  browser panel with `preview.html` opened from disk; the full evidence is in `docs/agent-orders/M3.3a.report.md`.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| A value that looks like HTML could run as code. | `preview.html`, every cell | An image request or an alert that the page never asked for | Every value goes in through `textContent` or an input's `value`. Checked: the sample's `<img src=x onerror=alert(1)>` produced no image request and no alert. |
| The `plan` token could be altered on the way back, so C# would not recognise the answer. | `preview.html`, the `send` calls | C# refusing a valid answer, or accepting a stale one | The page stores the string as it arrived and sends it back unchanged. Checked: the sent `plan` is the same 32-character string. |
| A row with no value could be applied by accident. | `preview.html`, the tick boxes | An apply message containing an empty value | An empty value means the box is disabled and unticked; typing a value ticks it, clearing it unticks it. Checked in the browser. |
| A change to the page's HTML could break the messages the order fixes. | `preview.html` | The gate lines in the order's checklist | The page is one file with no build step; anyone can open it from disk and repeat the seven checks in minutes. |
| The page grows slow with very long lists (PERF-03). | `preview.html`, `PAGE_SIZE` / `PAGE_OVER` | A slow table with more than 1,000 rows | Above 1,000 rows the table fills 500 at a time behind a "Show 500 more" button. Rows that are not on screen keep their state and are still sent. |

## 7. What the reviewer must check

Specific and checkable. Each line names a file and a claim that can be falsified.

1. `src/ModelGuard2/Web/preview.html`: the file contains no `http`, no `<link>`, no `<script src>` and no CDN, and it
   uses no `innerHTML` at all. Check with `git grep -n "http\|innerHTML\|<link\|<script src" -- src/ModelGuard2/Web/preview.html`.
2. `src/ModelGuard2/Web/preview.html`: the `plan` string is sent back exactly as it arrived. Open the file from disk,
   click Apply, and compare the `plan` in the message with the one in the message that was received.
3. `src/ModelGuard2/Web/preview.html`: a value that looks like HTML is shown as text. Open the file from disk and look
   at the "old value" of the 8th row (Door 108): it reads `<img src=x onerror=alert(1)>` and no image is loaded.
4. `src/ModelGuard2/Web/preview.html`: the page sends `ready` once on load, `apply` with only the ticked rows, and
   `cancel` on Cancel and on Esc. Check the console in the browser with the page open outside Revit.
5. `src/ModelGuard2/ModelGuard2.csproj`: exactly one line was added, and it sits next to the dashboard's line. Check
   with `git diff mg2/m3-fix -- src/ModelGuard2/ModelGuard2.csproj`.
6. `docs/agent-orders/M3.3a.report.md`: section 5 lists the seven gate lines and how each was checked. The reviewer
   should repeat them, not trust them.
7. `git diff --name-only mg2/m3-fix...HEAD` lists exactly four files, and `git rev-list --count mg2/m3-fix..HEAD`
   prints `1`. The order allows no other file and no second commit.
8. Nothing outside the order was touched: `git diff --name-only mg2/m3-fix...HEAD` must not mention `dashboard.html`,
   `Fixes.cs`, `ApprovalGate.cs` or `PreviewMessages.cs`.

## 8. Not done, and follow-ups

- No C# at all in this order, on purpose. The window that shows this page, the token, and the check that decides
  whether an Apply is allowed are order **M3.3b** (`ApprovalGate.cs`) and order **M3.2** (`BatchExecutor.cs`,
  `PreviewWindow.xaml`, the host wiring and the self-test).
- `dashboard.html` is untouched. The Fix button on the pane, the applied-batch banner and the History entry are order
  **M3.4b**.
- The file `docs/MINIMAX-HANDOFF.md` is still untracked. It is not in this order's Files list, so it was left alone.

## 9. Evidence

- Commit(s): `<sha> Preview page for fix batches, embedded in ModelGuard 2.0`
- Tests: 597 passing before and after; the checks for this order are the seven gate lines in
  `docs/agent-orders/M3.3a.md`, worked through in the browser and written up in `docs/agent-orders/M3.3a.report.md`.
- Related orders / reports: `docs/agent-orders/M3.3a.md`, `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md`
  (task M3.3a), `docs/MODELGUARD2-PRD.md` (section 9, "Preview · CL-02 TFM format").
