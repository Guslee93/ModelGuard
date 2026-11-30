# ModelGuard UX/UI report and analysis

**Date:** 20 October 2026  
**Scope:** How ModelGuard works today, a UX assessment of the current interface, what a redesign can look like for architects, and what is technically buildable inside Revit 2025.  
**Method:** Full read of the add-in source (`src/ModelGuard/**`), the docs in `docs/`, and the test baseline. Revit API feasibility was checked independently by OpenAI Codex against the installed Revit 2025 API documentation (section 8 marks confidence). Nothing here has been tried in Revit yet; every proposal needs an in-Revit check before it counts as done.

---

## 1. Summary

ModelGuard is technically solid and safe. The rules are correct, the fix workflow cannot change the model by accident, and a scan of a 37,797-element model takes about 2 seconds. The weak part is the interface. Today it is a **developer's table**: an 8-column grid, sentences of text for the summary, a red number for the total, and a status line at the bottom that is easy to miss. It answers "what is wrong, row by row", but not the question an architect asks first: **"How healthy is my model, and where should I start?"**

The redesign should keep every safety rule and the data layer, and change three things:

1. **Show the state of the model before the list.** A health overview with one ring per rule, a category × rule heat map, an MMI maturity bar and a floor-by-floor view. Architects read pictures faster than tables.
2. **Move ModelGuard into a dockable pane** next to Properties, linked both ways to the model: click an issue and the element is selected; select an element in Revit and its issues appear.
3. **Make fixing easy without guessing:** pick allowed MMI values from chips, search the approved TFM list, fix a whole door type at once, and group issues by type so 120 rows become 6 decisions.

All of this is buildable in Revit 2025 with plain WPF and no new libraries. The main work is restructuring the UI code (MVVM) and adding a few numbers to the scan result. Section 9 proposes a five-step roadmap. Each step is small enough to test in Revit on its own.

---

## 2. How ModelGuard works today

### 2.1 What it does

ModelGuard is a Revit 2025 add-in that checks whether the model carries the information a project requires. It has three rules:

| Rule | What it checks | Typical result |
|---|---|---|
| **Door fire rating** | Doors in fire-rated walls (or all doors, or doors matching a type name) must have a fire rating. Values like `NR`, `-`, `Ingen` count as not rated. | "Fire rating is empty. Required because its host wall is fire-rated (EI 60)." |
| **TFM classification** | Elements in chosen categories must have a TFM code; optionally the code must be on the project's approved list. | "'++03=2420.001%AVD.001' is not in the approved TFM code list." |
| **MMI level** | Elements must have an MMI value, and it must be one of the allowed levels (`000`–`700` by default). | "'250' is not an allowed MMI value." |

Settings live in a global JSON file, with an optional project file next to the model that overrides only what differs. A settings editor creates both, and a **Check parameters** button checks them against the open model.

### 2.2 The user journey today

```mermaid
flowchart LR
    A[Click ModelGuard<br/>on the ribbon] --> B[Window opens<br/>and scans]
    B --> C[Read total + rule lines]
    C --> D[Filter by rule]
    D --> E[Pick a row]
    E --> F[Select Element<br/>or double-click]
    E --> G[Type a new value]
    G --> H[Fix Selected…]
    H --> I{Revit dialog:<br/>Apply this change?}
    I -- Yes --> J[One transaction,<br/>automatic rescan]
    I -- No --> E
    J --> E
```

### 2.3 Architecture (relevant for the redesign)

```
Ribbon button ──► LaunchModelGuardCommand ──► ModelGuardWindow (modeless WPF, code-behind)
                                                   │  button clicks never call Revit directly
                                                   ▼
                                            RevitDispatcher ── ExternalEvent ──► Revit API thread
                                                   │
                ┌──────────────────┬───────────────┴────────┬──────────────────┐
                ▼                  ▼                        ▼                  ▼
          ModelScanner       ElementSelector          ParameterFixer      ValidationSettings
          3 rules, read-only select + zoom            Prepare → Confirm   global + project JSON
          ScanResult         (read-only)              → Apply (1 transaction)
```

