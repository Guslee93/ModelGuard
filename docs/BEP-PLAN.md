# Plan: improving ModelGuard from the BIM execution plan

**Date:** 21 October 2026  
**Based on:** `docs/BEP-ASSESSMENT.md` (what the BEP asks for) and the current code on `master` after merging `modelguard-2` (248 tests passing).  
**Principle:** every new check reads only, never invents a requirement, and is **off by default** until a project turns it on. Existing projects keep working unchanged.

---

## How the work is split

| Who | Does |
|---|---|
| **Claude** | Writes the spec and test table for each step, wires checks into Revit, settings editor, docs, final review |
| **Codex** | Builds the Revit-free logic and its unit tests from the spec (in a git worktree, `windows.sandbox="unelevated"`), then reviews the finished step read-only |
| **You** | Supply the project documents, make the decisions, test each step in Revit on `ClientModel` |

Each step ends the same way: `dotnet test` green, both add-ins build, Codex review approved, you test in Revit, results recorded in `docs/SCAN-BASELINE.md`, then merge.

**Where new code goes.** Checks live in `src/ModelGuard/Rules` and `src/ModelGuard/Models`. ModelGuard 2.0 compiles the same files, so every new check reaches **both** add-ins. Only the presentation differs: a new rule in the 1.0 table and a new group in the 2.0 dashboard.

---

## Step 0 — Housekeeping and inputs (before coding)

1. **Decide the branch.** `modelguard-2` is not merged into `master`. Either merge it first (recommended: the new checks then start from one code base) or build on `modelguard-2` and merge everything later.
2. **Tidy the folder.** Commit or ignore the reports and PDFs in the repo root (the standards PDFs probably belong in `.gitignore`, not in git).
3. **Collect the documents** (blocking only steps 3 and 5):
   - Appendix 04 BIM-egenskapsmatrise (Excel)
   - acoustic requirements from RIAKU and the parameter name used in the ARK model
   - appendices 03 / 06 for MMI targets
   - confirmed coordinates
   - appendix 02 DAK manual
4. **Answer the decisions** in section "Decisions" at the end.

---

## Step 1 — Revit warnings and rooms (needs no documents; can start now)

**Why:** BEP 14.3 forbids duplicated geometry and badly joined walls; BEP 14 requires usable room and area information. These are the architect's own problems, and Revit already knows about them.

**What it does**
- **Model warnings:** reads Revit's warning list and groups it into project-relevant kinds: *duplicate instances in the same place*, *overlapping walls*, *room separation overlaps*, *rooms not enclosed*, *other*. Each warning becomes an issue whose elements can be selected. Only elements inside the scan scope count.
- **Rooms:** not placed, not enclosed, redundant, no number, no name, duplicate number, zero area.

**Code**
| File | Content |
|---|---|
| `Models/WarningKinds.cs` *(new, Revit-free)* | Maps a warning's description/id to a kind; list of kinds and labels |
| `Models/RoomCheck.cs` *(new, Revit-free)* | Decides room problems from plain facts (area, location, number, name), finds duplicate numbers |
| `Rules/RevitWarningsRule.cs` *(new)* | Reads warnings (`Document.GetWarnings()`), applies scope, builds issues |
| `Rules/RoomRule.cs` *(new)* | Collects rooms, reads facts, calls `RoomCheck` |
| `ValidationSettings.cs` | New sections `Warnings` and `Rooms`, `Enabled: false` by default |
| `ModelScanner.cs` | Register both rules |
| Settings editor, 2.0 dashboard | Two new rule cards / groups |

**Tests:** warning kind mapping (Norwegian and English Revit descriptions), every room case, duplicate numbers, settings defaults.  
**Revit test:** a copy of `ClientModel` with a duplicated door, two overlapping walls and an unenclosed room. Counts must match Revit's own *Review Warnings* list.  
**Size:** M.

---

## Step 2 — MMI targets and Bygg-ID (small changes to existing checks)

**Why:** BEP 12 sets MMI 400 for working drawings and MMI 500 for FDV handover. BEP 14.1 defines Bygg-ID 01–09. BEP 14.6 drops the component-instance ID for building trades except technically controlled components.

**What it does**
- **MMI target:** a setting such as `Mmi.TargetLevel: "400"` (empty = off). Elements with a valid MMI *below* the target get their own state, "below target", separate from "invalid" and "empty". 2.0 shows it as a target line on the MMI bar.
- **Bygg-ID:** a list of valid building IDs (`01`–`09` with names) and optionally the model's own Bygg-ID. TFM and Plasserings-ID whose building number is not on the list, or differs from the model's, are reported.
- **Component-instance ID:** a setting listing "technical" types (e.g. type name contains `Karusell`) where the ID is required; elsewhere it is not required. First check what the TFM check does today and only change it if it differs from BEP 14.6.

**Code:** `Models/MmiLevel.cs` *(new, compares levels as numbers)*, `MmiValidationRule.cs`, `TfmDiagnosis.cs`, `TfmRuleSettings`, settings editor, example project file `docs/examples/`.  
**Tests:** level comparison (`350` < `400`, `000`), below-target state, Bygg-ID valid/invalid/mismatch, technical-type exception.  
**Revit test:** set the target to 400 on the test copy; the count must match a schedule filtered on MMI < 400.  
**Size:** S–M.

---

## Step 3 — General property requirements, with acoustic rating first (needs appendix 04)

**Why:** BEP 14.6 requires the properties of the egenskapsmatrise with **exactly** the names given. That's where acoustic rating, and every other property per building part, is defined.

**What it does.** A requirements table that the project owns (CSV exported from the egenskapsmatrise, or written by hand):

