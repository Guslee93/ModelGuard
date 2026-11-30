# What ModelGuard should check: assessment of the BIM execution plan

**Date:** 21 October 2026  
**Source:** the project's BIM execution plan (PDF, not included), read in full.  
**Goal:** list what in the project's BIM requirements ModelGuard could check inside Revit, decide what is worth building, and say what is still missing before acoustic rating and other property checks can be built.

---

## 1. Summary

The BIM execution plan (BEP) is mostly a **pointer document**. It sets the process (Dalux, Solibri, weekly IFC) and a few hard rules, but the detailed information requirements live in appendices that are **not in this folder**:

| Appendix | What it holds | Why ModelGuard needs it |
|---|---|---|
| **04 BIM-egenskapsmatrise** | Which properties each building part must carry, with exact Pset and property names (case and `_` must match exactly, BEP 14.6) | **The key document.** Acoustic rating, fire rating, U-values etc. are defined here per building part. Without it, any new property check would be a guess. |
| 03 BIM-modenhetsmatrise | What is modelled at which detail level | Which MMI level each building part must reach, and when |
| 01 Client BIM manual | The client's overall BIM requirements | Rules the BEP doesn't repeat |
| 06 MMI-veileder | MMI levels (EBA MMI) | Confirms the allowed MMI values |
| 05 TFM merkeinstruks (PA.0805) | TFM structure | ✅ Already in the folder and already used by the TFM check |

**About acoustic rating:** it is a good idea, and the BEP supports it indirectly (acoustics is its own discipline, RIAKU, fagkode C). But the BEP doesn't name the property, the values or which building parts need it; that is in appendix 04. So I recommend building acoustic rating as the **first use of a general "property requirements" check** driven by a requirements table, rather than as one more hard-coded rule like door fire rating. The same engine then covers every other property in the matrix.

Apart from properties, the BEP has about **15 concrete, checkable requirements**: file naming, georeferencing, MMI 400/500 at deliveries, objects split per level, type naming, IFC mapping, duplicate geometry, cleanup of links before delivery, drawing numbering, rooms, and documented self-checks (egenkontroll). Most can be checked read-only in Revit.

---

## 2. What ModelGuard checks today

| Check | BEP basis | Status |
|---|---|---|
| Door fire rating (doors in fire-rated walls) | Implied by 14.6 / egenskapsmatrise | ✅ Built and verified |
| TFM: filled in, on the approved list, structure per PA.0805, suggestions from the three part parameters, system-number warning | 14.6 + appendix 05 | ✅ Built (TFM structure and suggestions merged on 20 Oct) |
| MMI: filled in and an allowed level | 14.7 | ✅ Built; **no target level per delivery yet** |

ModelGuard 2.0 (dashboard, branch `modelguard-2`) shares these checks, so anything added below reaches both versions.

---

## 3. BEP requirements, one by one

**Feasible** = can be checked read-only in Revit with the normal API. **Priority:** P1 = high value, low effort; P2 = valuable, more work; P3 = nice to have or needs decisions first.