What matters for the redesign:

- **The data is already UI-friendly.** `ScanResult`, `RuleSummary` and `ModelIssue` are plain objects with no live Revit handles. A new UI can be built on them as they are.
- **The safety layer is separate from the UI.** `ParameterFixer` (the only code that writes) and `FixDecision` (pure checks, unit-tested) don't depend on the window. A redesign doesn't need to touch them.
- **The UI is code-behind.** `ModelGuardWindow.xaml.cs` reads and writes named controls directly and mixes scanning, filtering and fix orchestration in one class. This is the main thing to restructure (section 8.4).
- **What the scan does *not* record yet:** per-category checked counts, the values of elements that *pass* (needed for an MMI distribution), element levels, and scan history. Section 6 lists which infographics need which additions.

---

## 3. Who the user is

| | **Architect (primary)** | **BIM coordinator (secondary)** |
|---|---|---|
| Goal | "Is my part of the model ready for the next delivery? What do I fix first?" | "Does the model meet the BEP? Which discipline or floor is behind?" |
| Thinks in | Floors, rooms, wall and door types, building parts (NS 3451), project phases | Requirements, percentages, deadlines, reports |
| Knows | TFM and MMI as terms from the BEP; often not the exact code rules | The rules in detail; writes the settings |
| Session | Short bursts between design work, with the model in view | Longer review before deliveries and coordination meetings |
| Pain with tables | High: long lists of IDs say little; prefers seeing it in the model | Medium: wants exportable numbers and a picture for the meeting |

**Design target:** the architect should understand the model's state in **5 seconds**, find the most valuable fix in **3 clicks**, and never need to read an element ID.

---

## 4. UX assessment of the current interface

### 4.1 Heuristic evaluation

Scored against Nielsen's ten usability heuristics. Severity: **3** = major problem, fix first; **2** = clear problem; **1** = polish.

