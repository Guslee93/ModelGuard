# Settings

ModelGuard only checks what the settings declare. There are two levels.

| File | Where | Applies to |
|---|---|---|
| **Global** `ModelGuard.settings.json` | Next to `ModelGuard.dll` (`%APPDATA%\Autodesk\Revit\Addins\2025\ModelGuard\`). Written with defaults on first scan | Every model |
| **Project** `<model name>.modelguard.json` | In the model's folder. For a workshared local copy, in the **central** model's folder | That model only |

## How they combine

The project file is laid on top of the global file. A project file only needs the values that differ:

```json
{
  // Skole_ARK uses NS 3451 codes in its own parameter, and only MMI 200-400 at this stage.
  "Tfm": { "ParameterName": "NS 3451" },
  "Mmi": { "AllowedValues": [ "200", "300", "350", "400" ] }
}
```

- Objects (`Tfm`, `Scope`, …) are merged key by key; everything not named comes from the global file.
- Any other value replaces the global one. A list is replaced whole, not added to.
- Comments (`//`) and trailing commas are allowed.
- Names are matched ignoring case (`tfm` = `Tfm`). A name ModelGuard doesn't know, such as a misspelling, stops the scan with a message naming it, rather than being silently ignored.
- `null` means "none": `"AllowedValues": null` accepts any value, and `"Categories": null` checks no categories (the editor refuses to save that).
- Changes take effect on the next scan; no restart needed.

The ModelGuard window's status line says which files were used, or where to put a project file for this model.

## Models without a local folder

A detached workshared model uses its own file's folder, because it has no central model.


Cloud models (ACC / BIM 360 / Autodesk Docs), Revit Server models and unsaved models have no folder to put a project file in, so only the global file applies. Storing settings inside the model for these is a possible later step (`OPEN-QUESTIONS.md`, Q2 option B).

## SchemaVersion

Each file may carry `"SchemaVersion": 1`. A file with a higher version than this build understands is refused with a message naming the file, so settings from a newer ModelGuard are never half-read. A file without it is read as version 1.

## Settings editor

**Settings…** in the ModelGuard window edits either file without touching JSON:

- **Save to:** *This model only* (the project file, created if needed) or *All models* (the global file). The form opens on the file that is in effect for the open model.
- A project file is saved with only the values that differ from the global file, plus any value the existing project file already set: a value written in the project file is **pinned**, so later global changes don't override it. To un-pin a value, delete it from the file by hand. Comments in an existing project file are not kept.
- Switching *Save to* shows the other file's values. If the form has unsaved changes, it asks before discarding them.
- **Save and rescan** validates first. It refuses a rule that would check nothing or the wrong thing, such as an empty parameter name, no categories, a category name that isn't a Revit name, a duplicate allowed value, or the type-name scope with no keywords.
- **Check parameters** looks up every configured parameter on up to 200 in-scope elements per category (the scan scope in the form), in the model the settings were opened for, and reports, per category: instance or type parameter, missing, or ambiguous (several parameters with the same name). It reads only and uses the values in the form, saved or not.

Fields the editor doesn't show are kept as they are in the file.

## Approved TFM codes (MG-13)

A project can check TFM values against its own list of approved codes (TFM / NS 3451). The code list itself is only checked against; ModelGuard never picks a code from it. (Suggestions come only from the structure check below, and only from values already in the model.)

```json
{ "Tfm": { "ApprovedCodesFile": "tfm-koder.csv", "CodeMatch": "Prefix" } }
```

- **The file:** one code per line. In a CSV, the first column is the code and the rest (such as a description) is ignored. Lines starting with `#` are comments, and a first line `Kode` or `Code` (a header row) is skipped. Example: `docs/examples/tfm-koder.csv`.
- **Where it is:** a relative path starts from the model's folder, next to the project settings file. For a model without a local folder, it starts from the global settings folder.
- **`CodeMatch`:** `Exact` (default) means the whole value must be on the list, ignoring case and surrounding spaces. `Prefix` means the value must start with a listed code, so `231` also accepts `231.01` and `231-RV01`, but `23` would also accept `231`.
- **Results are kept apart:**
  - *Missing:* TFM is empty or doesn't exist.
  - *Invalid:* the value isn't on the list.
  - *Not verified:* the list can't be read or is empty. That gives one issue for the whole rule, saying how many values couldn't be checked, rather than calling them invalid.
    While the list can't be read, TFM fixes are refused: a typed value could not be checked against it.
- **Fixes:** Fix Selected refuses a code that isn't on the list.
- The editor has both fields under TFM, and **Check parameters** reports how many codes the list holds or why it can't be read.

## TFM structure and its three parts

With `CheckStructure` on, ModelGuard checks that TFM has the NS 3457-7 / Statsbygg PA 0805 form, for example `++03=2420.008%AVD.008`, explains what is wrong, and compares it with the three parameters it is put together from.

```json
{
  "Tfm": {
    "CheckStructure": true,
    "LocationParameter": "Plasserings-ID",
    "SystemParameter": "Systemforekomst-ID",
    "ComponentTypeParameter": "Komponenttype-ID",
    "LocationDigits": [ 2 ],
    "AllowedLocations": [ "01", "02", "03", "04", "05", "06", "07", "08", "09" ],
    "CheckSystemNumber": true,
    "ApprovedSystemNumbers": [ ]
  }
}
```

- **Off by default.** Without it, ModelGuard only checks that TFM is filled in (and on the code list).
- **Parts:** set all three names, or none. The parts may be instance or type parameters; the table shows which. Values may be typed with or without their prefix (`03` or `++03`).
- **TFM is the master when it is valid.** A part that differs from it is reported, with the value it should have. A type part affects every element of that type, and the suggested action says so.
- **When TFM is empty or malformed, the parts are the source.** If all three are filled in and form a valid TFM, that is the suggestion. Otherwise ModelGuard only offers a certain format repair (spaces, comma instead of full stop, location taken from the location part), or nothing.
- **Nothing is invented.** A suggestion is built only from values already in the model, a suggestion that fails the approved code list is never offered, and nothing is written until you click Fix Selected. **Use suggestion** only fills in the box.
- **Fix Selected** refuses a typed TFM that isn't valid by the same rules.
- `LocationDigits`: allowed digit counts (BEP Bygg-ID = 2, PA 0805 building number = 6; default both). `AllowedLocations`: e.g. the BEP's Bygg-IDs; empty = any.
- Part parameters are not written by ModelGuard; change them in Revit.
- **System numbers (`CheckSystemNumber`, off by default).** PA 0805 2.2.1.2: the three digits after a building system code (2xxx) are a plain running number, and identical building parts share one, e.g. all non-bearing interior walls are `2420.001`. Another number (`2330.002` for a second glass facade, a fire door's own number) needs a documented project decision; list those in `ApprovedSystemNumbers`. Other 2xxx numbers get a warning that says so, and that the number seems to copy the type number when `2420.016` goes with `AVD.016`. Never fixed automatically. Technical systems (3xxx-5xxx) are not checked. The pyRevit TFM tool uses the same rule and wording.
- Example project file: `docs/examples/example-project.modelguard.json`.

## Checks from the BIM execution plan

Added on 21 October 2026 from the Example Project BEP (`docs/BEP-ASSESSMENT.md`, `docs/BEP-PLAN.md`). All are **off or
empty by default**, so existing settings files behave as before. `docs/examples/example-project.modelguard.json` switches
them on for the project.

| Setting | BEP | What it does |
|---|---|---|
| `Mmi.TargetLevel` | 12 | Lowest MMI the next delivery needs (`"400"` for working drawings, `"500"` for FDV). An allowed level below it is reported as *below the delivery target*. Must be a number and one of `Mmi.AllowedValues` |
| `Warnings.Enabled`, `Warnings.IncludeOther` | 14.3 | Revit's own warnings, grouped: duplicate elements, overlapping walls/floors, room boundary overlaps, join problems, slightly off axis. One issue per warning; **Select** selects all its elements. Warnings only about elements outside the scan scope are skipped. Other warnings are only counted unless `IncludeOther` is on. Not fixable in ModelGuard (geometry) |
| `Rooms.Enabled` | 14 | Rooms not placed, not enclosed, redundant (two rooms in one area), without number or name, and duplicate numbers (all rooms sharing a number are selected together). Not fixable in ModelGuard |
| `Requirements.*` | 14.6 | The property requirements table, see `docs/REQUIREMENTS.md` |
| `Delivery.*` | 4, 12.2, 14.1, 14.2, 14.9 | What **Before delivery…** compares against (below) |

### Before delivery

**Before delivery…** (1.0 window, 2.0 ribbon) runs once-per-delivery checks and shows pass / review / fail. It changes nothing.

| Check | Setting | Pass when |
|---|---|---|
| File name | `Delivery.FileNamePattern`, `Delivery.BuildingIds` | The model's file name (the central model's for a local copy) matches the pattern, and the part before the first `_` is a listed Bygg-ID. Example: `\d{2}_[A-Z]_.+` for `02_A_VGS` (in JSON the backslash is doubled: `"\\d{2}_[A-Z]_.+"`) |
| Coordinates | `Delivery.BasePointNorthM`, `BasePointEastM`, `BasePointElevationM`, `ToleranceM` | The project base point's shared coordinates (the BEP's local zero, NTM zone 10 / NN2000) are within the tolerance, in metres. Only the axes that are set are compared |
| Units | – | The project's length unit is metric |
| Links and imports | – | No Revit links, CAD links or imports, or images. Reported as *review*: the final delivery must be cleaned of them (BEP 12.2) |
| Sheet numbers | `Delivery.SheetNumberPattern` | Every sheet number matches the pattern (DAK manual) |

