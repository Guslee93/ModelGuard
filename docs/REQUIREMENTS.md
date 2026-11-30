# Property requirements table

The BIM execution plan (BEP 14.6) says every discipline follows the **BIM-egenskapsmatrise** (appendix 04): which
properties each building part must carry, with the **exact** property names. ModelGuard checks this from a table the
project owns. It never invents a requirement: a property that is not in the table is not checked.

Acoustic rating is the first intended use, but any property works the same way (fire rating, U-value, material, …).

## Turning it on

In **Settings…** tick *Property requirements from the project's table* and enter the file, or in the project settings file:

```json
"Requirements": {
  "Enabled": true,
  "File": "example-project-requirements.csv",
  "EmptyValues": [ "NR", "N/A", "-", "Ingen", "None" ]
}
```

A relative path starts from the model's folder (the central model's folder for a workshared local copy). The file is
read at every scan, so edits apply on the next **Scan Model**. `EmptyValues` are values that count as "not filled in".

## File format

A text file exported from Excel: separated by `;` (Norwegian Excel), tab, or `,`. The first line is the header.
Empty lines and lines starting with `#` are ignored. Values may be quoted (`"EI 60; REI 60"`). UTF-8 is recommended.

| Column | Required | Meaning |
|---|---|---|
| `Category` | yes | Revit category name, e.g. `OST_Walls`, `OST_Doors` |
| `Property` | yes | Exact parameter name as in the egenskapsmatrise. Case, spaces and `_` must match (BEP 14.6) |
| `Rule` | no | Group shown in ModelGuard, e.g. `Acoustic rating`. Default: the property name. Each group is its own rule, card and filter |
| `Required` | no | `yes` (default) or `no`. `no` = only check the value when it is filled in |
| `AllowedValues` | no | Allowed values separated by `|`, e.g. `EI 30|EI 60|EI 90`. Compared ignoring case |
| `Pattern` | no | Regular expression the whole value must match, e.g. `R'w \d{2} dB` |
| `Condition` | no | When the row applies: empty = always; `HasValue:<parameter>` = only elements where that parameter is filled in; `HostHasValue:<parameter>` = only elements (doors, windows) whose host wall has that parameter filled in |
| `TypeNameContains` | no | Only family/type names containing one of these (`|`-separated, ignoring case) |
| `Source` | no | Where the requirement comes from, e.g. `Egenskapsmatrise ARK, row 12`. Shown in the issue text |

Example (placeholders only, see `docs/examples/requirements-example.csv`):

```
Rule;Category;Property;Required;AllowedValues;Pattern;Condition;TypeNameContains;Source
Acoustic rating;OST_Walls;Lydkrav;yes;;R'w \d{2} dB;HasValue:Lydkrav_påkrevd;;Egenskapsmatrise ARK
Acoustic rating;OST_Doors;Lydkrav;yes;;R'w \d{2} dB;HostHasValue:Lydkrav;;Egenskapsmatrise ARK
```

The second row is the acoustic version of the door fire-rating check: doors in a wall that has an acoustic value must
have one too.

## What is reported

| Result | When |
|---|---|
| **Name almost right** | The exact name is missing, but a parameter with the same name ignoring case, spaces, `_`, `-` and `.` exists (`lydkrav` vs `Lydkrav`). The fix is to rename the parameter, which ModelGuard never does itself |
| Parameter missing | Not on the element or its type. When it is missing on every element of a category, one row covers the category |
| Duplicate parameter | Two parameters with that name; ModelGuard can't tell which one is meant |
| Empty | Required, and empty or one of `EmptyValues` |
| Not allowed / wrong format | Not in `AllowedValues`, or doesn't match `Pattern` |

Fixes work as for TFM and MMI: **Fix Selected** checks the typed value against the row's allowed values and pattern
before anything is written, and asks before changing a type parameter.

## Problems in the file

A row with a mistake (unknown category, invalid pattern, unknown condition, duplicate row …) is skipped, and the scan
shows one **Property requirements** issue listing the line numbers. The other rows are still checked. A file that
can't be read gives the same kind of issue; the other rules are not affected.