| # | Heuristic | Finding in ModelGuard today | Sev. |
|---|---|---|---|
| 1 | Visibility of system status | The overall state is one red number ("42 issue(s)") and text lines. No sense of *proportion*: 42 of 50 elements is very different from 42 of 5,000. Status and fix results appear in small grey text at the bottom, easy to miss. Scanning shows only "Scanning..." in that same line. | **3** |
| 2 | Match with the real world | Columns use developer terms. "Scope" means Type/Instance/Missing, while the header's "scope" means the phase filter, so one word has two meanings. Element IDs get their own column. Floors, building parts and phases, which architects think in, are not shown. | **2** |
| 3 | User control and freedom | Good: confirmation defaults to No, one transaction, Ctrl+Z works. Missing: no way to mark an issue as an **accepted exception** (e.g. a cased opening that doesn't need a rating), so it reappears on every scan. | **2** |
| 4 | Consistency and standards | Two windows with different layouts. Settings is a long scrolling form (900×820) with GroupBoxes. Buttons have no icons. The ribbon button has **no icon** (text only, visible in the ribbon screenshot). It doesn't follow Revit's dark theme. | **2** |
| 5 | Error prevention | Strong. Settings are validated before saving, the fix re-checks element identity, groups, ownership and read-only state, and values are checked against the allowed list or code list *before* writing. | ✓ |
| 6 | Recognition rather than recall | The fix field is free text even when the allowed values are known (MMI: 11 levels by default). The user must remember or guess them and finds out only from an error message. The same goes for the TFM code list. | **3** |
| 7 | Flexibility and efficiency | One fix at a time. With a type parameter, 30 doors of one type appear as 30 rows although one type fix solves all of them. Filtering is only by rule: not by category, floor, type or issue kind. No keyboard flow beyond Enter. | **3** |
| 8 | Aesthetic and minimalist design | Clean but flat: 8 equal-weight columns, a 1250 px window that covers the model, no visual hierarchy between "how bad is it" and "what exactly". Nothing makes it pleasant to open. | **2** |
| 9 | Help users recover from errors | Strong. Messages are specific and actionable ("Element 353816 no longer exists. Click Scan Model to refresh."). | ✓ |
| 10 | Help and documentation | Tooltips on three buttons. No first-run guidance, no explanation of what TFM/MMI rules mean or where the requirements come from. | **1** |

### 4.2 Friction along the journey

| Step | What happens | Friction |
|---|---|---|
| Open | A large floating window opens over the model and scans. | It hides the model the user is working on. Every visit means moving or closing it. |
| Understand | Total in red, three sentences per rule. | No proportion, no "where". The user must read and work it out. |
| Prioritise | Filter by rule, sort columns. | No grouping by type or floor, so there is no obvious "biggest win". |
| Locate | Select Element / double-click → Revit selects and zooms. | Works well. It's one-way though: selecting in Revit doesn't show that element's issues. |
| Fix | Type a value, Fix Selected…, Revit dialog, Yes. | Typing from memory. One row at a time, a dialog every time, and a rescan of the whole model after each fix. |
| Report | Export CSV. | Fine for Excel, but nothing visual to bring to a coordination meeting. |

### 4.3 Strengths to keep

1. **The safety model.** Read-only scan, explicit confirmation, one transaction, Undo. It builds trust and is a selling point. The new UI must keep it visible ("Nothing changes until you confirm").
2. **Honest results.** Missing, invalid and *not verified* are kept apart; no severity is invented (decided in `OPEN-QUESTIONS.md` Q4); codes are never suggested. The infographics must follow the same rule: **show measured facts, not made-up scores.**
3. **Specific messages.** Each issue says why it matters and what to do.
4. **Modeless and fast.** About 2 s on a large model, so "scan again" can be cheap and frequent.
5. **Settings guardrails.** "Check parameters" against the open model is a very good idea; it deserves a better place in the flow.

### 4.4 Top problems, ranked

1. **No overview of model health** (heuristics 1, 8). The single biggest gap for visual learners.
2. **Fixing is typing from memory, one row at a time** (6, 7).
3. **The window competes with the model for space** (4, 8).
4. **The vocabulary is a developer's** (2): IDs, "Scope", raw category names.
5. **No accepted exceptions**, so known deviations become permanent noise (3).
6. **No visual output** for meetings and deliveries.

---

## 5. Design principles for the redesign

1. **Overview first, zoom and filter, then details on demand.** Health picture → affected group → single element.
2. **Facts, not scores.** Every number is a count or a percentage of elements *checked*, with the denominator visible ("212 of 240 walls"). No weighted "health score" unless the project defines the weights.
3. **The model is the main canvas.** ModelGuard docks beside it, and clicking anything shows it in the model.
4. **One decision, many elements.** Group by type and fix the type; batch where the values are the same.
5. **Pick, don't type.** Allowed values as chips, approved codes as a searchable list (the user picks; nothing is pre-selected or suggested).
6. **Safe by design, and visibly so.** Keep the confirm step, but make it quicker: one clear preview of what changes.
7. **Colour is never the only signal.** Every status also has an icon and a word (about 8% of men have some form of colour vision deficiency).
8. **Feel native in Revit.** Follow Revit's light/dark theme, use Revit's spacing and font sizes, and keep it calm. Colour is for status, not decoration.

---

## 6. Infographics: what to show

Each visual answers one question an architect actually asks. The *data* column says whether today's scan already provides it.

| # | Visual | Question it answers | Data | Effort |
|---|---|---|---|---|
| G1 | **Rule health rings** (one donut per rule: ok / issue / missing parameter / not verified) | "How complete is each requirement?" | ✅ Available: `ElementsChecked` and issues per rule | S |
| G2 | **Category × rule heat map** (rows: Walls, Doors, Floors…; columns: Fire, TFM, MMI; cell = % complete) | "Which element types are behind?" | ⚠️ Needs checked count per category (small scan change) | S–M |
| G3 | **MMI maturity bar** (stacked bar of elements per MMI level 000–700, per category, with an optional target line) | "How mature is the model? Are we at the level the BEP asks for this phase?" | ⚠️ Needs values of *passing* elements; the target comes from the project's BEP, set in settings, never assumed | M |
| G4 | **Floor-by-floor strip** (one bar per level, issues per floor) | "Which floor should I work on?" | ⚠️ Needs `Element.LevelId` per issue (cheap to read) | M |
| G5 | **Fire door flow** (rated walls → doors in them → rated / missing / not rated) | "Are the fire doors in my rated walls covered?" | ✅ Mostly available from the rule note and issues | S |
| G6 | **Top fixes by impact** ("Door type *M_Single-Flush 900×2100*: 18 doors missing fire rating, one type fix") | "What single action helps most?" | ✅ Available: group issues by type and parameter scope | S |
| G7 | **Trend sparkline** (issues per rule over the last scans) | "Are we getting better before the delivery?" | ❌ Needs a scan-history file next to the model (same pattern as project settings) | M |
| G8 | **TFM coverage by building part** (NS 3451 parts, e.g. 23 Yttervegger, 24 Innervegger) | "Which building parts are classified?" | ❌ Needs a parser for the project's TFM format (`++03=2420.001%AVD.001`). The format is project-specific, so it must be configurable | L |
| G9 | **In-model colouring** (issue elements highlighted in the 3D view) | "Show me where." | Selection works today; see section 8.2 for options | M–L |

**Recommended first set:** G1, G5, G6 (no scan changes), then G2 and G4, then G3 and G7. G8 and G9 are larger features to plan separately.

### 6.1 How the numbers must be computed (honesty rules)

- **% complete per rule** = elements checked with no issue for that rule ÷ elements checked by that rule. A category-wide "parameter missing" issue counts as all its elements.
- Never sum across rules into one number; an element can fail two rules. If an overall figure is wanted, use **"elements with at least one issue"** and say so.
- **Not verified** (code list unreadable) is its own grey segment, never counted as ok or as an error.
- Show the scan scope on every visual ("Phase: New Construction · Main model + primary options · 3 linked models not scanned").
- **No severity colours by rule** until projects define severity (Q4). Colours show *state* (ok / issue / missing / not verified), not importance.

---

## 7. Proposed UI concept

### 7.1 Overall layout: a dockable "Model Health" pane

ModelGuard moves from a floating window into a **dockable pane** (like Properties or Project Browser). The user can dock it right, float it on a second screen, or tab it with Properties. The ribbon button shows or hides it and runs a scan.

The pane has three levels: **Overview → Issues → Detail**. All numbers in the sketches below are examples, not results from a real model.

**Level 1: Overview (the first thing the user sees)**

```
┌─ ModelGuard ──────────────────────────── ⟳ Scan  ⚙ ┐
│ ClientModel · scanned 14:32 · 2.1 s            │
│ Phase: New Construction · Main + primary options   │
├────────────────────────────────────────────────────┤
│   ◔ 88%         ◑ 64%          ◕ 97%               │
│  Fire rating    TFM            MMI                 │
│  31 of 35 doors 410 of 640     2 344 of 2 410      │
│  4 issues       230 issues     66 issues           │
├────────────────────────────────────────────────────┤
│ By category          Fire     TFM      MMI         │
│ Walls                 –      ███▒ 71%  ████ 98%    │
│ Doors               ███▒ 88% ██▒▒ 52%  ████ 96%    │
│ Floors                –      ████ 90%  ████ 99%    │
│ Windows               –      █▒▒▒ 31%  ███▒ 85%    │
├────────────────────────────────────────────────────┤
│ Biggest wins                                       │
│ ▸ Door type Single-Flush 900x2100                  │
│   18 doors · TFM empty · one type fix        [Fix] │
│ ▸ Window type Fixed 1200x1500                      │
│   42 windows · TFM empty · one type fix      [Fix] │
│ ▸ 4 doors in EI 60 walls without a rating   [Show] │
├────────────────────────────────────────────────────┤
│ By floor   U1 ▂  01 █  02 ▅  03 ▃  04 ▁  Roof ·    │
└────────────────────────────────────────────────────┘
```

Clicking a ring, a heat-map cell, a "biggest win" or a floor bar opens Level 2, already filtered to that selection.

**Level 2: Issues (grouped, not flat)**

```
┌─ ‹ Overview   TFM · Doors ─────────────── 🔍 filter ┐
│ Group by: [Type ▾]   Show: [All ▾]  Floor: [All ▾]  │
├────────────────────────────────────────────────────┤
│ ▾ Single-Flush 900x2100 (type)       18 doors       │
│     TFM empty                                       │
│     [Select all 18 in model]   [Fix type…]          │
│ ▸ Double-Glass 1800x2100 (type)       6 doors       │
│ ▸ Instance values (each door)        28 doors       │
│ ▸ Parameter missing on all Curtain doors  ⓘ         │
├────────────────────────────────────────────────────┤
│ 52 doors with TFM issues · 3 accepted exceptions    │
└────────────────────────────────────────────────────┘
```

**Level 3: Detail and fix (inline, no free typing where values are known)**

```
┌─ Single-Flush 900x2100 · TFM ──────────────────────┐
│ ● TFM is empty on this door type (18 doors, 3 floors)│
│ Why: TFM is required for Doors in this project.     │
│                                                     │
│ New TFM code                                        │
│ ┌──────────────────────────────────────┐            │
│ │ 🔍 search approved codes…             │  (list of  │
│ └──────────────────────────────────────┘  412 codes) │
│                                                     │
│ This changes the TYPE: all 18 doors get the value.  │
│ [Preview in model]        [Apply…]                  │
│ Nothing changes until you confirm. Undo: Ctrl+Z.    │
│                                                     │
│ ☐ Accept as exception (with a note)…                │
└─────────────────────────────────────────────────────┘
```

For MMI, the input is a row of **chips** (`000 100 200 300 350 400 450 500 600 650 700` by default) taken from the project's allowed values, so a wrong value can't be entered at all.

### 7.2 Two-way link with the model

- **Click an issue or a group → select in Revit** (exists today) and, for groups, select all elements of the group.
- **Select in Revit → the pane shows that element's issues** across all rules. Possible with `UIApplication.SelectionChanged`, available since Revit 2023 (section 8.2).
- **"Show in model"** isolates or highlights the group (options and trade-offs in section 8.2).

### 7.3 Accepted exceptions

A small but important feature for trust: the user can mark an issue as **accepted** with a short note ("Cased opening, no closure required, ref. fire consultant 12.10"). Exceptions are saved next to the project settings, identified by the element's `UniqueId`, rule and parameter. They are shown greyed out, counted separately in the rings, and exported. This replaces settings workarounds for one-off deviations.

### 7.4 Settings, redesigned

The current long form becomes a **step-by-step setup with live feedback**:

```
┌─ Project requirements ─────────────────────────────┐
│ ① Where       This model only ◉   All models ○      │
│ ② What        Phase · Existing ☑ Demolished ☐ …     │
│ ③ Rules                                            │
│   [■] Door fire rating   Doors in rated walls  ✓ found on 35/35 doors │
│   [■] TFM                Walls Doors Floors…   ⚠ missing on Windows   │
│   [■] MMI                000 … 700             ✓ found everywhere      │
│ ④ Review      3 rules · 4 categories · 0 problems  [Save and scan] │
└────────────────────────────────────────────────────┘
```

"Check parameters" runs automatically when a rule card opens, so the user sees ✓/⚠ next to each rule instead of clicking a separate button.

### 7.5 Health report export (for meetings)

Next to CSV, a **one-page visual report** (HTML that prints to PDF): model name, scope, date, the rings, the heat map, the floor strip, the top 10 groups and the accepted exceptions. This gives the coordination meeting a picture instead of a spreadsheet. HTML is generated as a file and opened in the user's browser, so no browser component is needed inside Revit.

### 7.6 First run and empty states

- **First run:** a three-card intro ("What ModelGuard checks · Nothing changes without your OK · Set up your project's rules") with a button to the settings check.
- **All clear:** a calm green state ("All 2,410 elements meet the 3 rules · scanned 14:32") rather than an empty table.
- **Not set up:** "TFM parameter not found in this model. Set the parameter name, or add it to the project" with a button, instead of 3,000 rows.

---

## 8. What is possible and buildable

### 8.1 UI technology options

| Option | What it is | Pros | Cons / risk | Verdict |
|---|---|---|---|---|
| **A. WPF, hand-drawn charts** | Rings, bars and heat maps as WPF `Path`/`Rectangle` in small custom controls | No new dependencies, full style control, works with Revit's theme, easy to test | Interaction and accessibility must be built; thousands of shapes would be slow (not needed here) | **Recommended** |
| B. WPF + chart library | OxyPlot, LiveCharts2, ScottPlot | Ready-made charts | Revit 2025 loads every add-in into **one shared .NET context without isolation** (isolation arrives in Revit 2026). A library version clash with another add-in can break loading. LiveCharts2 and ScottPlot 5 also bring SkiaSharp native DLLs. | Avoid for now |
| C. HTML UI in WebView2 | Web page inside the pane | Web design freedom | Revit 2025 already loads CefSharp 119 and ships the WebView2 runtime, but the managed SDK version and loader can conflict; async lifetime and focus issues | Not worth the risk; use HTML only for the exported report |

The charts ModelGuard needs (rings, bars, a heat map, a sparkline) are simple shapes. Hand-drawing them is maybe one to two days of work per chart type and removes a whole class of deployment risk.

### 8.2 Revit API capabilities (checked by Codex against the Revit 2025 API)

| Capability | API | Writes to model? | Confidence | Use in ModelGuard |
|---|---|---|---|---|
| Dockable pane | `IDockablePaneProvider`, `DockablePaneId(Guid)`, `RegisterDockablePane` in `OnStartup`; show/hide with `GetDockablePane(id).Show()` | No | High | Main UI container (7.1). Host a WPF `Page`. |
| Selection sync | `UIApplication.SelectionChanged` (since 2023), `SelectionChangedEventArgs.GetSelectedElements()` | No (changing selection inside the event is forbidden) | High | Revit selection → issue detail (7.2) |
| Select + zoom | `Selection.SetElementIds`, `ShowElements` | No | High | Exists today; extend to groups |
| Dark theme | `UIThemeManager.CurrentTheme`, `ThemeChanged` event (2024+) | No | High | Switch WPF resource dictionaries |
| Colour elements in a view | `View.SetElementOverrides` | **Yes**, persistent view change, enters the undo stack | High | Only as an explicit, undoable "Colour by status" action, or not at all |
| Temporary isolate | `View.IsolateElementsTemporary` | **Yes**, needs a transaction | High | "Isolate this group" as an explicit action |
| Overlay graphics | DirectContext3D (`IDirectContext3DServer`) | **No**, draws on top of the model | High (API) / effort L | True read-only highlighting: outlines or boxes around issue elements |
| Analysis display | AVF `SpatialFieldManager` | Yes (transaction) | High | Not a good fit |
| Ribbon icons | `PushButtonData.LargeImage` (32×32), `Image` (16×16) | No | High | Add an icon (fixes heuristic 4) |
| Element level | `Element.LevelId`; walls via `WALL_BASE_CONSTRAINT`; doors may differ from host wall level | No | High | Floor strip (G4) |

**A product decision follows from this.** ModelGuard promises "scanning and selecting never write to the model". Colouring or isolating elements in a view *does* write (view state, undo stack). The options are:

1. **Selection only** (safe, exists): select all elements of a group and zoom. Revit highlights them in blue.
2. **Explicit view actions** ("Isolate in view", "Colour by status"), clearly labelled as view changes, undoable, never automatic.
3. **DirectContext3D overlay**: true read-only highlighting, but the most complex option (graphics buffers, render thread). Plan it as its own project.

Recommendation: start with 1, add 2 behind clear labels, and evaluate 3 later.

### 8.3 Scan data to add

Small, read-only additions to the scan. All are plain data and unit-testable.

| Addition | For | How |
|---|---|---|
| Checked count per category and rule | G2 heat map, honest percentages | Count in `RequiredParameterRule` and `DoorFireRatingRule` loops, store in `RuleSummary` |
| Value histogram of passing elements | G3 MMI bar | Count `RawValue` per category in the MMI rule |
| Level name per issue | G4 floor strip | Read `LevelId` once, cache level names per scan; door: assigned level, kept separate from host wall level |
| Type id / type name per issue | G6 grouping, type fixes | Already read for `ElementLabel`; store it on `ModelIssue` |
| Scan history | G7 trend | Append a small summary (date, counts per rule) to `<model>.modelguard-history.json` |
| Accepted exceptions | 7.3 | `<model>.modelguard-exceptions.json`, keyed by `UniqueId` + rule + parameter |

### 8.4 Restructuring the UI code (MVVM)

To build the new UI safely, the window code should be split into **views** (XAML only), **view models** (state and commands, no Revit types) and **services** (Revit work through `RevitDispatcher`). Codex found these coupling points, none of them blocking:

- `LaunchModelGuardCommand.cs:17`: a static window instance. A dockable pane needs a single app-level owner instead.
- `ModelGuardWindow.xaml.cs:34`: the dispatcher is disposed when the window closes. A hidden pane stays alive, so the dispatcher must belong to the app.
- `ModelGuardWindow.xaml.cs:40`: scanning, settings loading and control updates in one method.
- `ModelGuardWindow.xaml.cs:149, 213`: dialogs use the window as owner. A pane is not a `Window`, so these need the Revit main window handle.
- `ModelGuardWindow.xaml.cs:252, 308`: fix flow and the Revit `TaskDialog` built inside the click handler.
- `SettingsWindow.xaml.cs:106, 137, 240`: form filled and read control by control.

**Benefit for testing.** Once the view models hold no Revit types, a small **"UI playground" app** can open the pane outside Revit with sample scan data (e.g. the Snowdon Towers numbers). You can then iterate on look and feel in seconds instead of restarting Revit for every change. Only the final wiring needs an in-Revit test. This matches how we work: I build and unit-test, you test in Revit.

### 8.5 Visual design system

| Token | Light | Dark | Used for |
|---|---|---|---|
| `Status.Ok` | `#1E8E5A` + ✓ | `#4CC38A` + ✓ | Complete / passing |
| `Status.Issue` | `#C2410C` + ● | `#FB923C` + ● | Value empty or invalid |
| `Status.Missing` | `#7C3AED` + ◇ | `#A78BFA` + ◇ | Parameter does not exist (setup problem, not a modelling problem) |
| `Status.Unverified` | `#6B7280` + ? | `#9CA3AF` + ? | Code list unreadable |
| `Status.Accepted` | `#94A3B8` + ⊘ | `#64748B` + ⊘ | Accepted exception |
| `Surface` / `Text` | Revit light greys | Revit dark greys | Follow `UIThemeManager` |

- The orange/green/purple set is distinguishable for the common forms of colour blindness, and every status also has a symbol and a word.
- **Type:** Segoe UI (the Windows UI font the current ModelGuard windows already use; check against Revit's own panels in step 1); 20 px for health numbers, 13 px body, 11 px labels; numbers in tabular figures so bars and counts line up.
- **Spacing:** 4 px grid; cards with 12 px padding and 6 px corner radius; one accent colour (Revit blue) for actions only.
- **Icons:** a simple line-icon set (shield-check for the ribbon button, ring, list, gear). Ship 16 and 32 px PNGs, plus 200% versions for high-DPI screens.
- **Motion:** none beyond a short fade when switching levels. Revit users want calm.
- **Language:** English first; keep all strings in one resource file so a Norwegian (nb-NO) version is possible later. Terms like TFM, MMI and NS 3451 stay as they are.

### 8.6 Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Dockable pane must be registered at startup | Pane can't appear without a Revit restart after install | Register in `OnStartup` with a fixed GUID (standard practice) |
| Selection-sync feedback loops (list → Revit → list) | Flicker or loops | Ignore the event while ModelGuard itself sets the selection |
| Rescan after every fix gets slow on huge models | Lag | Rescan only the affected rule and elements (later); 2 s is acceptable now |
| Batch type fixes affect many elements | User error at scale | Keep the preview: element count, floors, and the list before Apply; one transaction; Undo |
| Scope creep (G8, G9, report) | Never finishing | Roadmap steps below, each shippable and testable alone |
| Big refactor breaks verified behaviour | Regressions | Keep the services untouched, rebuild the UI on top, re-run the in-Revit test list in `SCAN-BASELINE.md` |

---

## 9. Roadmap

Each step can be released on its own and tested in Revit before the next one starts. Effort is relative (S ≈ a short session, M ≈ a few sessions, L ≈ a week or more).

| Step | Contents | Effort | In-Revit test |
|---|---|---|---|
| **1. Foundation** | MVVM split of the main window, app-level dispatcher, design tokens + light/dark theme, ribbon icon, UI playground with sample data. No visible feature change apart from theme and icon. | M | Scan, select, fix, Undo work as before; dark theme follows Revit |
| **2. Overview** | Health rings (G1), fire door flow (G5), biggest wins (G6), clearer wording (no IDs in the main view, "Type/Instance" instead of "Scope") | M | Numbers match the current table on the test model |
| **3. Dockable pane + model link** | Move into a dockable pane; Revit selection → issues; select a whole group | M | Pane docks and remembers its place; selecting a door shows its issues |
| **4. Better fixing** | Group by type, MMI chips, searchable TFM code list, type fix with preview, accepted exceptions | M–L | Type fix updates every instance; exception survives a rescan |
| **5. Deeper insight** | Heat map (G2), floor strip (G4), MMI maturity bar (G3), scan history trend (G7), visual HTML report | M–L | Floor counts match a schedule filtered by level |
| Later | Settings wizard (7.4), TFM by building part (G8), DirectContext3D overlay (G9), batch fixes of instance values (MG-12) | L each | Planned separately |

Steps 1 and 2 give the biggest visible change for the least risk. After step 2 the add-in already answers "how healthy is my model?" at a glance.

---

## 10. Decisions for you

1. **Highlighting in the model:** selection only, explicit view actions (these write view state), or invest in the read-only overlay later? (Recommendation: selection now, explicit view actions in step 3.)
2. **MMI target per phase:** should the BEP's required MMI per phase and category be entered in settings so G3 can show a target line? (Values come from the project, e.g. the BEP in this folder, never assumed by ModelGuard.)
3. **Accepted exceptions:** who may accept one, and must a note be required? (Recommendation: anyone, note required, shown in the export.)
4. **Language:** English only for now, or Norwegian from the start?
5. **Overall number:** show "elements with at least one issue" as a headline figure, or only per-rule rings? (Recommendation: rings only, plus the headline count of affected elements.)

---

## Appendix A: Data the current UI shows vs. what the redesign needs

| Data | Today | Redesign |
|---|---|---|
| Issue list with element, parameter, value, description, action | ✅ | ✅ (grouped) |
| Elements checked per rule | ✅ (text) | ✅ (rings) |
| Checked per category | ❌ | Needed (G2) |
| Values of passing elements | ❌ | Needed (G3) |
| Level per element | ❌ | Needed (G4) |
| Type grouping | Partly (type name in label) | Needed (G6, type fix) |
| Scan history | ❌ | Needed (G7) |
| Exceptions | ❌ | Needed (7.3) |

## Appendix B: Sources

- ModelGuard source and docs in this repository (`src/ModelGuard`, `README.md`, `docs/`), state as of 20 October 2026.
- Revit 2025 API feasibility: independent check by OpenAI Codex (read-only) against the installed Revit 2025 API XML documentation and Autodesk's API developer guide: dockable panes, `SelectionChanged`, DirectContext3D, AVF, `UIThemeManager`, add-in isolation in Revit 2026, CefSharp/WebView2 in Revit 2025.
- Nielsen, J., *10 Usability Heuristics for User Interface Design* (Nielsen Norman Group).
- Shneiderman, B., "Overview first, zoom and filter, then details-on-demand", *The Eyes Have It* (1996).
