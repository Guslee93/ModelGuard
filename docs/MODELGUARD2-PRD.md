# ModelGuard 2.0 — Product Requirements Document

Oct 26, 2026 · Gustave Kamanzi · v1.2 (baseline checked against the code; architecture changed to WebView2 in a dockable pane; build status per 2.0 check)

## 1. Summary

ModelGuard 2.0 turns an information checker with about eight rules into a model-health tool for Revit 2025 that **finds** problems, **shows** them in the model and **fixes** them, one at a time or in bulk, with a preview, an explicit approval and a single undo per batch.

The product is built for two audiences: Gustav's own BIM-manager work, and people evaluating his portfolio (recruiters, technical interviewers). The UI is in English. Its strongest, most distinctive part stays where 1.0 started: Norwegian information quality (TFM, NS 3451, MMI, fire classes). Generic model-health checks are included as a supporting layer.

### Today compared with 2.0

"Today" is the code on the `bep-checks` branch (Oct 26, 2026): two add-ins side by side that share the same rule code. **ModelGuard 1.0** has a WPF window with an issue table. The **dashboard add-in** (currently also called "ModelGuard 2.0" on the ribbon) shows an HTML dashboard in WebView2. This PRD's 2.0 grows out of that dashboard add-in.

| Area | Today (1.0 + dashboard add-in) | ModelGuard 2.0 |
| --- | --- | --- |
| Checks | About 8 rules: door fire rating, TFM (format, type vs instance, approved code list), MMI, required parameters, property requirements matrix (BEP 14.6), Revit warnings grouped by kind, rooms, and BEP delivery checks (file name, units, coordinates, links/imports, sheet numbers). 9 of the 22 checks planned for 2.0 exist (5 more in part) (section 8) | 31 in the first release (section 8); a catalogue of 86 checks in 14 groups (fire, acoustics, rooms, materials, IFC and more) for later releases |
| Scope | Phase and design-option filtering; infill walls excluded; borrowed elements detected | Unchanged, plus linked models read-only (SAFE-05) |
| Window | Modeless windows that stay open beside the model (1.0 table; dashboard in WebView2) | The same HTML dashboard, hosted in a dockable pane |
| Finding | Dashboard: compliance score, rule cards, "biggest wins", by category, by floor, fire doors, MMI, issues grouped, filter by rule | Health score with the section 7 formula, severity counts, issues grouped by check, search and filter |
| Locating | Selects the element and zooms to it in the active view | One click isolates the elements in a dedicated ModelGuard 3D view with section box and colour |
| Explaining | Each issue has a description, why it matters, a suggested action and a BEP reference; TFM issues show a suggested value | Every finding shows the rule, current value, expected value and why |
| Fixing | One element (or one type) at a time: type or accept a suggested value, Revit Yes/No confirmation listing the affected elements | Four fix levels (Auto, Suggested, Guided, Report), single or bulk, with an old → new preview |
| Undo | One Transaction per fix, so one Ctrl+Z per value | One Ctrl+Z reverts a whole batch (TransactionGroup) |
| After fixing | Automatic rescan; trend across scans kept per model | Automatic re-run with a before/after delta ("TFM errors 47 → 3") |
| Rules | JSON settings: a global file plus `<model>.modelguard.json` per project, edited in a settings window; code lists and requirement tables as CSV the user owns | JSON rulesets per project, schema-validated; ruleset path stored in the model |
| Intentional deviations | Flagged on every run | Accepted as exceptions with a reason, stored in the model |
| Records | Issue export to CSV; HTML self-check (egenkontroll) report | Change log (CSV) of every applied change, and an HTML report including that log |
| Tests | 351 xUnit test cases (164 test methods) on the Revit-free logic | Same approach, extended to every new check |
| Edge cases | Phantom infill walls filtered out of the scan | Kept, and promoted to its own check (MH-03) with a fix |

## 2. Problem and context

Information errors in Revit models are expensive because they are invisible until delivery. A TFM code either follows the rule or it doesn't, and one wrong separator breaks every downstream schedule, IFC property set and FDV hand-over. Today these codes are typed by hand, piece by piece, across type and instance parameters, with a large margin for error.

The Revit add-in market already covers generic model health, but none of the tools close the loop for Norwegian information requirements:

| Tool | Strength | Gap ModelGuard fills |
| --- | --- | --- |
| [pyRevit Preflight Checks](https://github.com/pyrevitlabs/pyRevit/issues/1267) | Free, extensible model-health report | Reports counts without locations; no fixes |
| [Autodesk Model Checker](https://interoperability.autodesk.com/modelchecker.php) | Configurable checksets; zoom to failing elements | Finds, does not fix; generic, US-oriented checksets |
| [Ideate Explorer](https://ideatesoftware.com/warning-manager) | Ranked warnings, fixing in context, trends | Paid; no Norwegian classification logic |
| [ModelMedic](https://marketplace.autodesk.com/apps/c1f5ebc8-1357-44c5-8188-be128fe515e1) | Fixes selected warnings, thresholds, Excel reports | Geometry and cleanup focus; no information quality |

**Positioning:** ModelGuard is the model-health tool that understands Norwegian information requirements. It explains every finding against a named rule, shows it in the model, and fixes it only after a person has seen exactly what will change.

## 3. Goals, non-goals and success metrics

2.0 succeeds when every check runs the full Check → Isolate → Fix loop and a 90-second recording shows it end to end.

### Goals

1. **G1 — Closed loop.** Every check in the 2.0 catalogue can be run, located in the model and resolved (fixed, handed to the user, or accepted) without leaving ModelGuard.
2. **G2 — Norwegian information quality first.** TFM, NS 3451, MMI and fire classes are first-class checks with explained, rule-based suggestions.
3. **G3 — Safe by design.** No model change happens without a preview and an approval, and every batch is undone with one Ctrl+Z.
4. **G4 — Demo-ready.** The product looks professional in screenshots and a screen recording, and works reliably on a prepared demo model.
5. **G5 — Readable code.** The codebase is clean and documented enough to study as a C# and Revit API course, and to walk through in a technical interview.

### Non-goals for 2.0

- Support for Revit versions other than 2025.
- Licensing, a commercial installer or multi-user deployment.
- Cloud services, ACC integration or any network calls.
- Bundling content from Norwegian standards. Users load their own code tables.
- Fixing elements in linked models (they are checked, never changed).
- Clash detection (Solibri and Navisworks already do this).
- A Norwegian UI.
- AI-generated fixes. Suggestions come from explicit, inspectable rules.

### Success metrics

| Metric | Target |
| --- | --- |
| Full run, all checks, demo model | Under 10 s |
| Full run, 50,000-element model | Under 30 s, cancellable |
| Isolate an issue: ModelGuard's own work (planning, colours, section box) | Under 1 s; the total including Revit's redraw is recorded per model (decided 26 Oct after spike S2: on ClientModel the redraw alone takes 2–70 s) |
| Bulk fix of 500 parameter values | Under 5 s |
| Model changes made without approval | 0 |
| Batches reverted by a single Ctrl+Z | 100 % |
| Checks with a seeded case in the demo model | 100 % |
| Demo recording length | 90 s or less |

## 4. Users and core scenarios

The primary user is a BIM manager checking a model before a delivery; the secondary user is someone judging the tool and its author from the outside.

| User | Need | How they meet ModelGuard |
| --- | --- | --- |
| BIM manager (Gustav) | Trust the model's information before delivery, without hours of manual checking | Daily use inside Revit |
| Portfolio reviewer (recruiter, hiring manager) | See quickly that an architect can build real tools | Screen recording, screenshots, portfolio page |
| Technical interviewer | Judge design decisions and code quality | Code walkthrough, architecture section of this PRD |
| Project architect (future) | Fix their own issues without learning the rules | Not targeted in 2.0; informs UI clarity |

### Scenarios

1. **Pre-delivery check.** Before an IFC delivery, the BIM manager runs all checks, reads the health score, and works down the critical issues until the score meets the project threshold.
2. **Bulk format fix.** 47 doors have a comma instead of a period in their TFM code. The user selects the check, previews 47 old → new rows, deselects two, applies 45 changes, and sees the count drop to 2 after the automatic re-run.
3. **Fire rating conflict.** A door is rated EI 30 in a wall rated EI 60. ModelGuard cannot decide the right value, so it isolates the door and wall, explains the conflict, and leaves the fix to the user (Guided).
4. **Intentional deviation.** An in-place family is there on purpose. The user accepts it as an exception with a reason, and it stops appearing in later runs while staying visible under "Accepted".
5. **Weekly review.** The user runs ModelGuard on Monday, exports an HTML report and shares it with the team, with the change log showing what was fixed last week.

## 5. Product principles

When two requirements conflict, the higher principle wins.

1. **A person approves every change.** ModelGuard proposes; the user decides. Even "Auto" fixes go through a preview.
2. **Explain every finding.** Each issue names its rule, the current value, the expected value and why it matters. No unexplained red counts.
3. **Show it in the model.** A finding that cannot be located is half a finding. Every element-level issue can be isolated.
4. **One batch, one undo.** A batch fix is a single entry in Revit's undo list.
5. **Never touch what you don't own.** Elements borrowed by others and elements in linked models are reported, never changed.
6. **Rules are data.** Patterns, valid values and thresholds live in rulesets, not in code, so a new project needs no rebuild.
7. **Calm interface.** One accent colour, severity colours used only for severity, and nothing that looks like decoration.

## 6. Core workflow: Check → Isolate → Fix

Every finding ends in one of three outcomes: fixed by ModelGuard after a preview, fixed by hand in Revit, or accepted as an intentional exception.

```mermaid
flowchart LR
    A[Run checks] --> B[Review results + score]
    B --> C[Isolate in model view]
    B -- intentional --> X[Accept as exception]
    C --> D{Fix level?}
    D -- auto / suggested --> E[Preview changes]
    D -- guided --> F[Fix by hand in Revit]
    E --> G[Approve, apply as one undo]
    G --> H[Re-run, show delta]
    F --> H
    H -- loop until the score passes --> B
    style G stroke-width:3px
```

*Check → Isolate → Fix loop: one decision, three outcomes.*

The fix level of the check decides the branch. Auto and Suggested fixes always pass through the preview; Guided findings are isolated and explained, and the user fixes them in Revit. Both branches end in an automatic re-run, so the user sees the effect immediately.

### Step details

1. **Run.** All enabled checks, or one check, or only the current selection. Progress shows per check; Cancel stops between checks.
2. **Review.** The health score, counts per severity, and issues grouped by check. Filter by severity, category, state or text.
3. **Isolate.** One click opens the ModelGuard 3D view with a section box around the selected findings, colours them by severity and selects them in Revit. A second click on the same row zooms to the next element.
4. **Decide.** The detail panel shows the rule, the current value, the expected value and the available actions.
5. **Preview.** A table of old → new values, one row per element, every row ticked by default and editable for Suggested fixes. Elements owned by others are listed as skipped.
6. **Apply.** One TransactionGroup per batch. A banner confirms "45 changes applied · Ctrl+Z undoes all".
7. **Re-run.** The affected checks run again automatically; the delta is shown on the check row and on the score.

## 7. Rule engine, severity and fix levels

Every check is one rule with five parts; everything in the UI is built on top of that structure.

### Anatomy of a check

| Part | What it defines | Example (TFM format) |
| --- | --- | --- |
| Scope | Which elements, at type or instance level, host model only | Doors, windows, walls; instance parameter "TFM" |
| Condition | What counts as wrong | Value does not match the project's TFM pattern |
| Severity | How serious a failure is | Critical |
| Explanation | Why, against which rule, with the expected value | "Separator ',' found; the project pattern uses '.'" |
| Fix | One of four fix levels, plus the action | Auto: replace ',' with '.' and trim whitespace |

### Severity

| Severity | Meaning | Weight in health score |
| --- | --- | --- |
| Critical | Breaks a delivery requirement or downstream data | 5 |
| Warning | Degrades quality or performance; fix before delivery | 2 |
| Info | Worth knowing; no action required | 0 (not scored) |

### Fix levels

| Level | Who decides the new value | Preview | Bulk | Example |
| --- | --- | --- | --- | --- |
| Auto | A deterministic rule | Yes | Yes | Normalise TFM separators; pin grids |
| Suggested | ModelGuard proposes, user confirms or edits per row | Yes | Yes | Derive TFM from type; set MMI to the phase target |
| Guided | The user, in Revit | — | — | Fire rating lower than host wall; unenclosed room |
| Report | Nobody; a metric with a threshold | — | — | Number of imported CAD files |

### Finding states

Each element-level finding is in exactly one state: **Open**, **Fixed** (by ModelGuard this session), **Accepted** (an exception with a reason), **Skipped** (borrowed by another user, or in a linked model) or **Error** (the check failed on this element; logged, never silent).

### Health score

The score runs from 0 to 100 and weights each check's pass rate by severity. Accepted findings count as passing; Info checks are not scored.

<div class="formula">Score = 100 × Σ (w<sub>c</sub> × p<sub>c</sub>) ÷ Σ w<sub>c</sub>, &nbsp;&nbsp; where p<sub>c</sub> = elements passing check c ÷ elements in scope of c</div>

The ruleset sets a pass threshold (default 90). Checks with nothing in scope are left out of the sum; if nothing is scored, the score shows no number rather than 100. The score rounds to the nearest whole number, but 100 means nothing scored is open: any open Critical or Warning finding caps it at 99, also one from a check that is counted but not scored (Revit warnings until M4.7).

## 8. Check catalogue

The full catalogue holds 87 checks in 14 groups, covering what a Norwegian architect office typically controls in a Revit model. Only 32 of them ship in 2.0: the 22 originally planned, CL-10, CL-11 and SET-01 (which today's rules already find), RM-01 and RM-03 (built early), and the five existing delivery checks (DL). The machine-readable list is `src/ModelGuard/Models/CheckCatalogue.cs`; the rest are the 2.1 and later roadmap. The catalogue is a direction, not a scope: once the engine works, each new check is mostly a ruleset entry.

### How to read the tables

- **Severity** is the default; a ruleset can override it per project.
- **Fix** is the fix level from section 7: Auto, Suggested, Guided or Report.
- **Release:** **2.0** ships first (32 checks), **2.1** is the next round (30), **Later** is the backlog (25).
- **(geometry)** marks checks that need spatial logic (room adjacency, wall tops, hosts), not just parameter data. They take longer to build and test.

### Where requirements come from

ModelGuard never interprets a standard on its own. Every requirement a check tests against is loaded into the project ruleset from the party responsible for it:

| Requirement | Source | Example |
| --- | --- | --- |
| TFM, NS 3451 codes | Client's information requirements; the user's own licensed code tables | TFM pattern, component type list |
| MMI targets | Project's MMI plan per phase | MMI 300 at end of forprosjekt |
| Fire classes and fire cells | Fire consultant (RIBr) report | Door EI 30 in cell boundary walls |
| Acoustic requirements | Acoustic consultant (RIAku), based on NS 8175 sound classes | Required Rw between meeting room and corridor |
| Room data | Room programme (romprogram) and room schedule | Target area and finishes per room type |
| Energy and glazing | Energy calculation, project targets, TEK17 | Window U-value, safety glass zones |
| Naming and numbering | Office standard and project BIM manual | Type names, room and door numbers, drawing numbers |

This keeps professional responsibility with the consultants and keeps standard content out of the tool.

### Build status of the 22 checks in 2.0

Checked against the code on Oct 26, 2026. **Built** means the condition is detected today (fix level and preview may still follow the old one-value-at-a-time flow). **Partial** means part of the condition, or the data it needs, exists.

| ID | Check | Status | What exists today |
| --- | --- | --- | --- |
| CL-01 | TFM missing | ✅ Built | `TfmValidationRule`, problem `Empty` |
| CL-02 | TFM format wrong | ✅ Built | `TfmDiagnosis`, problem `Malformed`, with a suggested value; fixed one element at a time, not in bulk |
| CL-03 | TFM type and instance disagree | ✅ Built | `PartsMismatch` / `PartMissing`, `CheckAgainstType` |
| CL-04 | Duplicate TFM component number | ❌ Not built | — |
| CL-05 | NS 3451 code missing or not in the code table | 🟡 Partial | `CodeList` (exact or prefix match) exists, but only the TFM rule uses it; no rule checks an NS 3451 parameter against a code table yet |
| CL-07 | Mark duplicated within a category | ❌ Not built | — |
| CL-08 | Required parameter empty | ✅ Built | `RequiredParameterRule`, `PropertyRequirementRule` (BEP property matrix) |
| MM-01 | MMI missing or not a valid value | ✅ Built | `MmiValidationRule`, `MmiLevel` |
| MM-02 | MMI below the phase target | ✅ Built | `MmiLevel.BelowTarget` against `Mmi.TargetLevel` (one target for the next delivery, not a table per phase) |
| FR-01 | Door fire rating missing or wrong format | ✅ Built (missing) | `DoorFireRatingRule`: missing or "not rated" values on doors in fire-rated walls; format check not built |
| FR-02 | Door rating lower than its host wall's | 🟡 Partial | The host wall's rating is already recorded per door for the dashboard; the comparison is not built |
| RM-04 | Rooms unplaced, not enclosed or redundant | ✅ Built | `RoomRule` / `RoomCheck` (also no number, no name, duplicate number); no fix yet |
| MH-01 | Revit warnings grouped and ranked | ✅ Built | `RevitWarningsRule` / `WarningKinds` (grouped by kind; ranking by ruleset not built) |
| MH-02 | Identical instances in the same place | 🟡 Partial | Reported through the warnings rule (`DuplicateInstances`); no own check or fix |
| MH-03 | Phantom infill walls | 🟡 Partial | Detected, but only to exclude them from the scan (`ScopeDecision`); not reported, no fix |
| MH-04 | In-place families | ❌ Not built | — |
| MH-05 | Imported CAD | 🟡 Partial | The links-and-imports delivery check counts CAD imports for the whole model; no per-element finding, no "current view only" check |
| MH-06 | Unused families and types | ❌ Not built | — |
| MH-07 | Unnamed reference planes | ❌ Not built | — |
| CS-01 | Grids, levels or links not pinned | ❌ Not built | — |
| CS-02 | Elements more than 16 km from the origin | ❌ Not built | A coordinates delivery check compares the survey point with the BEP; not the same check |
| CS-03 | Revit links not on their own workset | ❌ Not built | — |

**Total:** 9 built, 5 partial, 8 not built. Most of the unbuilt ones are small collector checks (MH-04, MH-06, MH-07, CS-01, CS-03); FR-02 and MH-03 need geometry and host logic.

**Built today but not in this catalogue:** the BEP delivery checks (file name, units, coordinates, links and imports, sheet numbers; `DeliveryChecks.cs`) and the full room problem list. The sheet-number check already covers most of DO-01 (marked Later). These should be kept and given IDs, for example a Delivery (DL) group.

### 8.1 Classification and coding (CL)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| CL-01 | TFM missing on a category the ruleset requires | Critical | Suggested | 2.0 |
| CL-02 | TFM format wrong: pattern, separator (',' vs '.'), whitespace, case | Critical | Auto | 2.0 |
| CL-03 | TFM type part and instance part disagree | Warning | Suggested | 2.0 |
| CL-04 | Duplicate TFM component number where it must be unique | Warning | Suggested | 2.0 |
| CL-05 | NS 3451 building-part code missing or not in the loaded code table | Warning | Suggested | 2.0 |
| CL-06 | Type Mark missing or duplicated | Warning | Suggested | 2.1 |
| CL-07 | Mark duplicated within a category | Warning | Suggested | 2.0 |
| CL-08 | Required parameter empty, per category, from the ruleset | Warning | Suggested | 2.0 |
| CL-09 | Text values with stray spaces, wrong case or wrong separators (any parameter) | Info | Auto | 2.1 |
| CL-10 | TFM not on the project's approved code list | Critical | Guided | 2.0 (built) |
| CL-11 | TFM system number other than .001 needs a documented project decision (PA 0805 2.2.1.2); the TFM itself is valid | Warning | Guided | 2.0 (built) |

### 8.2 MMI (MM)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| MM-01 | MMI missing or not a value in the project's MMI table | Warning | Suggested | 2.0 |
| MM-02 | MMI below the target for the current phase | Info | Guided | 2.0 |
| MM-03 | Instances of the same type with different MMI | Info | Suggested | Later |

### 8.3 Fire (FR)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| FR-01 | Door fire rating missing or in the wrong format | Critical | Auto (format) / Suggested (value) | 2.0 |
| FR-02 | Door fire rating lower than its host wall's | Critical | Guided | 2.0 |
| FR-03 | Wall or floor types with a fire requirement but no rating | Critical | Suggested | 2.1 |
| FR-04 | Rooms with no fire cell ID | Warning | Suggested | 2.1 |
| FR-05 | Wall on a fire cell boundary without a fire rating (geometry) | Critical | Guided | 2.1 |
| FR-06 | Door in a fire cell boundary below the boundary's rating (geometry) | Critical | Guided | 2.1 |
| FR-07 | Fire-rated wall stops below the slab above (geometry) | Critical | Guided | Later |
| FR-08 | Fire door with no door-closer / self-closing value | Warning | Suggested | Later |

### 8.4 Acoustics (AC)

Requirements per room type and room pair come from RIAku. Type values (Rw, Ln,w) are lab values; the built result (R'w) is lower because of flanking and workmanship, so the ruleset carries a margin set by RIAku. ModelGuard checks that the model carries the right data; it does not predict how the building will perform.

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| AC-01 | Acoustic parameters empty on required wall, floor, door or ceiling types | Warning | Suggested | 2.1 |
| AC-02 | Wall between two rooms below the required Rw for that room pair (geometry) | Critical | Guided | 2.1 |
| AC-03 | Door Rw below the requirement for its position (e.g. meeting room to corridor) | Critical | Guided | 2.1 |
| AC-04 | Door much weaker than its host wall ("weakest link") | Warning | Report | 2.1 |
| AC-05 | Acoustic wall stops at the suspended ceiling instead of the slab (geometry) | Critical | Guided | Later |
| AC-06 | Ceiling absorption class missing or below the room type's requirement | Warning | Suggested | 2.1 |
| AC-07 | Facade windows below the Rw + Ctr required for their noise zone | Warning | Guided | Later |

### 8.5 Rooms and areas (RM)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| RM-01 | Room number missing or duplicated | Critical | Suggested | 2.0 (built early) |
| RM-02 | Room number breaks the project pattern (e.g. level + sequence) | Warning | Suggested | 2.1 |
| RM-03 | Room name missing or not in the project's room type list | Warning | Suggested | 2.0 (built early: missing name only; the room type list stays 2.1) |
| RM-04 | Rooms unplaced, not enclosed or redundant | Warning | Suggested (unplaced) / Guided (others) | 2.0 |
| RM-05 | Room area outside the tolerance of the room programme target | Info | Report | 2.1 |
| RM-06 | NS 3940 area category missing | Warning | Suggested | 2.1 |
| RM-07 | Finishes (floor, wall, ceiling) empty for the room schedule | Warning | Suggested | 2.1 |
| RM-08 | Room height below the ruleset's requirement for the room type (geometry) | Warning | Guided | Later |
| RM-09 | Department or function missing | Info | Suggested | Later |

### 8.6 Doors and windows (DW)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| DW-01 | Door number breaks the pattern or doesn't match the room it opens into (geometry) | Warning | Suggested | 2.1 |
| DW-02 | Free width below the universal design requirement in the ruleset | Critical | Guided | 2.1 |
| DW-03 | Hardware / lock description empty | Info | Suggested | Later |
| DW-04 | Window or exterior door U-value outside the project's energy target | Warning | Guided | Later |
| DW-05 | Safety glass missing where the ruleset requires it (e.g. low sill) | Critical | Guided | Later |
| DW-06 | Interior door type hosted in an exterior wall, or the reverse | Warning | Report | Later |
| DW-07 | Product or manufacturer data missing on types | Info | Suggested | Later |

### 8.7 Materials and LCA (MA)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| MA-01 | Elements on "By Category" or default materials | Warning | Guided | 2.1 |
| MA-02 | Material names break the office convention | Info | Suggested | Later |
| MA-03 | Materials with no EPD reference or GWP value | Warning | Suggested | 2.1 |
| MA-04 | Unused materials | Info | Suggested (purge) | Later |

### 8.8 Model health (MH)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| MH-01 | Revit warnings, grouped by type and ranked by the ruleset | By type | Guided | 2.0 |
| MH-02 | Identical instances in the same place | Warning | Suggested | 2.0 |
| MH-03 | Phantom infill walls left after deleted doors | Warning | Suggested | 2.0 |
| MH-04 | In-place families | Info | Guided | 2.0 |
| MH-05 | Imported CAD (not linked), or CAD not set to current view only | Warning | Guided | 2.0 |
| MH-06 | Unused families and types | Info | Suggested (purge) | 2.0 |
| MH-07 | Unnamed reference planes | Info | Guided | 2.0 |
| MH-08 | Duplicate or near-duplicate types ("Wall 200 copy") | Warning | Suggested (merge) | 2.1 |
| MH-09 | Type names break the office convention | Warning | Suggested | 2.1 |
| MH-10 | Unused model groups; groups nested in groups | Info | Suggested / Report | Later |
| MH-11 | Design options left in the model | Info | Report | Later |
| MH-12 | Elements on the wrong workset | Warning | Suggested | 2.1 |
| MH-13 | Elements with no level, or on an unexpected level | Warning | Guided | Later |
| MH-14 | Oversized families (file size above threshold) | Info | Report | Later |

### 8.9 Coordination and setup (CS)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| CS-01 | Grids, levels or links not pinned | Warning | Auto | 2.0 |
| CS-02 | Elements more than 16 km from the internal origin | Critical | Guided | 2.0 |
| CS-03 | Revit links not on their own workset | Info | Suggested | 2.0 |
| CS-04 | Shared coordinates not acquired; links not placed by shared coordinates | Critical | Guided | 2.1 |
| CS-05 | Project information empty (address, gnr/bnr, project number, client) | Warning | Suggested | 2.1 |
| CS-06 | Level names break the convention, or names and elevations don't match | Warning | Suggested | Later |

### 8.10 Phasing (PH)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| PH-01 | Elements in an unexpected phase (e.g. new elements in "Existing") | Warning | Guided | Later |
| PH-02 | Demolished elements still showing in schedules or views | Info | Report | Later |

### 8.11 Documentation (DO)

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| DO-01 | Sheet numbers break the project's drawing number standard | Warning | Suggested | Later |
| DO-02 | Title block fields empty (status, drawn/checked by) | Info | Suggested | Later |
| DO-03 | Sheets with outdated or missing revisions | Warning | Report | Later |
| DO-04 | Views not on sheets | Info | Report | 2.1 |
| DO-05 | Unused view templates and filters | Info | Suggested (purge) | 2.1 |
| DO-06 | Views with no view template | Info | Report | Later |

### 8.12 IFC delivery (IF)

This group replaces the parked IFC-export QA plugin.

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| IF-01 | IfcExportAs missing or wrong for the category | Critical | Suggested | 2.1 |
| IF-02 | Elements with no level (break the IFC storey structure) | Warning | Guided | 2.1 |
| IF-03 | Rooms/spaces missing name or number for IFC | Warning | Suggested | 2.1 |
| IF-04 | Classification parameters not mapped to IFC property sets | Warning | Report | 2.1 |

### 8.13 Setup (SET)

A ruleset that points at a parameter the model doesn't have is one setup fault, not hundreds of data faults. SET-01 is model-level: it counts as one element in the score.

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| SET-01 | Setup problem: a required parameter is missing or ambiguous, or a code list cannot be read | Critical | Guided | 2.0 (built) |

### 8.14 Delivery (DL)

The BEP delivery checks that exist today. They describe the whole file, so they are model-level Report checks; they join the scan and the score in M4. DL-05 covers most of DO-01.

| ID | Check | Severity | Fix | Release |
| --- | --- | --- | --- | --- |
| DL-01 | File name breaks the project's naming rule or building ID list | Warning | Report | 2.0 (built) |
| DL-02 | Units not metric | Critical | Report | 2.0 (built) |
| DL-03 | Survey point differs from the project coordinates | Critical | Report | 2.0 (built) |
| DL-04 | Links or imports left in a delivery file | Warning | Report | 2.0 (built) |
| DL-05 | Sheet numbers break the project pattern | Warning | Report | 2.0 (built) |

### Release summary

| Release | Checks | What it adds |
| --- | --- | --- |
| 2.0 | 32 | The Check → Isolate → Fix loop on TFM, NS 3451, MMI, door fire ratings, rooms, model health, coordination setup and delivery |
| 2.1 | 30 | Fire cells, acoustics, room data, doors (numbering, universal design), materials/LCA, IFC delivery |
| Later | 25 | Geometry-heavy checks (wall tops, room heights), phasing, documentation, product data |

Doors, documentation and IFC overlap with the parked sheets-and-views and IFC-export plugins; ModelGuard can absorb them as rulesets instead of separate tools.

## 9. UI/UX specification

ModelGuard 2.0 is one dockable pane that stays open beside the model, plus a single modal dialog used only to preview and approve fixes. Both are HTML pages shown in WebView2 (section 11), so the existing dashboard design carries over.

```
┌─ ModelGuard ─────────────────── [ Run ] ┐      ┌─ Preview · CL-02 TFM format ──────────────────────┐
│ Demo project, TFM + MMI · run 14:32     │      │ 47 changes · 2 skipped · nothing applied yet       │
│ ┌─────────────────────────────────────┐ │      │                                                    │
│ │  62 / 100        ● 55 critical      │ │      │      Element    Old value         New value        │
│ │  Health score    ● 23 warning       │ │      │ [x]  Door 101   =360,001-DR001    =360.001-DR001   │
│ │  passes at 90    ● 41 info          │ │      │ [x]  Door 102   =360,001-DR002    =360.001-DR002   │
│ └─────────────────────────────────────┘ │      │ [x]  Door 103   =360,001-DR003    =360.001-DR003   │
│  Open | Accepted | History              │      │ [ ]  Door 104   =360,001-DR004    Skipped: borrowed│
│ ▶ ● CL-02 TFM format                47  │      │ [x]  Door 105   =360,001-DR005    =360.001-DR005   │
│   ● CL-01 TFM missing                5  │      │      + 42 more rows                                │
│   ● FR-02 Door rating below wall     3  │      │                                                    │
│   ● MH-03 Phantom infill walls       2  │      │ Untick a row to leave it unchanged. Suggested      │
│   ● CS-01 Unpinned grids, levels     6  │      │ fixes let you edit the new value in the row.       │
│ ─────────────────────────────────────── │      │                                                    │
│ CL-02 · TFM format                      │      │ One Ctrl+Z undoes all 45   [ Cancel ] [ Apply 45 ] │
│ 47 doors use a comma where the pattern  │      └────────────────────────────────────────────────────┘
│ uses a period.                          │                         ▲
│ Fix level: Auto · previewed before apply│                         │
│ [ Isolate ]  [ Fix all (47) ] ──────────┼─────────────────────────┘
│ Docked beside the model · stays open    │
└─────────────────────────────────────────┘
```

*Wireframe: dockable pane (left) and fix preview dialog (right). Values are illustrative.*

The pane is the working surface; the preview is the only place where the model can be changed. Values in the mockup are illustrative.

### Pane structure, top to bottom

| Zone | Contents | Behaviour |
| --- | --- | --- |
| Header | Name, Run button, active ruleset, time of last run | Run menu: all checks, one check, current selection only |
| Score card | Score out of 100, pass threshold, counts per severity | Click a count to filter the list to that severity |
| Tabs | Open, Accepted, History | History lists the last 20 batches with an Undo hint |
| Check list | One row per check: severity dot, ID, name, open count, delta after re-run | Expand a row to list its elements; virtualised for long lists |
| Detail panel | Rule, current vs expected value, fix level, actions | Actions depend on fix level: Isolate, Fix selected, Fix all (n), Accept… |

### States

| State | What the pane shows |
| --- | --- |
| Never run | Ruleset picker and one primary action: Run checks |
| Running | Progress per check ("4 of 22 · TFM format"), Cancel |
| Results | As in the mockup |
| All clear | Score, a quiet "No open issues" line, Accepted count |
| After a fix | Banner "45 changes applied · Ctrl+Z undoes all"; changed rows show their delta for the session |
| Error | Which check failed, on how many elements, link to the log; other checks still shown |
| Invalid ruleset | The field and line at fault; last valid ruleset stays active |

### Visual design

| Element | Specification |
| --- | --- |
| Theme | Follows Revit's light or dark theme; designed dark-first for the demo |
| Type | Segoe UI: 15 semibold headings, 13 body, 11.5 secondary |
| Spacing | 8 px grid; 16 px pane padding |
| Colour | One accent for actions and selection; red, amber and grey used only for critical, warning and info; green only for passed checks and deltas |
| Model highlight | ModelGuard view overrides: critical elements red, warning amber, everything else halftone |
| Icons | Single-weight line icons; no colour except severity dots |

### Interaction details

- Clicking a check row isolates all its open elements; clicking an element row zooms to that element.
- Double-click on an element row selects it in Revit and closes nothing.
- Keyboard: Up/Down moves through rows, Enter isolates, F runs Fix for the selected row, A opens Accept.
- Tooltips on every severity dot and fix-level label explain the term in one line.

## 10. Rulesets, exceptions, change log and reporting

Project-specific knowledge lives in files the user owns, and everything ModelGuard changes is recorded.

### Rulesets

- One JSON file per project or client, chosen from the pane header. The model remembers which ruleset it uses (stored in Extensible Storage on Project Information).
- A ruleset enables checks, overrides severities, and sets patterns, valid values, thresholds and category mappings.
- Code tables (NS 3451 building parts, TFM component types) are separate CSV files that the user loads from their own licensed copy. ModelGuard ships with an empty demo table only.
- An invalid ruleset is refused with the line and field named; the last valid one stays active.

```json
{
  "name": "Demo project — TFM + MMI",
  "version": 1,
  "scoreThreshold": 90,
  "codeTables": { "ns3451": "tables/ns3451.csv", "tfmComponents": "tables/tfm-components.csv" },
  "checks": {
    "CL-02": { "enabled": true, "severity": "Critical",
               "parameter": "TFM", "pattern": "^=\\d{3}\\.\\d{3}-[A-Z]{2}\\d{3}$",
               "categories": ["OST_Doors", "OST_Windows"] },
    "MM-01": { "enabled": true, "parameter": "MMI",
               "validValues": ["100", "200", "300", "350", "400"] },
    "MH-04": { "enabled": true, "severity": "Info" }
  }
}
```

The TFM pattern above is a placeholder; the real one comes from the project's own TFM rules.

### Exceptions

- Any element-level finding can be accepted, with a required reason (at least 5 characters).
- The exception is stored on the element (Extensible Storage): check ID, reason, user name, date.
- Accepted findings count as passing in the score, but stay listed under an "Accepted" filter and can be reopened.
- If the element changes in a way that affects the check (a new parameter value), the exception expires and the finding reopens.

### Change log

Every applied change writes one row: timestamp, user, model, check ID, element ID, parameter, old value, new value, batch ID. Logs are CSV files per model in the user's ModelGuard folder, and the last 20 batches are visible in the pane's History tab.

### Reports

- **HTML report** (2.0): score, counts per check, open findings with element IDs, accepted exceptions with reasons, and the session's change log. Self-contained, styled to match the pane.
- **BCF export** (2.1): Guided findings as BCF topics with viewpoints, for BIMcollab.
- **Trend history** (2.1): one JSON record per run, shown as a score-over-time line in the pane.

## 11. Technical architecture

ModelGuard 2.0 is a C# add-in for Revit 2025 on .NET 8, split into four layers so the rules can be tested without Revit and only one layer can change the model. The UI is the existing HTML dashboard, shown in WebView2 (the Edge browser control that Revit 2025 already ships) inside a dockable pane.

```mermaid
flowchart TB
    subgraph UI["UI · HTML page in WebView2, hosted in a dockable pane"]
        U1[Dockable pane] ~~~ U2[Preview dialog] ~~~ U3[ModelGuard 3D view]
    end
    subgraph SVC["Application services · every write via ExternalEvent"]
        S1[Check runner] ~~~ S2[Isolation] ~~~ S3[Fix planner] ~~~ S4[Fix executor]
    end
    subgraph ENG["Rule engine · plain C#, unit-tested without Revit"]
        E1["Checks (ICheck)"] ~~~ E2[Fix providers] ~~~ E3[Rulesets + score]
    end
    subgraph AD["Revit API adapter · the only layer that touches the model"]
        A1[Element queries] ~~~ A2[Transaction groups] ~~~ A3[Extensible Storage]
    end
    FILES[("Files on disk<br/>ruleset.json<br/>code tables (.csv)<br/>change log, HTML report")]
    UI --> SVC --> ENG --> AD
    FILES --> ENG
    SVC -- writes --> FILES
    style AD stroke-width:3px
```

*Architecture: four layers, and only the adapter touches the model.*

The rule engine knows nothing about the UI and very little about Revit, which keeps it readable and testable. The adapter is the only code that opens transactions.

### How the page and C# talk

The page only draws and asks; C# does all Revit work. This is how the dashboard add-in works today (`DashboardWindow`, `PageRequest`, `DashboardData`), and 2.0 keeps it.

```mermaid
sequenceDiagram
    participant P as HTML page (WebView2)
    participant H as Pane host (C#)
    participant D as RevitDispatcher (ExternalEvent)
    participant R as Revit model
    P->>H: postMessage {"type":"isolate","check":"CL-02"}
    H->>H: PageRequest parses and validates the message
    H->>D: queue the work
    D->>R: runs in Revit's API context
    R-->>D: result
    D-->>H: done
    H-->>P: PostWebMessageAsJson (DashboardData JSON)
```

*The page never touches Revit: every request is parsed in C#, and every write passes the preview and the dispatcher.*

- **Page → C#:** the page sends small JSON requests (run, isolate, preview fix, apply, accept). `PageRequest` parses them; anything unknown is ignored.
- **C# → page:** C# sends one JSON document built by `DashboardData` (Revit-free, unit tested). The page renders it and holds no model state of its own.
- **The page is embedded in the DLL** (`Web/dashboard.html` as an embedded resource) and loaded locally, so there are no network calls (SAFE-06). WebView2's user-data folder goes in the user's ModelGuard folder, not next to the DLL.

### Key decisions

| Decision | Choice | Why |
| --- | --- | --- |
| Platform | Revit 2025, .NET 8, C# 12 | The version in daily use; no multi-targeting in 2.0 |
| UI | HTML, CSS and D3 in WebView2, inside a WPF `Page` | The dashboard design already exists and runs in the dashboard add-in; redrawing its charts in WPF would be a rewrite with no gain. Revit 2025 ships WebView2 in its own folder, so nothing extra is installed |
| Window | Dockable pane registered at startup (`IDockablePaneProvider`), its WPF `Page` holding one WebView2 control | Stays open while working in the model. Replaces today's modeless window |
| Preview dialog | A second HTML view in a small modal window, opened by C# | Same look as the pane; Apply is the only button that can lead to a write |
| Writes from a modeless pane | IExternalEventHandler queue (`RevitDispatcher`, already built) | Revit only allows model changes in its own API context |
| Batches | TransactionGroup, assimilated; one Transaction per check inside | One undo step per batch |
| Failures | IFailuresPreprocessor on each transaction | Revit warnings during a fix are logged, not shown as dialogs |
| Element IDs | ElementId.Value (64-bit) | Revit 2025 IDs are 64-bit |
| Persistence in the model | Extensible Storage schemas for exceptions and ruleset path | Syncs with central; invisible to normal users |
| Rulesets | System.Text.Json, schema-validated on load | Clear errors on bad files |
| Tests | xUnit on the rule engine and on `DashboardData` / `PageRequest`; a scripted run on the demo model | Logic tested fast; Revit behaviour checked on real data |
| Pane lifetime | Registered once in `OnStartup`; the page is reloaded when the active document changes | Dockable panes must be registered before any document opens |

### Solution structure

The layers are folders and namespaces, not separate projects. Today's code already separates Revit-free logic (`Models/`, 164 tests) from Revit code (`Rules/`, `Services/`), so splitting into five projects would be churn with no visible gain. The layers can become projects later if a rule is ever broken.

```
ModelGuard.sln
├─ src/ModelGuard          shared code, compiled into both add-ins
│  ├─ Models/              rule engine: conditions, fix proposals, settings, score. No Revit types (= "Core")
│  ├─ Rules/               checks: collect elements, hand plain facts to Models (adapter, read-only)
│  ├─ Services/            scanner, dispatcher, fix executor, selection, reports (adapter; the only writes)
│  └─ UI/                  1.0 table window and settings window (1.0 only)
├─ src/ModelGuard2         the 2.0 add-in
│  ├─ App.cs               ribbon, dockable pane registration
│  ├─ Dashboard/           DashboardData, PageRequest, ScanHistory (Revit-free, tested)
│  ├─ UI/                  pane host: WPF Page with the WebView2 control, preview dialog host
│  └─ Web/                 dashboard.html, preview.html (embedded resources)
├─ tests/ModelGuard.Tests  xUnit tests for Models and Dashboard
└─ rulesets/               demo ruleset and empty code-table templates
```

**Rule for the layers:** code in `Models/` and `Dashboard/` must not reference `Autodesk.Revit`. Only `Services/` opens transactions. A build-time check (or a unit test that scans the assembly) enforces the first rule.

### Core contracts

```csharp
public enum Severity { Info, Warning, Critical }
public enum FixLevel { Report, Guided, Suggested, Auto }

public interface ICheck
{
    string Id { get; }                 // "CL-02"
    string Name { get; }               // "TFM format"
    FixLevel FixLevel { get; }
    IEnumerable<Finding> Run(CheckContext context);   // read-only
}

public interface IFixProvider
{
    string CheckId { get; }
    FixPlan Plan(IReadOnlyList<Finding> findings, CheckContext context);  // proposes, never writes
}

public sealed record ProposedChange(
    long ElementId, string Parameter, string? OldValue, string? NewValue,
    string Reason, bool Selected = true);

public sealed record FixPlan(string CheckId, IReadOnlyList<ProposedChange> Changes,
    IReadOnlyList<long> Skipped);
```

Checks and fix providers only read and propose. The Fix executor in the adapter is the single class that turns an approved FixPlan into model changes, which makes SAFE-01 enforceable in one place.

## 12. Safety, worksharing and performance

These are hard requirements: a build that breaks one is not releasable.

### Safety

| ID | Requirement |
| --- | --- |
| SAFE-01 | No write to the model without a preview the user has approved in that session. The one exception is isolation (SAFE-07): it changes only ModelGuard's own view and selection sets, never an element, and is its own undo step. |
| SAFE-02 | Each batch runs in one TransactionGroup named "ModelGuard: &lt;check&gt; (&lt;n&gt; changes)" and is assimilated, so it appears as one undo step. |
| SAFE-03 | Deletions are listed element by element in the preview, with ID, category and name, and are never pre-ticked for more than 50 elements at once. |
| SAFE-04 | A failure on one element (Revit error, locked element) skips that element, logs it as Error, and lets the rest of the batch finish. Revit failure dialogs are handled by a failures preprocessor, never shown mid-batch. |
| SAFE-05 | Linked models are read-only: findings are shown, fix actions are disabled with the reason. |
| SAFE-06 | ModelGuard makes no network calls. |
| SAFE-07 | Isolation never changes the user's own views: it uses a dedicated "ModelGuard" 3D view and removes its overrides when the pane closes. It is the one model change made without a preview: it touches only that view (section box, filters, category graphics, activation) and the two selection sets "ModelGuard critical" / "ModelGuard warning", never an element's parameters or geometry, and each isolate is one undo step named "ModelGuard: isolate" (clearing: "ModelGuard: clear isolate"). The name "ModelGuard" is reserved: the first non-template 3D view with exactly that name is treated as ModelGuard's, so a team should not use it for its own views. |

### Worksharing

| ID | Requirement |
| --- | --- |
| WS-01 | Before a fix, check each element's checkout status. Elements owned by another user are marked Skipped and named, with the owner's user name. |
| WS-02 | The preview shows how many elements will be skipped, before Apply. |
| WS-03 | Exceptions and the ruleset reference are stored so they sync to central with the model. |

### Performance

| ID | Requirement |
| --- | --- |
| PERF-01 | Collectors filter by category (quick filters) before reading parameters. |
| PERF-02 | A run reports progress per check and can be cancelled between checks. |
| PERF-03 | Lists over 1,000 rows are virtualised; the pane stays responsive with 20,000 findings. |
| PERF-04 | Parameter lookups use cached parameter definitions, not name searches per element. |
| PERF-05 | Targets from section 3 are measured on the demo model and on one large model before each milestone closes. |

## 13. Milestones and acceptance criteria

> **Scope cut, 4 Nov 2026:** the first release (2.0) is narrowed to the 90-second demo loop. G1 ("every check runs the full loop") and the M4/M5 criteria below apply to 2.1. See the build plan, "Scope cut".

Five milestones, each ending in a working tool; the full Check → Isolate → Fix loop is demonstrable after M3, on only three checks. M1 is largely covered by work already done, so most of the remaining effort is M2 and M3.

```mermaid
flowchart LR
    M1["M1 Engine<br/>3 checks on the rule engine,<br/>JSON ruleset"] -- "Gate: matches 1.0<br/>on the demo model" --> M2["M2 Pane + isolate<br/>Dockable pane, external events,<br/>ModelGuard view"]
    M2 -- "Gate: isolate,<br/>own work under 1 s" --> M3["M3 Fix loop<br/>Preview, bulk apply,<br/>one undo, re-run delta"]
    M3 -- "Gate: full loop<br/>works end to end" --> M4["M4 Catalogue<br/>All 22 checks, exceptions,<br/>change log"]
    M4 -- "Gate: every check<br/>seeded and passing" --> M5["M5 Polish + demo<br/>Visual design, HTML report,<br/>recording"]
    style M3 stroke-width:3px
```

*Roadmap: the demo loop works after M3; M4 and M5 widen and polish it. Final gate: a 90 s recording on the portfolio.*

No dates are set yet. Each milestone is closed only when every criterion below is met on the demo model.

| Milestone | Scope | Acceptance criteria |
| --- | --- | --- |
| M1 Engine | Mostly done today (see section 8). Remaining: merge `bep-checks`; add check IDs, severity and fix level to the existing rules (ICheck contract); score with the section 7 formula; schema validation of the ruleset | Same findings as today on the demo model; phantom-wall filter kept; xUnit tests cover each check's condition; invalid ruleset gives a named error |
| M2 Pane + isolate | Move the existing dashboard page from its window into a dockable pane; ModelGuard 3D view with section box and severity colours (the external-event queue already exists) | Pane stays open while modelling; ModelGuard's own isolate work under 1 s and the total recorded; the user's own views are never changed; closing the pane removes overrides |
| M3 Fix loop | Fix planner, preview dialog, executor with TransactionGroup and failures preprocessor, automatic re-run, delta | 47-element bulk fix applies in one undo step; unticked rows stay unchanged; borrowed elements skipped and named; re-run shows the delta |
| M4 Catalogue | Remaining checks from section 8, exceptions, change log, History tab | Each of the 22 checks in the 2.0 release has a seeded case that fails before and passes after; exceptions survive save and reopen; every applied change is in the CSV log |
| M5 Polish + demo | Visual design pass, light/dark, HTML report, demo model, recording, README | Screenshots meet the visual spec; recording 90 s or less; report opens standalone; README explains architecture and the AI-assisted build |

### After 2.0

- **2.1:** the 32 checks marked 2.1 in section 8 (fire cells, acoustics, room data, doors, materials/LCA, IFC delivery), plus BCF export of Guided findings for BIMcollab and score history with a trend line.
- **Later:** the 25 remaining catalogue checks, and an optional run on open with a one-line toast.

## 14. Portfolio demo plan

The demo runs on a purpose-built model, never on a client project, and shows one complete loop in 90 seconds.

### Demo model

A small fictional building (about 3 levels, 40–60 doors) with every 2.0 check seeded at least once:

- 47 doors with ',' instead of '.' in the TFM code, plus 5 with no TFM at all.
- 3 doors rated EI 30 in EI 60 walls.
- 2 phantom infill walls left by deleted doors.
- 1 intentional in-place family (to demonstrate an exception).
- Unpinned grids, 1 imported DWG, 2 unplaced rooms, duplicate Marks, a handful of standard Revit warnings.

### Recording storyboard (90 s)

| Time | Screen | Point made |
| --- | --- | --- |
| 0–10 s | Model open, ModelGuard pane docked, click Run | It lives inside Revit, beside the model |
| 10–20 s | Score 62, critical count, issues grouped | A model's health at a glance |
| 20–35 s | Click CL-02: 47 doors isolate in the ModelGuard view, highlighted | It shows you where the problem is |
| 35–55 s | Fix all → preview with 47 old → new rows → Apply | Bulk fixing, but nothing changes without approval |
| 55–65 s | Automatic re-run: "TFM format 47 → 0", score 62 → 81 | The loop closes |
| 65–80 s | FR-02: door EI 30 in an EI 60 wall, explained, Guided | It knows when not to decide for you |
| 80–90 s | Ctrl+Z reverts the batch in one step; HTML report | Safe and documented |

### Deliverables for the portfolio

- [ ] 90 s screen recording (MP4) plus a 15 s looping GIF of the isolate → preview → apply moment
- [ ] 4 screenshots: overview, isolated issue, preview dialog, before/after delta
- [ ] Code on GitHub with a README: what it does, architecture diagram, how it was built with AI as a development partner
- [ ] Revit tools project page on the website, using the Dynamo → pyRevit → C# progression

The honest framing for all of it: designed and specified by an architect and BIM manager, built with Claude and Codex as development partners, debugged and verified by him.

## 15. Risks and open questions

The biggest risk is scope: the milestone order exists so that each stage leaves a working, demonstrable tool.

### Risks

| Risk | Likelihood | Impact | Mitigation |
| --- | --- | --- | --- |
| Scope creep: too many checks before the loop works | High | High | Loop first (M1–M3) on 3 checks; catalogue only in M4 |
| WebView2 in a dockable pane: pane registered before WebView2 is ready, page reload on document switch, focus and keyboard inside Revit | Medium | Medium | Spike in the first days of M2: an empty pane that loads the existing page and survives switching documents. The ExternalEvent pattern itself already works in the dashboard add-in |
| Two products named "ModelGuard 2.0" (today's dashboard add-in and this PRD) | High | Low | Rename the ribbon button when the pane replaces the window; one add-in ships as 2.0 |
| TFM derivation rules differ between projects | High | Medium | Keep derivation in the ruleset; CL-01 suggests, never auto-applies |
| Slow runs on large models | Medium | Medium | PERF requirements; measure each milestone |
| Licensing of NS content | Low | High | No bundled standard content; user loads tables |
| Demo looks staged | Medium | Low | Realistic demo model; show one Guided case where the tool deliberately does not fix |
| Name clash with an existing product called ModelGuard | Unknown | Medium | Search before publishing the portfolio page |

### Open questions for Gustav

- [x] Is the 1.0 column in section 1 accurate (locating, undo, explanations)? *Checked against the code on Oct 26, 2026 and rewritten as "Today".*
- [ ] Does ModelGuard 1.0 (the WPF table window) stay installed after 2.0 ships, or is it retired?
- [ ] Should the existing BEP delivery checks get IDs in the catalogue (a Delivery group), and in which release?
- [ ] What exact TFM pattern and separators does the demo use, and which parts are type vs instance level?
- [ ] Which fire class format should be the default (e.g. "EI 30", "EI2 30-Sa")?
- [ ] Which MMI values should the demo ruleset allow?
- [ ] Should the GitHub repository be public?
- [ ] Dark theme only, or follow Revit's light/dark setting?
- [ ] Is there a target date for the portfolio recording?

### Sources

- [pyRevit issue #1267: Preflight Checks need to be more specific](https://github.com/pyrevitlabs/pyRevit/issues/1267)
- [Autodesk Model Checker for Revit](https://interoperability.autodesk.com/modelchecker.php)
- [Ideate Warnings Manager](https://ideatesoftware.com/warning-manager)
- [ModelMedic on Autodesk Marketplace](https://marketplace.autodesk.com/apps/c1f5ebc8-1357-44c5-8188-be128fe515e1)
