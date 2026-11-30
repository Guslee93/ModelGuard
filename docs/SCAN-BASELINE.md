# Scan baseline

**Plan items:** MG-01 (reproduce the v0.1 baseline), MG-03/04 verification, MG-05 (larger-model scan)
Fill in from real Revit runs only. Leave a cell empty rather than estimating.

The test-data add-in (`ModelGuard.TestSetup`) has been removed from the repository. To recreate the planted test data, restore it from git history with `git checkout f7ab705 -- src/ModelGuard.TestSetup`, build it with `dotnet build src/ModelGuard.TestSetup -c Release`, and, with Revit closed, copy from `src/ModelGuard.TestSetup/bin/Release/net8.0-windows` the file `ModelGuard.TestSetup.addin` to `%APPDATA%\Autodesk\Revit\Addins\2025\` and `ModelGuard.TestSetup.dll` to `%APPDATA%\Autodesk\Revit\Addins\2025\ModelGuard.TestSetup\`. `scripts/deploy.ps1` no longer deploys it, and removes an old copy. The results below are a historical record made with it.

Deploy the build under test first (Revit closed):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\deploy.ps1
```

## Run log

**12 Oct 2026**, build `master` @ `b217b5e`, Revit 2025 (25.0.2.419). Test file `MG_V02_TEST.rvt` was newly created from `DefaultMetric.rte`, with phases *Existing* and *New Construction*, and is in `Desktop\Rvt Plugins oct\test-models`. Run by Claude, using the ModelGuard window (clicked through the UI) and the Revit MCP bridge, which called `ModelScanner.Scan` with settings overridden in memory (`ModelGuard.settings.json` was not edited). In the tables below, **UI** means checked in the ModelGuard window and **bridge** means checked through the scanner call.

## 1. v0.1 baseline (MG-01)

Optional. To deploy the original build: `git checkout v0.1.0`, deploy, test, then `git checkout master` and deploy again.
*v0.1.0 itself was not redeployed. These rows were run against the current build.*

| Step | Expected (from STATUS.md) | Actual | OK? |
|---|---|---|---|
| Fresh `…TEST….rvt`, Create Test Data, scan: fire rating | 2 issues, 3 of 4 doors in rated walls | 2 issues (353816, 353817), "3 of 4 doors are in fire-rated walls" (UI + bridge) | ✔ |
| TFM / MMI issues from test data | 1 / 2 (plus pre-existing elements) | 1 / 2 (353792; 353793 '250', 353794 empty). The new file had no pre-existing elements | ✔ |
| Select Element on a door issue | selects and zooms | selects 353816 and zooms; Properties shows the door (UI) | ✔ |
| Fix type parameter → Yes | warns "2 elements", rescan clears both | warns **3 element(s)** (353816, 353817, 353818), sets `EI 60`, automatic rescan shows fire rating 0 (UI) | ✔ * |
| Ctrl+Z | value restored | type Fire Rating back to empty (bridge); rescan shows 2 door issues again (UI) | ✔ |

\* The expected value looks wrong, not the build. `MG_Test Door NoRating` has 3 instances: the 2 in the EI 60 wall, plus 353818 in the plain wall, which isn't required to have a rating. The v0.1.0 test data places the same 3. A type write changes all 3, so the confirmation should list all 3 (see `SCAN-SCOPE.md`, "What scope does not affect"). STATUS.md's M5 note ("2 elements") is probably a recording slip.

## 2. Current build on the same test file