```
Category;Property;Required;AllowedValues;Pattern;Condition;TypeNameContains
OST_Walls;<acoustic property>;yes;;<format>;HasValue:<acoustic requirement>;
OST_Doors;<acoustic property>;yes;;<format>;HostWallHas:<acoustic property>;
```

*(Property names, values and formats are filled in from appendix 04 and RIAKU, never by ModelGuard.)*

For each row and each element in scope, it reports:
- **parameter missing**
- **empty**
- **value not allowed / wrong format**
- **name almost right**: same name ignoring case, spaces and `_`. BEP 14.6 requires the exact name, so this is a real error with a clear fix: rename the parameter.

Conditions cover the "door in a rated wall" logic (`HostWallHas:`), so acoustic rating for doors works like fire rating does today.

**Code**
| File | Content |
|---|---|
| `Models/RequirementTable.cs` *(new, Revit-free)* | Parse and validate the CSV: unknown categories, bad patterns, duplicate rows → clear errors with line numbers |
| `Models/RequirementCheck.cs` *(new, Revit-free)* | Value checks (allowed list, pattern), near-miss name matching |
| `Rules/PropertyRequirementRule.cs` *(new)* | One rule per table, results grouped per property |
| `ValidationSettings.cs` | `Requirements.File` (relative to the model folder, like the TFM code list), off when empty |
| Settings editor | File picker; "Check parameters" also checks the table's property names against the model |
| CSV export, 2.0 dashboard | Property column; one ring per required property |

**Tests:** parser errors, each value check, near-miss names, conditions, empty file = off.  
**Revit test:** rows for acoustic rating on walls and doors in the ARK model; compare with a schedule.  
**Later, optional:** move door fire rating into the table as a row, once acoustic has proven the engine (keeps one way of doing things).  
**Size:** L. **Blocked by:** appendix 04 and the acoustic details. The parser and checks can be built and tested earlier with example rows.

---

## Step 4 — Dated self-check report (egenkontroll)

**Why:** BEP 13.1 requires each discipline to self-check before every delivery, documented with the date, and sent to the BIM coordinator on request.

**What it does:** one click → a report next to the model, `<model>_egenkontroll_<date>.html` (prints to PDF):
- model, Bygg-ID, date, user
- scan scope and the rules and requirement files used
- results per rule, with counts and percentages
- MMI against the target
- open issues by category and floor
- accepted exceptions, once they exist

The 2.0 dashboard already has the visuals, so the report reuses its HTML style.

**Code:** `Services/SelfCheckReport.cs` *(Revit-free: takes the scan result and settings, returns HTML)*, a ribbon/dashboard button, docs.  
**Tests:** report content for a sample scan; Æ Ø Å; nothing missing when a rule is off.  
**Size:** M.

---

## Step 5 — "Before delivery" checklist (separate button)

**Why:** BEP 4, 12.2, 14.1, 14.2, 14.9 are once-per-delivery checks. They belong in a short pass/fail list, not in the daily issue list.

| Check | BEP | Pass when |
|---|---|---|
| File name | 14.1 | `Bygg-ID_Fagkode_Byggnavn` with a valid Bygg-ID (confirm with BIM-K whether this applies to `.rvt` or only IFC) |
| Coordinates | 4 | Survey point / shared coordinates within a tolerance of the BEP values; true north set |
| Units | 14.9 | Length in mm or m |
| Links and imports | 12.2 | No Revit links, CAD links/imports or image imports left (or listed for review) |
| Sheet numbers | 14.2 | Match the DAK pattern (Bygg-ID, etasje, fagkode, tegningstype, NS 3451, løpenr) |

**Code:** `Models/DeliveryChecks.cs` *(Revit-free pattern and tolerance checks)*, `Services/DeliveryChecklist.cs` *(reads the model)*, a ribbon button, and inclusion in the self-check report.  
**Size:** M. **Blocked by:** confirmed coordinates; appendix 02 for sheet numbers (the other checks can ship first).

---

## Step 6 — Later

- **Type naming** (BEP 14.3, NS 8360 6.1.5/6.9): default names, `Copy 1`, duplicate types.
- **Objects per level** (NS 8360 6.1.4): walls spanning levels, with exceptions.
- **IFC mapping** (RLOM): generic categories without `Export to IFC As`.
- **BCF export** for Dalux (BEP 9, plan item MG-14).
- **Accepted exceptions** (from the UX report), which the self-check report then lists.

---

## Order and dependencies

```
Step 0 ──► Step 1 (warnings, rooms) ──► Step 2 (MMI target, Bygg-ID) ──► Step 4 (self-check report)
              │                                                              ▲
              └──── appendix 04 arrives ──► Step 3 (requirements + acoustic) ┘
                                    coordinates / DAK ──► Step 5 (delivery checklist)
```

Steps 1 and 2 need nothing from outside, so the first visible results can come this week. Step 3 starts on the Revit-free parts right away and is finished when appendix 04 arrives.

---

## Decisions

1. **Branch:** merge `modelguard-2` into `master` before step 1? (Recommended: yes.)
2. **Requirements source:** read the egenskapsmatrise Excel directly, or a CSV exported from it? (Recommended: CSV first; Excel import later if the matrix changes often.)
3. **Delivery checks:** a separate "Before delivery" button? (Recommended: yes.)
4. **Warnings scope:** report all Revit warnings, or only the project-relevant kinds? (Recommended: the relevant kinds, plus one "other warnings" count.)
5. **Which UI first:** both add-ins get every check. Should new UI work (cards, report button) go into 2.0 first? (Recommended: yes, 2.0 is where the UI work is happening.)
