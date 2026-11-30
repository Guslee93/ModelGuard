# Milestone log: `mg2/m4-demo`

One line per order, appended when the order is merged into `mg2/m4-demo` (format from
`docs/superpowers/plans/2026-10-27-agent-orchestration.md`, "Milestone log").

Order of work: M4.1 → M4.3 → M4.5 → gate. Test count at the start: 659.

| Order | Tier | First pass | Opus minutes | Rework rounds | Report read | Note |
|---|---|---|---|---|---|---|
| M4.1 | S+ (Minimax) | pass | ~10 | 0 | yes | FR-02 via `FireClass` + `FireRatingComparison`; FR-01 untouched; FR-02 issues after FR-01's. 694 tests (+35), 0 errors. Not run in Revit yet. FR-02 shares FR-01's scope (M4.8 deferred). Also shows in 1.0 (shared rule) |
| M5.1 | O (Claude, on Gustav's request) | pass | ~60 | 0 | yes | New dashboard design in `dashboard.html` only: four tabs, frosted cards, tick gauge, capsule rule bars, signal-bar severity, CSS + d3 motion (no network). Messages to/from C# unchanged. 694 tests, 0 errors. Browser-checked with a sample scan; not run in Revit yet. Taken ahead of M4.3/M4.5 (no shared files) |
| M4.1a | O (Claude, on Gustav's request) | pass | ~20 | 0 | yes | Review fixes for FR-02: typed fix blocked (Guided), "EI1 20" = 20 min, dash-less add-ons and pasted spaces read, CS8602 gone. 706 tests (+12), 0 errors, 0 warnings. Not run in Revit yet |
| M5.2 | O (Claude, on Gustav's request) | pass | ~45 | 0 | yes | Calmer Overview in `dashboard.html` only: "Most points to gain" (page copy of the score formula), green gauge, one count per rule card, de-slop list (notes, badge, Biggest wins, fire flow, status line hidden by CSS; real plurals; History tab after a batch). Every change tried by Gustav in a localhost preview. 706 tests, 0 errors, 0 warnings. Not run in Revit yet. Hidden parts still in the code: clean-up order later |
