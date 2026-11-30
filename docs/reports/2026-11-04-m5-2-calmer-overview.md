# Change report: A calmer Overview, and the page de-slopped (M5.2)

**Date:** 2026-11-04 · **Branch:** `agent/M5.2` @ `bb1e96a` · **Built by:** O (Claude, at Gustav's request)

## 1. What this change does

The Overview says less and breathes more. The empty space in the score card now shows the three checks whose fix would
raise the score most. The gauge is green. Rule cards show one bar, one percentage and one "open" count. Repeated or
decorative parts that made the page look generated are gone: sentences under titles, a duplicate issues table, the
fire-door flow diagram, a status line and a badge that repeated other text, "(s)" plurals. Every change was tried in a
localhost preview with a sample scan and approved by Gustav before it went into the page.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard2/Web/dashboard.html` |
| Tests (`tests/`) | no | page only; no Revit-free logic added |
| Docs / plans / orders | yes | order, report, this file |
| Safety path (preview, token, batch, transactions) | **no** | messages to and from C# unchanged |
| Build, release, settings format | no | |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `dashboard.html` markup | "Most points to gain" block; rule legend → one "open" count; scale rows, summary sentence, rule-notes line, KPI sub-lines removed | Cramped Overview |
| `dashboard.html` JS | `pointsLost`/`drawLost` (score formula of `HealthScore.Compute`); gauge ticks green with a dotted arc; `drawNotes` puts each rule's note in its title tooltip and fixes "(s)" plurals in the scope; `afterReceive` shows History only once a batch exists, for both the WebView and the tester path | Item list approved 4 Nov |
| `dashboard.html` CSS | Rule cards share extra height; a block at the end of the styles hides notes, badge, Biggest-wins card, fire flow, "Issues listed", the ok status line; plain Type/Instance text; no overshoot easing | De-slop list items 3–14 |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | Hide (CSS) instead of deleting the Biggest-wins table and fire flow (Claude, to keep the diff small) | Delete the markup and their draw code | Dead code is drawn and not shown; a later clean-up should remove it |
| 2 | Points to gain computed in the page from the `checks` rows (Claude) | A new field from C# | If `HealthScore.Compute` changes, the page must change too; the comment names it |
| 3 | Keep frosted cards and colour fields (Gustav, after trying them off) | Flat white cards | none |

## 5. Verification

```
dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false --no-incremental
    0 Warning(s)
    0 Error(s)
dotnet test ModelGuard.sln -c Release -m:1 -nodeReuse:false
Passed!  - Failed:     0, Passed:   706, Skipped:     0, Total:   706
```

- Browser preview (localhost, sample scan): every tab drawn, no console errors; both Overview columns equal height;
  History hidden before a batch and shown after; scope "skipped 184 element(s) · 1 view(s)" shown as "184 elements · 1 view".
- In Revit: not run. Gate checklist in the order.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| Hidden parts still drawn | Biggest wins, fire flow | Slightly more work per redraw | Remove in a clean-up order |
| "Biggest wins" link targets | `data-go="wins"`, wins chip in Issues | A link to a hidden card | None left on the Overview; the Issues chip only appears after a wins click, which is now hidden |
| Score formula copied | `pointsLost` | Gains not adding up to 100 − score | Comment points to `HealthScore.Compute` |

## 7. What the reviewer must check

1. No message names or fields sent to or read from C# changed (`send(`, `receive`).
2. `pointsLost` matches `HealthScore.Compute`: weights 5/2/0, `open / in_scope` clamped to 1, checks without scope skipped.
3. The host `message` listener goes through `afterReceive`.

## 8. Not done, and follow-ups

- Delete the hidden markup and draw code (Biggest wins, fire flow, summary sentence's `status` calc).
- Restyle `preview.html` to match.

## 9. Evidence

- Commit(s): `bb1e96a`
- Preview screenshots shown to Gustav in the session of 4 Nov.