| # | Requirement (BEP section) | What ModelGuard could check | Feasible | Priority |
|---|---|---|---|---|
| R1 | **Properties per building part, exact Pset/property names** (14.6, app. 04) | General rule: for each category / building part, these properties must exist, be filled in, and have a valid value. Property names checked character-exact. | Yes | **P1**, but needs app. 04 |
| R2 | **Acoustic rating** (via app. 04 and RIAKU) | Walls with an acoustic requirement have a value; doors in those walls have a rating too (same "door in rated wall" logic as fire) | Yes | **P1**, but needs app. 04 |
| R3 | **MMI 400 for working drawings, MMI 500 for FDV handover** (12) | A delivery target in settings ("Target: 400"); report elements below target, by category and floor. "BIM meetings focus on zones at MMI 300+" (8) fits a floor/zone view. | Yes | **P1** |
| R4 | **TFM per PA.0805 with project adaptations** (14.6): building trades need no component-instance ID, except components with technical control (e.g. revolving doors) | Check that the TFM check follows this exception: ID not required on ordinary doors/walls, required on a configurable list of "technical" types | Yes | P1 (check current behaviour) |
| R5 | **Bygg-ID** (definitions, 14.1): two digits, 01 … 09, one per building | The building number in TFM (`++03…`) and Plasserings-ID must be a valid Bygg-ID, and should match the building the model belongs to | Yes | **P1** |
| R6 | **File naming** `Bygg-ID_Fagkode_Byggnavn`, e.g. `02_A_VGS` (14.1) | Check the model/central file name and the IFC export names against the pattern and the Bygg-ID table | Yes | P2 (confirm with BIM-K whether this applies to `.rvt` or only to IFC) |
| R7 | **Georeferencing**: global coordinates, EUREF89 NTM zone 10, NN2000, project north = map north, coordinate marker ("kakestykket") at the local zero (4) | Read survey point / shared coordinates and compare with the BEP values within a tolerance; check that the coordinate marker family is placed | Yes | P2 (numbers must be confirmed: the PDF table is jumbled) |
| R8 | **Objects split per level** (14.3, NS 8360 6.1.4); tall prefab objects belong to their lowest level | Walls (and similar) whose height spans more than one level, with exceptions for columns, tall windows and configured types | Yes | P2 |
| R9 | **Same properties → same type code; names logical and unique** (14.3, NS 8360 6.1.5 / 6.9) | Type names: default or leftover names ("Generic", "Copy 1", "Type 2"), duplicates, types with identical parameters but different names | Partly | P2 |
| R10 | **Correct IFC entity (RLOM)** (14.3) | Elements in catch-all categories (Generic Models, Specialty Equipment) without an IFC export mapping (`Export to IFC As`) | Yes | P2 |
| R11 | **No duplicated geometry; walls joined correctly** (14.3) | Revit's own warnings: identical instances in the same place, overlapping walls, room separation lines overlapping. Grouped and counted. | Yes (`Document.GetWarnings()`) | **P1** |
| R12 | **Model cleaned of links, linked models and objects at final delivery** (12.2) | Delivery check: Revit links, CAD imports/links, image imports, unused or in-place families | Yes | P2 |
| R13 | **Room and area information can be harvested** (14) | Rooms: not placed, not enclosed, redundant, missing number/name, duplicate numbers, zero area | Yes | **P1** (architect-owned) |
| R14 | **Drawing numbering per DAK manual**: Bygg-ID · etasje · fagkode · tegningstype · NS 3451 · løpenr (14.2) | Sheet numbers against the pattern, e.g. `01 E01 A P 257 001` | Yes | P2 (needs app. 02 for the full rules) |
| R15 | **Metric SI units** (14.9) | Project units are metric (length in mm or m) | Yes | P3 (trivial) |
| R16 | **Scandinavian language for object text** (14.8) | Flag English default names in types and values ("Basic Wall", "Generic") | Partly (heuristic) | P3 |
| R17 | **Documented self-check (egenkontroll) with today's date before each delivery** (13.1) | A dated self-check report from ModelGuard: what was checked, results, accepted exceptions. This is exactly what the BIM coordinator may ask for. | Yes | **P1** |
| R18 | **Issues handled in Dalux via BCF** (9) | Export ModelGuard issues as BCF, so they can go into the same Dalux flow as Solibri's | Yes (file format) | P2 (already planned as MG-14) |
| R19 | Axes and levels created by ARK (14.5) | Levels/grids named consistently (e.g. etasje names matching the DAK floor codes like `E01`) | Yes | P3 |

### Not for ModelGuard

| Requirement | Why not |
|---|---|
| Clash control between disciplines (13.2) | Done by the BIM coordinator in Solibri across all models; ModelGuard sees only the ARK model |
| IFC 2x3 export, base quantities (10, 14.3) | Export settings, not model content |
| Point cloud format (14.10), rights (14.11), meetings, platform | Not model content |
| "Native model matches IFC" (12.2) | Needs the exported IFC; out of scope for an in-Revit checker |

---

## 4. Recommended additions, grouped

### A. A general property-requirements check (covers acoustic rating) — **the most important addition**

Instead of one rule per property, ModelGuard reads a **requirements table** (CSV/Excel exported from the egenskapsmatrise, or entered in settings):

