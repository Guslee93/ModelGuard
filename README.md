# ModelGuard

A BIM model quality-control assistant that runs inside Autodesk Revit 2025.

ModelGuard scans the open model for missing or invalid information (door fire ratings, TFM classification, MMI levels), lists every issue in a dashboard, takes you to the affected element, and lets you correct a value safely, one confirmed change at a time.

> Built as an MVP for an interview with Reope. The code was written with AI assistance (Claude Code, with an independent review by OpenAI Codex). Product decisions, BIM rules and all in-Revit testing were done by me.

---

## Feature status

| Feature | Status | Evidence |
|---|---|---|
| Add-in loads in Revit 2025, ribbon tab + button | ✅ Verified | `MG_V02_TEST`, Snowdon Towers sample |
| Door fire-rating check (doors in fire-rated walls) | ✅ Verified | Test data: 3 of 4 doors in scope, 2 issues; values such as `NR` count as not rated (Snowdon Towers, `docs/SCAN-BASELINE.md` D) |
| TFM classification check | ✅ Verified | Matches planted test data |
| MMI check (empty or not an allowed level) | ✅ Verified | Invalid `250` and empty values detected |
| Issue dashboard, Select Element, Fix Selected, rescan, Ctrl+Z | ✅ Verified | Re-run 12 Oct 2026 (`docs/SCAN-BASELINE.md` section 1) |
| Phase and design-option scan scope | ✅ Verified for phases, ⚠️ design options only on Snowdon Towers | Controlled phase tests match; 17 secondary-option elements skipped on Snowdon Towers. Manual design-option procedure not run |
| Filter issues by rule | ✅ Verified | Filter kept after a fix; "2 of 10 issue(s)" |
| Export issues to CSV | ✅ Verified, ⚠️ not opened in Excel | BOM, quoting, Æ Ø Å from real model data checked byte by byte |
| Fix preflight: model groups | ✅ Verified | Refused only when the group is placed more than once, as Revit does |
| Fix preflight: worksharing ownership, read-only model | ⚠️ Implemented, not tested | Needs a workshared model and a second user |
| Large model | ✅ Measured | Snowdon Towers, 37,797 elements: about 2 s per scan |
| Per-project settings | ✅ Verified | Saved from the editor, applied on rescan (`docs/SCAN-BASELINE.md` section 4) |
| Settings editor with parameter check | ✅ Verified | Clicked through in Revit; see `docs/SETTINGS.md` |
| Approved TFM / NS 3451 code lists | ✅ Verified | Invalid, missing and not-verified values reported apart; fixes refused unless on the list (`docs/SETTINGS.md`) |
| TFM structure, 3 parts and suggestions | ⚠️ Implemented, not tested in Revit | Explains why a TFM is wrong, shows Plasserings-/Systemforekomst-/Komponenttype-ID, suggests values only from the model; 199+ unit tests (`docs/SETTINGS.md`) |
| MMI delivery target (MMI 400 / 500) | ⚠️ Implemented, not tested in Revit | `Mmi.TargetLevel`; BEP 12 (`docs/SETTINGS.md`) |
| Revit warnings (duplicates, overlaps, joins) and room checks | ⚠️ Implemented, not tested in Revit | BEP 14 / 14.3; off by default (`docs/SETTINGS.md`) |
| Property requirements table (acoustic rating first) | ⚠️ Implemented, not tested in Revit; needs the project's egenskapsmatrise | Exact names, allowed values, formats, conditions such as "door in a wall with an acoustic requirement" (`docs/REQUIREMENTS.md`) |
| Before delivery checklist, dated self-check report | ⚠️ Implemented, not tested in Revit | File name, coordinates, units, links, sheet numbers; egenkontroll per BEP 13.1 (`docs/SETTINGS.md`) |
| Batch fixes, BCF, more rules | 📋 Planned | See `docs/PLAN.md` (MG-12, MG-14) and `docs/BEP-PLAN.md` step 6 |

---

## How it works

```
Revit ribbon button
      │
      ▼
LaunchModelGuardCommand ──► opens ModelGuardWindow (modeless WPF) and runs a scan
                                   │
         button clicks ────────────┤  (never touch the Revit API directly)
                                   ▼
                            RevitDispatcher  ── ExternalEvent ──►  Revit runs the work
                                                                   on its own thread
                                   │
            ┌──────────────────────┼─────────────────────────┐
            ▼                      ▼                          ▼
      ModelScanner           ElementSelector            ParameterFixer
   runs every enabled       select + zoom, checks       Prepare: validate, find
   IValidationRule          element still exists        every affected element
   (read-only)              (read-only)                 Confirm: user says Yes
                                                        Apply: one Transaction
```

