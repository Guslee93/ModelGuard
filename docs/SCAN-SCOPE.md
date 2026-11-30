# Scan scope: phases and design options

**Plan items:** MG-02 (spec), MG-03 (phase filter), MG-04 (design-option filter)
**Status:** Implemented and unit-tested. **Not yet verified in Revit** (see the test procedure below).

Every rule checks the same set of elements. `ScanScope` (`src/ModelGuard/Services/ScanScope.cs`) is built once per scan, and each rule skips the elements it excludes. The decision itself is in `ScopeDecision` (`src/ModelGuard/Services/ScopeDecision.cs`), which has no Revit types so it can be unit-tested (`tests/ModelGuard.Tests/ScopeDecisionTests.cs`).

The dashboard shows the scope under the model name, for example:

```
Phase: New Construction   ·   main model + primary options   ·   skipped 3 element(s): 2 demolished, 1 temporary
```

## Settings

In `ModelGuard.settings.json`, section `Scope`. Settings files from v0.1 have no `Scope` section; they get the defaults below.

| Setting | Default | Meaning |
|---|---|---|
| `Phase` | `""` | Phase to evaluate elements against. Empty means the **last phase** in the project. A name that doesn't exist stops the scan with a list of the model's phases; ModelGuard does not guess. |
| `IncludeExisting` | `true` | Check elements built in an earlier phase that still exist. |
| `IncludeDemolished` | `false` | Check elements demolished in the scanned phase. |
| `IncludeTemporary` | `false` | Check elements created and demolished in the scanned phase. |
| `DesignOptions` | `MainAndPrimary` | `MainModelOnly`, `MainAndPrimary` or `All`. |

## Decision table

Phase status is Revit's `Element.GetPhaseStatus(phase)` for the scanned phase.

| Phase status | In scope? | Reason shown when skipped |
|---|---|---|
| New | Always | — |
| Existing | If `IncludeExisting` | existing |
| Demolished (in this phase) | If `IncludeDemolished` | demolished |
| Temporary | If `IncludeTemporary` | temporary |
| Past (demolished in an earlier phase) | Never | demolished in an earlier phase |
| Future (created in a later phase) | Never | created in a later phase |
| No phases (`HasPhases()` false **and** no created phase) | Always | — |
| Revit reports `None` | Always | — |

Revit's **infill walls** (the wall Revit puts in the opening when a hosted door or window is demolished) report `HasPhases()` false but have a created phase, and `GetPhaseStatus` gives them a real status. So they follow the table like any other element: *New* in the demolition phase, *Future* before it. They are created in the demolition phase, so with default settings they count as new elements and need TFM and MMI.

| Design option | `MainModelOnly` | `MainAndPrimary` | `All` |
|---|---|---|---|
| Main model (no option) | ✔ | ✔ | ✔ |
| Primary option | ✘ in a design option | ✔ | ✔ |
| Secondary option | ✘ in a secondary design option | ✘ in a secondary design option | ✔ |

If both apply, the phase reason is shown. Each skipped element is counted once per scan, even when several rules see it.

## Why these defaults

- **Last phase, not the active view's phase.** ModelGuard runs from a modeless window, so the "active view" can change between scans and the result would depend on which view happened to be open. The last phase is the as-built state the model is delivered in. Projects that deliver per phase can set `Phase`.
- **Existing included.** In a renovation, existing doors in fire-rated walls still need a rating, and MMI applies to existing elements too. Projects that only take responsibility for new work can set `IncludeExisting` to `false`.
- **Demolished and temporary excluded.** They won't exist in the delivered building, so missing data on them is not a delivery problem. This was the main false-positive source in the v0.1 review.
- **Primary options included, secondary excluded.** This matches what Revit shows in views by default. Secondary options are alternatives, and counting them inflates the issue total with near-duplicates.
- **Unknown phase status included.** Hiding elements that can't be classified would hide problems silently.

## What scope does not affect

- **Linked models** are never scanned. Rules collect from the host document only.
- **Type parameter fixes** still list and change **every** instance of the type, including instances outside the scan scope. The write affects them all, so the confirmation must show them all.
- **Host walls.** For `HostWallFireRated`, a door's host wall is read for its fire rating whatever the wall's own phase. A new door in a demolished rated wall is unusual and is still checked.

## Test procedure in Revit

### Phases (planted test data)

The test-data add-in (`ModelGuard.TestSetup`) has been removed from the repository. To recreate the planted test data, restore it from git history with `git checkout f7ab705 -- src/ModelGuard.TestSetup`, build it with `dotnet build src/ModelGuard.TestSetup -c Release`, and, with Revit closed, copy from `src/ModelGuard.TestSetup/bin/Release/net8.0-windows` the file `ModelGuard.TestSetup.addin` to `%APPDATA%\Autodesk\Revit\Addins\2025\` and `ModelGuard.TestSetup.dll` to `%APPDATA%\Autodesk\Revit\Addins\2025\ModelGuard.TestSetup\`. `scripts/deploy.ps1` no longer deploys it, and removes an old copy.

1. In a disposable `…TEST….rvt` with at least two phases (the default architectural template has *Existing* and *New Construction*), run **Create Test Data** if it hasn't been run.
2. Scan with ModelGuard and note the counts per rule and the scope line.
3. Run **Create Phase Test Data → Yes**, then scan again. Demolishing the temporary and the demolished door makes Revit add 2 infill walls. The command gives them valid TFM and MMI, so they don't change the counts below. "See details" lists their IDs.

| Settings | Fire rating | TFM | MMI | Skipped (added) |
|---|---|---|---|---|
| Defaults | +2 | +0 | +0 | +3 (2 demolished, 1 temporary) |
| `"IncludeDemolished": true` | +3 | +0 | +2 | +1 (1 temporary) |
| `"IncludeExisting": false` | +1 | +0 | +0 | more: every existing element in the model |
| `"Phase": "Existing"` | see note | | | | 
| `"Phase": "Nonexistent"` | scan stops with a message listing the model's phases | | | |

Note on `"Phase": "Existing"`: compare against totals, not the "+" column, because everything modeled in *New Construction* (including the main test data) becomes *created in a later phase* and drops out. From the phase set alone: wall B, wall C and both doors in wall B are *New* in that phase, so expect **fire rating 2** (both doors in wall B) and **MMI 2** (wall C and the later-demolished door, both empty). Wall A and its two doors are skipped as *created in a later phase*.

### Design options (manual; the Revit API cannot create design options)

1. Manage → Design Options → create an option set with two options (Revit makes the first one primary).
2. Make the primary option active, place a `MG_Test Door NoRating` door in the `MG_Test EI60 Wall` wall. Repeat in the secondary option.
3. Set the active option back to Main Model and scan.

| `DesignOptions` | Fire rating change |
|---|---|
| `MainAndPrimary` (default) | +1, scope line shows 1 skipped "in a secondary design option" |
| `MainModelOnly` | +0, 2 skipped |
| `All` | +2, none skipped for options |

Record the results in `docs/SCAN-BASELINE.md`.