| Check | Expected | Actual | OK? |
|---|---|---|---|
| Scope line under model name | `Phase: <last phase> · main model + primary options · …` | `Phase: New Construction · main model + primary options · no elements skipped` (UI) | ✔ |
| Counts before Create Phase Test Data | same as section 1 | fire 2 / TFM 1 / MMI 2 | ✔ |
| After Create Phase Test Data | fire +2, TFM +0, MMI +0, skipped +3 (2 demolished, 1 temporary) | fire **+2** (353845 new, 353847 existing), skipped **+3** (2 demolished, 1 temporary), but TFM **+2** and MMI **+2** (353850, 353851) (UI + bridge) | ✔ for the filter; expectation incomplete (see A below) |
| `IncludeDemolished: true` | fire +3, MMI +2, skipped +1 temporary | fire **+3** (adds 353848), MMI +2 planted (353834, 353848) on top of the 2 infill walls, skipped **1 temporary** (bridge) | ✔ |
| `IncludeExisting: false` | fire +1 | fire **+1** (353845 only); skipped 5: 2 existing, 2 demolished, 1 temporary (bridge) | ✔ |
| `IncludeTemporary: true` (extra check) | not in table | fire +1 (353846), MMI +1 (353846); skipped 2 demolished (bridge) | ✔ |
| `"Phase": "Existing"` | fire 2 (both doors in wall B), MMI 2 (wall C, demolished door) | fire **2** (353847, 353848) ✔. MMI **4** and TFM **2**: the 2 infill walls are included although they are *Future* in Existing (bridge) | ✘ **bug B** |
| `"Phase": "Nonexistent"` | scan stops, lists the phases | stops: "Phase 'Nonexistent' … does not exist in this model. Phases in this model: Existing, New Construction. …" (bridge, so the message text was checked but not the dialog) | ✔ |
| Design options (manual procedure) | see `docs/SCAN-SCOPE.md` | not run (needs manual setup) | |
| Show: filter → one rule | "n of N issue(s)", only that rule's rows | "TFM classification" → `3 of 11 issue(s)`, only TFM rows (UI) | ✔ |
| Fix with filter active | correct element changes, filter kept after rescan | TFM on 353850 set to `TEST-TFM`; only 353850 disappeared; filter kept; `2 of 10 issue(s)` (UI) | ✔ |
| Export CSV (all rules, then filtered) | opens in Excel in columns, Æ Ø Å correct | Both files written: 10 rows, `Filter = All rules`; 2 rows, `Filter = TFM classification`. UTF-8 with BOM, `,` delimiter (this machine's list separator), quoting correct, `·` intact. **Not opened in Excel** (not installed). Æ Ø Å: wall type temporarily renamed `MG_Test Plain Wall Dør ÆØÅ æøå`, scanned and exported through the deployed code: BOM present, `Æ Ø Å` written as `c3 86 c3 98 c3 85`, name restored afterwards (bridge) | ✔ except Excel |
| Fix on an element inside a model group | explained refusal before confirmation | See C below. Refused with explanation when the group is placed twice; allowed with one copy, as Revit allows (bridge, new build loaded in memory) | ✔ after fix C |

### A. Revit infill walls (test-data expectation, not a scanner bug). **Fixed**, see the re-run below

When a door hosted in a wall is demolished, Revit fills the opening with an **infill wall** of the host's type, created in the demolition phase. Create Phase Test Data demolishes two doors in *New Construction* (the temporary door in wall A and the demolished door in wall B), so Revit adds 353850 (in wall A) and 353851 (in wall B). Each is about 0.92 m wide, at x ≈ 69 m, and has empty TFM and MMI. In the scanned phase they are *New*, so including them is correct, and in a real project they need TFM and MMI as well. The fix belongs in `CreatePhaseTestDataCommand`: set TFM/MMI on the infill walls, or change the expected counts to TFM +2 / MMI +2.

### B. Infill walls ignore the phase filter (scanner bug). **Fixed**, see the re-run below

Revit reports `HasPhases() == false` for the infill walls, but `GetPhaseStatus()` still returns a real status (*Future* in Existing, *New* in New Construction; `CreatedPhaseId` = New Construction). `ScanScope.PhaseOf` returns `NotPhased` (always included) whenever `!HasPhases()`, so these walls are scanned even in a phase where they don't exist yet. This has no effect with default settings, where they are *New* in the last phase. It does affect `Scope.Phase` set to an earlier phase, and probably also infill walls that are themselves demolished later. Suspected fix: trust `GetPhaseStatus` (or a valid `CreatedPhaseId`) before falling back to `HasPhases()`, and add a test for the case "HasPhases false, status Future".

### C. Group preflight was too strict (fixed)

Wall 353794 (instance parameter MMI, not "vary by group instance") was put in group 353874. Writing MMI through the API, with a failure handler recording what Revit posts at commit and then rolling back:
- **1 copy of the group:** Revit posts only a *warning*: "A group has been changed outside group edit mode. The change is being allowed because there is only one instance of the type." ModelGuard refused this anyway.
- **2 copies:** Revit posts an *error*: "Changes to groups are allowed only in group edit mode…", default resolution *Ungroup*. ModelGuard's refusal is correct here.

Fix: `FixDecision.GroupBlocksEdit` refuses only when the group type is placed more than once, and the message now says how many times. Checked in Revit with the new build loaded in memory: 2 copies, refused ("placed 2 times"); 1 copy, plan for 353794. The second copy was deleted; group 353874 (1 copy) is still in `MG_V02_TEST.rvt` for a UI check after the next deploy.

### Re-run after fixing A and B

**12 Oct 2026**, same Revit build, working tree on top of `b217b5e`.
- **Scanner (B):** `ScanScope` now reads `GetPhaseStatus` when an element has `HasPhases()` or a created phase (`ScopeDecision.HasPhaseStatus`, with unit tests).
- **Test data (A):** `CreatePhaseTestDataCommand` finds the infill walls Revit adds and gives them `TEST-TFM` / `300`.

The old phase test data was deleted from `MG_V02_TEST.rvt` (wall type `MG_Test Phase EI60 Wall` with its walls, infill walls and doors), which brought the base back to fire 2 / TFM 1 / MMI 2. Create Phase Test Data was then run again in the UI; "See details" listed infill walls 353872 and 353873 with TFM/MMI set. Scans were run through the bridge.

| Settings | Fire | TFM | MMI | Skipped | Expected (`SCAN-SCOPE.md`) | OK? |
|---|---|---|---|---|---|---|
| Defaults | 4 (+2) | 1 (+0) | 2 (+0) | 2 demolished, 1 temporary | +2 / +0 / +0, +3 skipped | ✔ |
| `IncludeDemolished: true` | 5 (+3) | 1 | 4 (+2) | 1 temporary | +3 / +0 / +2, +1 skipped | ✔ |
| `IncludeExisting: false` | 3 (+1) | 1 | 2 | 2 existing, 2 demolished, 1 temporary | fire +1 | ✔ |
| `IncludeTemporary: true` | 5 | 1 | 3 | 2 demolished | (not in table) | ✔ |
| `"Phase": "Existing"` | 2 (353869, 353870) | 0 | 2 (353856, 353870) | 13 created in a later phase | fire 2, MMI 2 | ✔ |
| `"Phase": "Nonexistent"` | stops and lists *Existing, New Construction* | | | | stops, lists phases | ✔ |

Before the test data was recreated, the fixed scanner was also run on the old data, where the infill walls still had empty values. With `Phase: Existing` it gave fire 2 / TFM 0 / MMI 2 (it was MMI 4 / TFM 2 before the fix), so the walls are now skipped as *created in a later phase*. Across the whole model, 3,258 elements have `HasPhases()` false; only the 2 infill walls had a created phase, and reading `CreatedPhaseId` threw on none of them.

## 3. Larger model (MG-05)

**13 Oct 2026**, run through the bridge: the model was opened in the background (not saved) and `ModelScanner.Scan` was called with the deployed `ModelGuard.settings.json`.

| Field | Value |
|---|---|
| Model (name, source, authorized?) | `Snowdon Towers Sample Architectural.rvt`, Autodesk sample installed with Revit (`C:\Program Files\Autodesk\Revit 2025\Samples`). Authorized: shipped by Autodesk for this use |
| Revit build | 2025 (25.0.2.419) |
| Phases in model / scanned phase | Legends, Existing, New Construction / New Construction |
| Design option sets | 2 (Twisty Trellis\* / Simple Dome; Continuous Bleachers no Stairs / Middle Stair\* / Blank / Generative; \* = primary) |
| Settings used | default |
| Scan duration | **2.2 s** for the scanner call (1.5 s on a second run). Opening the model took 49 s. Not measured as click-to-results in the UI |
| Model size | 37,797 non-type elements |
| Elements skipped by scope (from scope line) | 23: 17 in a secondary design option, 6 demolished in an earlier phase |

| Rule | Elements checked | Issues | Notes |
|---|---|---|---|
| Door fire rating | 132 → **85** after fix D | 19 → **20** after fix D | "132 of 142 doors are in fire-rated walls" before the fix; 85 after |
| TFM | 1,564 | 1,564 | Every element: parameter not found (US model, no TFM parameter). Correct, but see E |
| MMI | 1,564 | 1,564 | Same as TFM |

**Unexpected results.**

| Element ID | Rule | Problem | Suspected cause |
|---|---|---|---|
| 47 doors in walls with Fire Rating `NR` | Door fire rating | False positive: `NR` (not rated) counted as fire-rated, so these doors were required to have a rating | Any non-empty value counted as a rating. **Fixed (D)** |
| 9 doors with Fire Rating `NR` in 2 HR / 4 HR walls | Door fire rating | False negative: `NR` on the door counted as a rating | Same cause. **Fixed (D)**: now reported as "Fire rating is 'NR', which means not rated" |
| `Door-Opening: 60" x 84"` | Door fire rating | Possibly a false positive: a cased opening, not a door leaf | Opening families are in the Doors category. Needs a decision: exclude by family name in settings? |
| Exterior doors `NR` in 2 HR exterior walls (5) | Door fire rating | Possibly intended: an exterior wall can be rated for fire spread to neighbours without the door needing a rating | Domain judgement for the fire consultant; the rule can't tell |

### D. "Not rated" values (fixed)

`DoorFireRatingSettings.NotRatedValues` (default `NR, N/A, -, 0, Ingen, None`, compared ignoring case and spaces). A wall with one of these does not require a rated door. A door with one of these in a rated wall is reported. Existing settings files without the key get the defaults.

### E. Missing parameter floods the list (fixed 13 Oct, see `OPEN-QUESTIONS.md` Q7)

When the TFM or MMI parameter doesn't exist in the project at all, every element gets its own row: 3,128 rows saying the same thing. One project-level message per rule ("TFM does not exist in this project; add it as a project parameter") would be clearer. Not changed yet, because it changes the issue list and the CSV.

## 4. Settings editor and project settings (MG-08, MG-09)

**13 Oct 2026**, build `7c315e6` deployed, Revit 2025, `MG_V02_TEST.rvt`, clicked through in the UI. The model had been saved with changes made between sessions, so its baseline scan was **0 issues** (5 of 6 doors in fire-rated walls, 14 elements for TFM/MMI).

| Check | Result | OK? |
|---|---|---|
| Status line without a project file | names the global file and "create MG_V02_TEST.modelguard.json next to the model to override" | ✔ |
| Settings… opens on the file in effect | *All models* selected, every field filled from the global file | ✔ |
| Check parameters | Fire Rating: type parameter on all 6 doors and 8 walls. TFM/MMI: instance on all 8 walls and 6 doors. Windows/floors/roofs: no elements | ✔ |
| Switch to *This model only* without edits | no question, hint text changes | ✔ |
| Switch back with an unsaved edit (MMI allowed = `400`) | asks; *No* keeps the edit and the selection | ✔ |
| Save and rescan to the project file | file holds only `SchemaVersion` and `Mmi.AllowedValues: ["400"]`; status "Settings saved to …MG_V02_TEST.modelguard.json. Model rescanned."; 0 → **13 issues** | ✔ |
| Path shown on the radio button | showed `MGV02_TEST`: WPF hid the first `_`. **Fixed** after the run (not re-run in Revit) | ✘ → fixed |

The test project file was deleted afterwards, so the model is back on the global settings.

## 5. Approved TFM codes (MG-13)

**13 Oct 2026**, build `118ab86` deployed, `MG_V02_TEST.rvt`, clicked through in the UI. A temporary project file pointed `Tfm.ApprovedCodesFile` at a list holding only `231` and `241`. Both files were deleted afterwards.

| Check | Result | OK? |
|---|---|---|
| Scan with the list | TFM: 14 issues, all "not in the approved TFM code list (mg13-test-koder.csv)", including the one wall with `hfdjgkvkh`; summary "Checked against 2 approved code(s)" | ✔ |
| Fix with `999` | refused before confirmation: "'999' is not in the approved code list (…mg13-test-koder.csv)" | ✔ |
| Fix with `231` | confirmation shown (old `hfdjgkvkh`, new `231`); cancelled with **No**, model unchanged | ✔ |
| List file missing | 1 issue "14 filled-in value(s) … not verified (file not found)"; summary explains; no value called invalid | ✔ |
| Scope column for that row | said "Missing"; now "Not verified" (fixed after the run, unit-tested) | ✘ → fixed |

## 6. ModelGuard 2.0 M1: check IDs, health score, ruleset (M1 gate)

**26 Oct 2026**, branch `mg2/m1-engine` @ `ee11f0f` deployed, Revit 2025, local copy `ClientModel_local.rvt` of the
Example Project ARK model (central `ClientModel.rvt`, project file `ClientModel.modelguard.json`).
Run by Claude through computer use at Gustav's request; the model was never saved (Undo greyed, no save prompt on close).
The baseline was exported from the build installed before M1 (21 Oct, `bcd0509`). Both CSVs are in `docs\baseline\`
(git-ignored: project data).

| Check | Result | OK? |
|---|---|---|
| Same findings as before M1 | `m1-before.csv` vs `m1-after.csv`: 15,807 rows each, **0 rows differ** (scan time ignored); the only new column is `Check`, filled on every row | ✔ |
| Health score card | 69 / 100, "Below the pass mark · passes at 90"; 6,959 critical · 3,009 warning · 5,626 info; scan 41.9 s | ✔ |
| Severity filter | Critical leaves 5 checks; their open counts add up to 6,959 | ✔ |
| Ruleset disables CL-03 | 15,807 → 15,731 issues (CL-03 had 76); warnings 3,009 → 2,933; score 69 → 68 | ✔ |
| Unknown ID `CL03` | red status "Ruleset.Checks.CL03: unknown check ID. Scanned with the last valid settings…"; results kept | ✔ |
| Broken JSON (missing `}`) | red status naming the file and "LineNumber: 32", last valid settings kept | ✔ |
| ModelGuard 1.0 | 15,807 issues; per-rule counts equal the 2.0 check IDs (TFM 6,671 = CL-01+02+03, MMI 6,975 = MM-01+02, warnings 1,793 = MH-01+02, rooms 9 = RM-01+04) | ✔ |

Check IDs in the after export: CL-01 157, CL-02 6,438, CL-03 76, FR-01 359, MH-01 792, MH-02 1,001, MM-01 1,349,
MM-02 5,626, RM-01 5, RM-04 4. The project file was restored byte for byte afterwards.

### F. System-number notes counted as critical format errors (fixed in `6c59d0b`, re-run in Revit 26 Oct)

3,720 of the 6,438 CL-02 rows were only the PA 0805 2.2.1.2 system-number note on a valid TFM. They are now **CL-11**
(Warning, Guided), which leaves 2,718 real CL-02 format errors. Same review: elements whose parameter is missing or
ambiguous leave the scope of that rule's checks instead of counting as passing them. Measured after the fixes (`a654540`, 26 Oct 19:48): **76 / 100** (was 69): 3,239 critical (6,959 − 3,720),
6,729 warning (3,009 + 3,720), 5,626 info; 15,807 issues as before; CL-02 2,718, CL-11 3,720.

## 7. ModelGuard 2.0 M2: pane and isolate (M2 gate)

**27 Oct 2026**, branch `mg2/m2-pane`, Revit 2025, local copy `ClientModel_local.rvt`. Run by Claude: the
Self-test button (JSON in `Documents\ModelGuard\selftest`) plus computer use for what the log can't show. Times in
seconds. *Own work* is ModelGuard's part up to the transaction commit; *total* adds the commit (Revit regenerating the
ModelGuard view), activating the view and Revit's redraw.

| Run | Scan | RM-01 (5) | FR-01 (359) | MM-01 (1,349) | CL-02 (2,718) |
|---|---|---|---|---|---|
| 1: `476e146`, own work timed after the commit | 34.3 | 36.5 / 151.9 ¹ | 1.99 / 11.9 | 8.47 / 9.4 | 7.90 / 8.1 |
| 2: `c7af07f`, own work timed before the commit, view shaded | 36.0 | 22.3 / 45.9 ¹ | **0.47** / 7.1 | **0.62** / 5.8 | **0.57** / 5.8 |
| 3: `abe0797`, fill pattern and sets cached, filter-use check; view already in the model | 28.5 | 10.5 / 15.6 ² | **0.02** / 4.8 | **0.25** / 4.6 | **0.31** / 4.3 |

¹ The first isolate of a session creates the ModelGuard view (the model is never saved here, so every session makes it
again; S2 finding F4). In a model where the view exists, that cost goes away.
² Run 3 found the view saved in the local copy (see STATUS): the first isolate of a session still pays the view lookup
by name (~2–3 s, F5) and the once-per-session check that no other view uses ModelGuard's filters.

Both runs: score 76, 15,807 issues; the {3D} view and the active view unchanged (fingerprints); nothing of ModelGuard's
left in the ModelGuard view after Clear. Target own work < 1 s: **met** (run 2) for every isolate except the one that
creates the view.

Isolating from the pane (computer use, run 1 build) is much slower than inside the self-test, because closing or docking
the pane cleared the greying, and the next isolate then re-greys ~110 categories and Revit regenerates the whole view:
RM-01 207 s own work / 270 s total, FR-01 284 s / 287 s (both timed after the commit, so mostly regeneration). Docking no
longer clears (`c7af07f`); keeping the greying between isolates is an open point (it conflicts with SAFE-07's "removes
its overrides when the pane closes").

| Gate check (Task 8 step 3) | Result | OK? |
|---|---|---|
| 3.1 View after isolating | Section box around the findings; in **hidden line** the 60 % transparency doesn't show, so walls hide red doors. In **shaded** the model is see-through grey and the red doors show inside it. Fixed: the view is now shaded with edges | ✔ after fix |
| 3.1 Rooms (RM-01) | Rooms have no 3D geometry: nothing red to see; `ShowElements` also jumped to a floor plan (fixed: no more `ShowElements` on isolate) | ⚠ open point |
| 3.2 Undo | Each isolate is one undo step named "ModelGuard: isolate"; clears are "ModelGuard: clear isolate" | ✔ |
| 3.3 Other model | New project active → banner "This dashboard shows ClientModel_local. [Scan Project1]"; a check row click → "The active model (Project1) is not the one that was scanned…" | ✔ |
| 3.4 Pane closed while isolated | Seen through docking (Revit reports it as hidden): one "ModelGuard: clear isolate", no colours or section box left. The pane's × didn't react to computer-use clicks | ✔ |
| 3.4/3.5 Close while isolated | No error dialog; Revit closed. **Run 2's close chose "Save locally" by mistake** (click offset in the dialog; journal TaskDialogResult 1002): the local copy was saved with the ModelGuard view and two empty selection sets. Central untouched | ⚠ see STATUS |
| Initial pane width | Floating it opened wide; docked it opened at its minimum width (~320 px), not 420 px | ⚠ open point |
| Info findings colour | Code: everything not Critical goes in the amber set; the log shows MM-01 (Warning) amber `#F59E0B` | ✔ (by code) |