An empty pattern or coordinate skips that check. Patterns are regular expressions that must match the whole text.

### Self-check report

**Self-check report** (1.0 window, 2.0 ribbon) scans again and saves `<model>_egenkontroll_<date>.html` next to the
model (in Documents when the model has no folder), then opens it. It holds the date, user, scope, settings files used,
results per rule, the MMI target, the Before delivery results and the open issues (up to 500 per rule). Print it to PDF
for the BIM coordinator: BEP 13.1 asks for a dated self-check before every delivery.

## Ruleset: which checks run, and how serious they are

Added on 26 October 2026 for ModelGuard 2.0 (`docs/MODELGUARD2-PRD.md` sections 7 and 10). Every issue belongs to a
check in the catalogue (`src/ModelGuard/Models/CheckCatalogue.cs`, e.g. `CL-02` TFM format, `FR-01` door fire rating
missing). The `Ruleset` section changes the catalogue defaults for a project. Without it, every check runs with its
default severity and the score passes at 90, so existing settings files behave as before.

```json
"Ruleset": {
  "Name": "Example Project",
  "ScoreThreshold": 90,
  "Checks": {
    "MH-04": { "Severity": "Warning" },
    "CL-03": { "Enabled": false }
  }
}
```

| Setting | What it does |
|---|---|
| `Name` | Shown in the 2.0 pane header |
| `ScoreThreshold` | The health score (0–100) the model needs to pass |
| `Checks.<ID>.Enabled` | `false` hides the check's issues and leaves it out of the score. Not allowed for `SET-01` (setup problems mean the scan itself is unreliable) |
| `Checks.<ID>.Severity` | `Critical`, `Warning` or `Info`; changes the check's weight in the score (5, 2, 0) |

Check IDs are written exactly as in the catalogue (`CL-02`, not `cl-02`). An unknown ID or a threshold outside 0–100
is reported by name, e.g. `Ruleset.Checks.CL02: unknown check ID.` Like the other sections, the project file is merged
on top of the global file check by check, so a project only lists what differs.
