# Change report: the new dashboard design (M5.1)

**Date:** 2026-11-04 · **Branch:** `agent/M5.1` @ `3f030cc` · **Built by:** O (Claude, at Gustav's request)

## 1. What this change does

The 2.0 pane gets the design Gustav approved on 4 Nov. The long page with a sidebar becomes four tabs (Overview, Issues,
Breakdown, History). The health score is a tick gauge, the rules are capsule bars in one colour per rule, severity is
shown with signal bars, and cards are frosted glass with a faint grain. Charts animate once after a scan or a tab
change. Nothing the page sends to C# or reads from C# changed, so scanning, isolating, single fixes and batches work as
before.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | `src/ModelGuard2/Web/dashboard.html` |
| Tests (`tests/`) | no | |
| Docs / plans / orders | yes | `docs/agent-orders/M5.1.md`, `M5.1.report.md`, this report |
| Safety path (preview, token, batch, transactions) | **no** | The page still only sends `scan`, `select`, `isolate`, `isolate-next`, `fix`, `fix-batch`, `export`, `settings`, `ready` |
| Build, release, settings format | no | |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| `dashboard.html` styles | Replaced: new tokens, frosted cards, tabs, capsule bars, signal bars, fogged fix panel, toast, CSS animations, reduced-motion rule | The approved design |
| `dashboard.html` markup | Sidebar removed; header + tabs + rule filter; sections moved into four `.mg-panel`s; every element id kept; new: `score-gauge`, `mg-title`, `mg-scrim` | Tabs instead of one long page |
| `dashboard.html` script | `drawGauge` draws capsules; `gaugeTo`/`paintGauge` draw the score gauge; `sevCell` for severity; `showTab`/`goSection` replace the scroll-spy nav; `grow` and the spark line add d3 transitions; `ANIM` flag; scrim click closes the panel; rule colours changed in `dash.colors` | Same data, new drawing |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | Restyle the live page; do not paste the concept page in (Claude) | Replace the page with the concept | The concept lacks typed fixes, isolate, batches and banners |
| 2 | CSS + embedded d3 for motion; no GSAP, no web fonts (Claude, SAFE-06) | Load GSAP / Geist from a CDN | Would be a network call from Revit |
| 3 | Rule colours coral / blue / violet; fire is no longer red (Gustav, design) | Keep red for fire | Red now means only "critical" |
| 4 | Checks table on Overview, wins with Issues (Claude) | Checks on their own tab | The demo loop (score → Fix CL-02 → banner) stays on one screen |
| 5 | No target markers on rule bars (Claude) | The concept's 100/95/90 targets | The ruleset has no per-rule target yet; drawing made-up targets would mislead |

## 5. Verification

```
dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false --no-incremental
    1 Warning(s)
    0 Error(s)
  (CS8602 in src/ModelGuard/UI/ModelGuardWindow.xaml.cs(423,19): ModelGuard 1.0, not touched, present before)
dotnet test ModelGuard.sln -c Release -m:1 -nodeReuse:false
Passed!  - Failed:     0, Passed:   694, Skipped:     0, Total:   694
node --check <the page's two inline scripts>  → no syntax error
every $('id') / getElementById('id') in the script has a matching id in the markup (shell loop, no misses)
```

- Build: `0 Error(s)`, 1 warning, not new.
- Tests: 694 → 694 (the order adds no testable C#).
- In the page: served locally and fed a sample scan through `window.mgReceive` (the M3.4b test hook): all four tabs
  drew, no console errors, fix panel opened, a `batch` message showed the banner, `77 → 84` and one History row; checked
  at 800 px and 380 px wide. Two bugs found and fixed on the way (a squeezed Parameter box in the fix panel; a
  scrollbar flashing in tables during the row animation).
- In Revit: not run. Gate step (checklist in `docs/agent-orders/M5.1.md`).

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| `backdrop-filter` or `:has()` missing in an old WebView2 runtime | fix panel fog | Page behind the panel not fogged, scrim not clickable | Revit 2025 ships a current Evergreen WebView2; panel still opens and closes with × and Esc |
| A chart drawn while its tab is hidden is measured at zero width | Breakdown | Squeezed labels | `showTab` redraws on every tab change |
| Light theme only | whole page | White page in Revit's dark theme | Same as before M5.1; dark theme is a follow-up |
| Grain and blur cost on slow PCs | cards | Laggy scrolling | Grain is one small inline SVG; can be removed in one CSS line |

## 7. What the reviewer must check

1. `dashboard.html`: the `receive` function and every `send({cmd: …})` call are unchanged except the added `ANIM = !RM;` before `dash.load`.
2. `dashboard.html`: every id the old page had is still in the markup (`btn-scan`, `btn-export`, `btn-settings`, `mg-stale`, `mg-batch`, `checks-table`, `issue-table`, `d-*`, `mg-toast`…).
3. `dashboard.html`: no `http` or `https` URL was added (only the existing d3 comment line has one).
4. `dashboard.html`: `prefers-reduced-motion` turns every animation and transition off, and `gaugeTo` paints at once when `RM` is true.
5. `dashboard.html`: `showTab` redraws (`dash.setParams({})`) so Breakdown charts are measured visible.

## 8. Not done, and follow-ups

- `preview.html` (the batch preview window) keeps its old look: a follow-up order can apply the same tokens.
- Revit dark theme: needs the host to tell the page the theme.
- Per-rule delivery targets on the rule bars, once the ruleset has them.

## 9. Evidence

- Commit(s): `3f030cc` M5.1 gives the 2.0 pane the new dashboard design
- Related: `docs/agent-orders/M5.1.md`, `docs/agent-orders/M5.1.report.md`; concept page approved by Gustav on 4 Nov