| Folder | Responsibility |
|---|---|
| `Commands/` | Ribbon command (entry point from Revit) |
| `Rules/` | Validation rules. Each implements `IValidationRule` and only reads the model |
| `Services/` | Scanning, parameter reading, selection, the ExternalEvent bridge, and `ParameterFixer`, the **only** code that writes to the model |
| `Models/` | Plain data: `ModelIssue`, scan results, settings |
| `UI/` | The dashboard window |

**Adding a rule** means writing one class that implements `IValidationRule` (or subclasses `RequiredParameterRule`) and registering it in `ModelScanner`. The dashboard and the fix workflow work with it automatically.

### Safety rules built into the code

- Scanning and selecting never open a transaction.
- No value is ever invented. The fix field starts empty, and an empty value is refused.
- Every change needs an explicit **Yes** (the default is No). The confirmation shows the old and new value, whether it is a type or instance parameter, and **how many elements a type change affects, with their IDs**.
- Each change is one transaction. If Revit rejects the value or anything fails, the change is rolled back and the user is told nothing changed.
- Before changing anything, the fix re-checks the element (by its permanent `UniqueId`), the active document, and that the parameter name is not ambiguous.
- Before asking for confirmation, the fix checks for conditions where Revit would refuse the change and explains them: model opened read-only, an instance parameter on an element inside a model group that is placed more than once (unless the parameter varies by group instance), and in workshared models an element or workset owned by someone else, or changed or deleted in central since the last reload. These checks only read; they never check out or borrow elements.
- ModelGuard never deletes elements, creates parameters, synchronises with central, or touches linked files.

---

## Installation (Revit 2025)

**Requirements:** Windows, Revit 2025, .NET 8 SDK (only for building from source).

