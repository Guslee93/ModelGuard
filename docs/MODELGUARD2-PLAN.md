# ModelGuard 2.0 plan

ModelGuard 2.0 is a second Revit add-in with the dashboard UI from `design/ModelGuard-dashboard.html`.
ModelGuard 1.0 stays installed and works exactly as before. Both buttons sit on the ModelGuard ribbon tab.

## What is shared and what is new

| Part | 1.0 | 2.0 |
|---|---|---|
| Rules (fire rating, TFM, MMI), scanner, fixer, settings, CSV export | `src/ModelGuard` | same source files, compiled in (not copied) |
| Settings window | `UI/SettingsWindow` | the same window, compiled in |
| Main window | WPF table (`UI/ModelGuardWindow`) | WebView2 window showing the HTML dashboard |
| DLL / add-in ID | `ModelGuard.dll`, `6E1C2B7A-…` | `ModelGuard2.dll`, its own GUID |

A fix to a rule reaches both versions. A change to the 2.0 window never touches 1.0.

## Why WebView2

The design is HTML with D3 charts. Revit 2025 ships WebView2 (Microsoft's Edge browser control) in its own folder, so
the add-in can show the page as designed instead of redrawing every chart in WPF. The page is the view only: it never
talks to Revit. It sends requests ("select this element", "fix with this value") to C#, which runs them through
`RevitDispatcher` as 1.0 does, and the Yes/No confirmation before any change is still a Revit dialog.

## Data

C# turns a scan into the JSON the page reads (`DashboardData`, Revit-free, unit tested).

| Dashboard section | Source |
|---|---|
| Compliance, rule cards | rule summaries + issues |
| Biggest wins | issues grouped by rule, category, type, problem and fix level |
| By category | per-element check results (new, see below) |
| Fire doors | per-door check results with the host wall rating |
| MMI maturity | MMI values of passing elements; target marker only if a target is set (not yet) |
| By floor | the level of each issue's element, looked up after the scan |
| Trend | a history file per model written by 2.0 after each scan |
| Issues (new) | the full issue list with select, "use suggestion" and fix, like 1.0 |
| Accepted exceptions | not in ModelGuard yet: left out of 2.0 for now |

One additive change to shared code: each rule also records every element it checked (id, category, pass/fail,
value, and for doors the wall rating) in `RuleResult.Checked`. 1.0 ignores it, so its behaviour is unchanged; its
tests must still pass.

## Steps

1. Shared: `CheckedElement` record, rules fill `RuleResult.Checked`, `RuleSummary` carries it.
2. `src/ModelGuard2` project: links the shared files, own `App`, command, `.addin`, ribbon button "ModelGuard 2.0".
3. `DashboardData` builder + `ScanHistory` + tests (Codex builds from a spec, Claude reviews and runs the tests).
4. Dashboard HTML: real data in place of the sample, sections without data hidden, new Issues section, a bridge to C#.
5. `DashboardWindow`: WebView2 host, messages to/from the page, scan/select/fix/export/settings.
6. Deploy script installs both add-ins; Codex read-only review; user tests in Revit.

## Settings

Project settings (`<model>.modelguard.json` next to the model) are shared by both versions. The global settings file
sits next to each DLL, so 2.0 has its own copy; `deploy.ps1` starts it as a copy of 1.0's.

## Install and test

Close Revit, then from the repo folder:

```
powershell -ExecutionPolicy Bypass -File scripts\deploy.ps1
```

In Revit, the ModelGuard tab has two panels: **Quality Control → ModelGuard** (1.0) and **Dashboard → ModelGuard 2.0**.

1. Open a model, click ModelGuard 2.0. The dashboard opens and fills in after the scan.
2. Click a rule filter (Fire rating / TFM / MMI): cards dim, tables filter.
3. Click a row in Biggest wins: the Issues list shows only that group.
4. Click an issue: details, TFM parts and "Use suggestion" (TFM) appear. Double-click: the element is selected in Revit.
5. Type or use a suggestion, click Fix…: Revit's Yes/No dialog appears. No changes nothing; Yes writes and rescans.
6. Scan again twice: the Trend section appears from the second scan.
7. Export CSV…, Settings…: as in 1.0.
8. Open ModelGuard 1.0 from its own button: it looks and works as before.

## Later

Accepted exceptions, an MMI target per project phase, and anything else the user changes in the design.
