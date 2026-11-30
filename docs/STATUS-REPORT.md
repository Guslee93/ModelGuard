# ModelGuard: status report

**Date:** 13 October 2026 · **Branch:** `master` @ `6c031c0` · **Latest tag:** `v0.2.0` (`0bcfdda`) · **Target:** Revit 2025, .NET 8

## 1. Summary

ModelGuard is a Revit 2025 add-in that checks BIM information quality (door fire ratings, TFM classification, MMI levels), lists issues in a dashboard, and applies user-approved single-value fixes in one transaction each.

Since `v0.1.0` (12 Oct 2026), **12 of the 15 backlog items are done** (MG-01 to MG-10 and MG-13). One more is **mostly done**: MG-11, where worksharing ownership is still untested. **Two are not started** (MG-12, MG-14), and MG-15 is a research item, not code. Two of the done items each have one check left that needs you: Excel for MG-07, and hand-made design options for MG-04. **v0.2.0 is tagged** and packaged (`dist/ModelGuard-Revit2025.zip`). MG-13 was built after the tag and is on `master` for the next release.

| Measure | Value |
|---|---|
| Commits since `v0.1.0` | 19 |
| Code change since `v0.1.0` (src + tests) | 33 files, +2,645 / −48 lines |
| Source size (`src/`, C#) | 2,956 lines |
| Unit tests | 149 passing, 0 failing (65 test methods, 10 test files) |
| Build | Clean: 0 warnings, 0 errors (Release) |
| Largest model scanned | Snowdon Towers Sample Architectural: 37,797 elements in **about 2 s** (1.5 s on a second run) |

## 2. Backlog status

Verification levels:
- **Revit:** run in Revit 2025 on a real model, with results recorded in `docs/SCAN-BASELINE.md`.
- **Unit:** covered by automated tests only.
- **None:** not yet tested.

| ID | Item | Status | Verified | Evidence / notes |
|---|---|---|---|---|
| MG-01 | Freeze baseline | ✅ Done | Revit | `v0.1.0` tag; scan → select → fix → rescan → Ctrl+Z re-run 12 Oct (baseline §1) |
| MG-02 | Specify scan scope | ✅ Done | n/a | `docs/SCAN-SCOPE.md` |
| MG-03 | Phase filtering | ✅ Done | Revit + Unit | Controlled phase tests match expected counts (baseline §2) |
| MG-04 | Design-option filtering | ✅ Done | Unit; Revit partial | 17 secondary-option elements skipped on Snowdon Towers. The manual design-option procedure has **not** been run |
| MG-05 | Larger-model validation | ✅ Done | Revit | Snowdon Towers (baseline §3) |
| MG-06 | Filter issues by rule | ✅ Done | Revit | "2 of 10 issue(s)"; filter kept after a fix |
| MG-07 | CSV export | ✅ Done | Revit; Excel **not** tested | Byte check of BOM and Æ Ø Å from real model data. Excel is not installed on this machine |
| MG-08 | Project-specific settings | ✅ Done | Revit + Unit | `<model>.modelguard.json` saved from the editor and applied on rescan (baseline §4) |
| MG-09 | Settings editor | ✅ Done | Revit + Unit | Clicked through: load, parameter check, discard warning, save (baseline §4) |
| MG-10 | Automated tests | ✅ Done | n/a | 149 tests for the Revit-free logic |
| MG-11 | Correction preflight | 🟡 Mostly done | Revit (groups); **None** (ownership) | Groups verified in Revit. Read-only and stale-element checks are implemented. Worksharing ownership messages are **untested** (need a second user) |
| MG-12 | Batch correction | ⬜ Not started | — | Phase E |
| MG-13 | Approved code lists | ✅ Done (after v0.2.0) | Revit + Unit | Invalid, missing and not-verified values reported apart; fix refused for unlisted codes (baseline §5) |
| MG-14 | BCF export | ⬜ Not started | — | Needs a choice of target tool (e.g. Solibri, BIMcollab) |
| MG-15 | SaaS evaluation | ⬜ Not started | — | Research item, not code |

## 3. What was built, by area

### Scan scope (MG-02 to MG-04)
- One phase and design-option filter shared by all rules.
- Defaults: last phase; existing elements checked; demolished and temporary skipped; main model plus primary options.
- The dashboard shows the scope and how many elements were skipped, and why.
- **Bug fixed:** Revit's infill walls, added when a hosted door is demolished, report `HasPhases() == false` but have a phase status. They were scanned in phases where they don't exist yet.

### Rules
- **Door fire rating:**
  - Values such as `NR`, `N/A`, `-`, `0`, `Ingen` and `None` now count as **not rated** (configurable). On Snowdon Towers this removed 47 false positives and found 9 missed issues.
  - Door families can be excluded by name. The setting is empty by default.
- **TFM / MMI:**
  - A parameter missing from every element of a category is now one issue for the whole category, not one row per element (3,128 rows on Snowdon Towers).
- **TFM codes (MG-13):**
  - Optional project-approved code list (`Tfm.ApprovedCodesFile`), matched **Exact** or **Prefix**.
  - An unreadable list gives one "Not verified" issue instead of calling every value invalid.

### Dashboard and export (MG-06, MG-07)
- Rule filter with "n of N issue(s)".
- CSV export of the visible rows. The file is UTF-8 with BOM and uses the Windows list separator.
- Values that would run as an Excel formula are neutralised.
- Category-level issues export with an empty element ID.

### Fixing (MG-11)
- Checks before the confirmation dialog:
  - read-only model
  - **model groups:** refused only when any group around the element is placed more than once, which is what Revit does; nested groups included
  - worksharing ownership, workset ownership, and elements changed or deleted in central
- TFM fixes must use a code from the approved list.

### Settings (MG-08, MG-09)
- **Files:**
  - The global file sits next to the DLL.
  - An optional `<model>.modelguard.json` next to the model (or next to the central model) overrides it key by key.
  - Cloud, Revit Server and unsaved models use the global file only.
  - `SchemaVersion`: files from a newer ModelGuard are refused.
- **Reading files:**
  - Names are matched ignoring case.
  - Unknown names are errors.
  - `null` means "none" instead of crashing the scan.
- **Editor:**
  - Edits every rule and the scan scope, and saves to the project or the global file.
  - A project file saves only what differs from the global file, plus values it had pinned.
  - **Check parameters** reports instance, type, missing and ambiguous bindings on in-scope elements, plus the code list.

## 4. Quality work

- **Code review** of `v0.1.0..HEAD` (Claude Code, high effort; it stands in for the blocked Codex review, Q6): **8 findings, all fixed** in `7c315e6`:
  - nested groups
  - case-sensitive and unknown setting names
  - `null` crashing the scan
  - detached workshared models
  - pinned project values lost on save
  - discarded edits when switching save target
  - parameter check ignoring the scan scope
  - per-door flood when the fire-rating parameter is missing
- **Bugs found by testing in Revit and fixed:**
  - infill-wall phase handling
  - group preflight too strict when a group is placed once
  - `NR` counted as a fire rating
  - hidden underscores in editor paths
  - wrong Scope label on not-verified rows
- **Earlier independent review (Codex, before this session):** found 1 bug (CSV formula injection with `-`), which is fixed. Its sandbox could not read files, so it reviewed the diff only.

## 5. Decisions (`docs/OPEN-QUESTIONS.md`)

| Q | Decision |
|---|---|
| Q1 Scan-scope defaults | Keep. Renovation projects untick *Existing elements* in their project settings |
| Q2 Where project settings live | JSON file next to the model, global file underneath (built) |
| Q3 CSV delimiter | Follow Windows. A `sep=` line was rejected because Excel then ignores the BOM and garbles Æ Ø Å |
| Q4 Severity column | Not in v0.2. Possible later as an optional per-rule setting |
| Q5 REA research track | Dropped from v0.2 |
| Q6 Independent review | Done with Claude Code's review (not independent). A Codex review needs its file access fixed |
| Q7 Openings / missing parameter | Optional family exclusion (empty by default); one issue per category (both built) |

## 6. Not yet verified

| Item | Why | Who |
|---|---|---|
| Worksharing ownership and workset messages | Needs a workshared model and a second user | You |
| Design options set up by hand | The API can't create design options; manual procedure in `docs/SCAN-SCOPE.md` | You |
| Opening the CSV in Excel | Excel is not installed on this machine | You |
| Two fixes after the last deploy: "Not verified" label (`6c031c0`) and underscore display (`0bcfdda`) | Unit-tested; not seen in Revit after the fix | Next deploy |
| Settings editor with a project file that has comments | Comments are not kept on save (documented); not exercised | — |

## 7. Known limitations

- Cloud and Revit Server models can only use the global settings.
- Cased openings are checked as doors unless a project excludes them.
- Exterior doors in rated exterior walls are reported if not rated; the rule can't tell whether the wall's rating needs the door rated.
- A CSV made where the list separator is `;` opens as one column where it is `,`, and the reverse. The workaround is Excel's *Data → From Text/CSV*.
- One fix at a time (no batch fixes until MG-12).
- Revit asks about the unsigned add-in after every deploy; there is no code signing.

## 8. Environment notes

- `MG_V02_TEST.rvt` was saved during this session with edits made outside ModelGuard. Its scan baseline is now **0 issues** with the global settings. Wall 353792 has TFM `hfdjgkvkh`. Revit's backup of the previous version is `MG_V02_TEST.0001.rvt`.
- Revit currently runs the `118ab86` build, loaded with "Load Once". `6c031c0` is built but not deployed.
- All test settings and code-list files created during testing were deleted.
- Nothing has been pushed to a remote. `v0.2.0` is a local tag.

## 9. Next steps

1. **Deploy `6c031c0`** and check the "Not verified" label and the underscore display (about 5 minutes).
2. **You:** worksharing ownership test, design-options procedure, open a CSV in Excel. This finishes MG-11 and Gate D in full.
3. **MG-12, batch fixes:** design review with you first, because it is the first feature that writes to many elements at once.
4. **MG-14, BCF export:** choose the coordination tool to test the import in.
5. **Release v0.3** with MG-13 (and MG-12 or MG-14 when done).