| Category / building part | Property (exact name) | Required | Allowed values / format | Condition |
|---|---|---|---|---|
| Walls | `Lydklasse` *(example name)* | yes | `R'w 30 dB … R'w 55 dB` *(example)* | only walls with an acoustic requirement |
| Doors | `Lydklasse` *(example)* | yes | as above | doors in walls with an acoustic requirement |
| Walls | `Brannklasse` *(example)* | yes | `EI 30`, `EI 60`, `REI 60` … | |

*(Names and values are placeholders. The real ones come from appendix 04 and RIAKU. ModelGuard must not invent them.)*

What it reports:
- property **missing** on the element or type (setup problem)
- property **empty** (modelling problem)
- value **not allowed** or wrong format
- **name almost right**, e.g. `lydklasse` vs `Lydklasse`, or a space instead of `_`. BEP 14.6 requires exact names, so this is a real, common error worth catching.

The existing TFM and MMI rules are already special cases of this. Door fire rating becomes one more row, plus the "door in rated wall" condition, which acoustic rating reuses.

### B. Strengthen the existing checks
- **MMI delivery target (R3):** a setting for the target level (400 now, 500 at handover); show "below target" as its own state, by category and floor.
- **TFM project adaptations (R4, R5):** Bygg-ID table; component-instance ID only for configured "technical" types.

### C. Model-health checks from Revit itself (R11, R13)
- **Revit warnings dashboard:** duplicates, overlaps, unjoined walls. Counted by type, each one selectable.
- **Rooms:** unplaced, not enclosed, redundant, duplicate numbers, missing names.

### D. Delivery checklist (R6, R7, R12, R14, R15)
A separate **"Before delivery"** run: file name, coordinates, units, links and imports, sheet numbers. A short pass/fail list, not hundreds of rows.

### E. Documentation and hand-off (R17, R18)
- **Dated self-check report** (egenkontroll) for the BIM coordinator.
- **BCF export** into Dalux.

---

## 5. Suggested order

| Step | Contents | Why first | Needs from you |
|---|---|---|---|
| 1 | **Property-requirements engine + acoustic rating** | Biggest gain, replaces future one-off rules | App. 04, acoustic requirements from RIAKU, real Revit parameter names |
| 2 | **MMI target + Bygg-ID / TFM adaptations** | Small changes to existing rules, directly from the BEP | Confirm target per delivery and which types are "technical" |
| 3 | **Revit warnings + rooms** | Architect-owned problems, no external documents needed | Nothing; could start now |
| 4 | **Self-check report** | Required by BEP 13.1 before every delivery | Preferred format (PDF/HTML/Excel) |
| 5 | **Delivery checklist** (naming, coordinates, links, sheets, units) | Done once per delivery | Confirmed coordinates; DAK manual (app. 02) |
| 6 | Type naming, objects per level, IFC mapping, BCF | Valuable, more judgement calls | Project naming conventions |

Step 3 can begin immediately. Step 1 is the most valuable but waits for appendix 04.

---

## 6. What I need from you

1. **Appendix 04 BIM-egenskapsmatrise** (most likely an Excel file). Without it, acoustic and other property checks would be guesses.
2. **Acoustic requirements:** which walls and doors need a rating, the property name used in your Revit model, and the value format (e.g. `R'w 44 dB` or `44`).
3. **Appendices 03 (modenhetsmatrise) and 06 (MMI-veileder)** for MMI targets per building part and phase.
4. **Coordinates:** the BEP table is garbled in the PDF (`1215399900`, `111199600`, `0`). Please confirm which is north/east and the units, or send the coordinate marker family.
5. **Which model is which building:** does `ClientModel` cover one Bygg-ID or several? This decides the Bygg-ID cross-check (R5).
6. **Appendix 02 DAK manual**, if you want sheet-number checks.

## 7. Decisions for you

1. **Engine or single rule:** build the general property-requirements check now (recommended), or a quick dedicated acoustic rule first?
2. **Where requirements come from:** import the egenskapsmatrise Excel directly, or a simpler CSV that you maintain?
3. **Delivery checks:** part of the normal scan, or a separate "Before delivery" button? (Recommended: separate, so the daily scan stays focused.)
4. **Which version gets new features first:** ModelGuard 1.0, 2.0 or both? (They share the check code, so both get the checks; the question is only which UI shows them first.)