### Option A: from the release zip
1. Download `ModelGuard-Revit2025.zip` from the [latest release](../../releases/latest).
2. Right-click the zip → **Properties** → tick **Unblock** → **OK** (Windows blocks DLLs downloaded from the internet).
3. Close Revit.
4. Unzip it into `%APPDATA%\Autodesk\Revit\Addins\2025\` (paste that path into the File Explorer address bar).
   You should end up with `ModelGuard.addin` + a `ModelGuard\` folder (1.0) and `ModelGuard2.addin` + a `ModelGuard2\` folder (2.0).
5. Start Revit and choose **Always Load** (or **Load Once**) when asked about each add-in. Both appear on the ModelGuard ribbon tab.

ModelGuard only reads the model until you approve a change, and every approved batch is one undo step (Ctrl+Z). Still, try it on a copy of a model first. To uninstall, delete the two `.addin` files and the two folders.

### Option B: build from source
```powershell
powershell -ExecutionPolicy Bypass -File scripts\deploy.ps1
```
This builds ModelGuard and copies it into the Revit 2025 add-ins folder (and removes the old test-data add-in if present). Revit must be closed (it locks the DLLs).
`scripts\package.ps1` produces the release zip in `dist\`.

Revit asks again about the unsigned add-in each time the DLL changes. Choose **Always Load** (or **Load Once** while testing).

### Upgrading from v0.1
Install over the old version. Your `ModelGuard.settings.json` is kept: sections added since v0.1 (`Scope`, `SchemaVersion`, `DoorFireRating.NotRatedValues`) get their defaults until you change them. One behaviour change: walls and doors whose fire rating is `NR`, `N/A`, `-`, `0`, `Ingen` or `None` now count as **not rated**.

---

## Configuration

On first scan, ModelGuard creates `ModelGuard.settings.json` next to `ModelGuard.dll`; it applies to every model. A model can have its own `<model name>.modelguard.json` next to it that overrides only what differs. The easiest way to edit either is **Settings…** in the ModelGuard window, which also checks that the parameters exist in the open model. Changes apply at the next scan; no restart is needed. Details: `docs/SETTINGS.md`.

| Setting | Default | Meaning |
|---|---|---|
| `DoorFireRating.Scope` | `HostWallFireRated` | Which doors need a rating: `HostWallFireRated`, `AllDoors`, or `TypeNameContains` |
| `DoorFireRating.ParameterName` | `Fire Rating` | Parameter checked on the door or its type |
| `DoorFireRating.NotRatedValues` | `NR, N/A, -, 0, Ingen, None` | Values that mean "not rated" on walls and doors |
| `DoorFireRating.ExcludeFamilyNameContains` | empty | Door families to skip, by part of the family name (e.g. `Opening`) |
| `Tfm.ParameterName` / `Categories` | `TFM` / walls, doors, windows, floors, roofs | Uses Revit `BuiltInCategory` names, e.g. `OST_Walls` |
| `Tfm.ApprovedCodesFile` / `CodeMatch` | empty / `Exact` | The project's approved code list; `Prefix` lets `231` approve `231.01` |
| `Tfm.CheckStructure` and part parameters | off / empty | Check the TFM form and compare it with its three parts; see `docs/SETTINGS.md` |
| `Mmi.AllowedValues` | `000`–`700` levels | Leave empty to accept any non-empty value |
| `Scope.Phase` | `""` (last phase) | Phase that elements are evaluated against |
| `Scope.IncludeExisting` / `IncludeDemolished` / `IncludeTemporary` | `true` / `false` / `false` | Which phase statuses are checked |
| `Scope.DesignOptions` | `MainAndPrimary` | `MainModelOnly`, `MainAndPrimary` or `All` |

The scope applies to every rule and is shown on the dashboard under the model name. Full decision table and reasoning: `docs/SCAN-SCOPE.md`. A settings file from v0.1 has no `Scope` section and uses these defaults; add the section to change them.

Every rule can be switched off with `"Enabled": false`.

---

## Known limitations

- **Cloud and Revit Server models** can only use the global settings file (no folder for a project file).
- **Cased openings** (`Door-Opening` families) are in the Doors category and are checked like doors, unless the project excludes them with `DoorFireRating.ExcludeFamilyNameContains`.
- **CSV across languages:** a file made where the list separator is `;` opens as one column where it is `,` (and the other way round). Use Excel's *Data → From Text/CSV* in that case.
- **Exterior doors** in fire-rated exterior walls are reported if not rated; the rule can't tell whether the rating is only for the wall.
- One fix at a time; no batch corrections yet (MG-12).
- TFM codes are only checked against a code list if the project provides one (`Tfm.ApprovedCodesFile`).
- Not yet tested: worksharing ownership messages, design options set up by hand, opening the CSV in Excel.

---

## Exporting issues

**Export CSV…** saves the rows currently shown in the table. With a rule filter active, only that rule's issues are exported, and the file's `Filter` column says so.

- Columns: rule, category, element ID, unique ID, element, parameter, parameter scope (Type/Instance/Missing), current value, allowed values, issue, suggested action, TFM location / system / component type (parts), TFM suggestion, model title, model path, scan time, scan scope, filter.
- UTF-8 with BOM, so Excel shows Æ, Ø and Å correctly. The delimiter is the Windows list separator: `;` on a Norwegian system, `,` on an English one. That's what Excel expects when you double-click the file.
- Values that Excel would run as a formula (starting with `=`, `+` or `@`) get a leading `'`.
- There is no severity column yet. Rules don't have severities.
- If a parameter is missing from every element of a category, that's one row for the whole category, with an empty element ID.

---

## Test model setup

The test-data add-in (`ModelGuard.TestSetup`) used during development is not part of this public repository. `scripts/deploy.ps1` removes an old copy if one is installed. The verification results above were measured with that planted data: 4 walls and 4 doors with known fire-rating, TFM and MMI problems, plus a phase set (expected results in `docs/SCAN-SCOPE.md`).

---

## Project layout

```
BIM Guard/
├── src/
│   ├── Directory.Build.props        shared Revit 2025 / .NET 8 build settings
│   └── ModelGuard/                  the add-in
├── tests/ModelGuard.Tests/          unit tests for Revit-free logic (dotnet test)
├── scripts/deploy.ps1, package.ps1
├── docs/PLAN.md                     product action plan (v0.2)
├── docs/SCAN-SCOPE.md               phase / design-option scope spec and test procedure
├── docs/SCAN-BASELINE.md            in-Revit test results, Snowdon Towers baseline
├── docs/SETTINGS.md                 global and project settings, settings editor
├── docs/OPEN-QUESTIONS.md           decisions waiting for the product owner
├── docs/DEMO.md                     interview demo script
└── docs/INTERVIEW.md                presentation outline and talking points
```

---

## Feedback and licence

Found a problem or have an idea? Open an [issue](../../issues): say what you did, what you expected and what happened, and include the Revit version.

ModelGuard is free to **use**, including at work, but it is not open source: copying, changing, redistributing or selling it needs written permission. See [LICENSE](LICENSE).
