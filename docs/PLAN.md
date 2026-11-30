# ModelGuard — Product Development Action Plan

**Baseline:** 12 October 2026 · **Product:** Revit 2025 add-in (.NET 8) · **Status:** Working MVP, not production-ready  
**Source:** `STATUS.md` (12 October 2026). Items marked complete below reflect the supplied status report, not a new independent code audit.

## 1. Objective

Develop ModelGuard from a tested prototype into a **reliable, configurable BIM information-quality tool** that checks Revit model data, helps users find issues, and applies user-approved corrections safely. Validate real workflows and demand before investing in a SaaS backend.

### Success criteria for the next development release (v0.2)

- Predictable scanning scope: phase and design-option rules are explicit and tested.
- Reliable results on both planted test cases and at least one representative, authorized larger model.
- Issues can be filtered by rule and exported to CSV.
- Existing scan → inspect → select → approve fix → rescan workflow continues to work.
- All known limitations, test outcomes and configuration assumptions are documented.

## 2. Existing baseline — preserve, don't rebuild

According to `STATUS.md`:

- [x] Add-in loads in Revit 2025, with ribbon entry point.
- [x] Validation rules for configured door fire-rating, TFM and MMI requirements.
- [x] Issue dashboard, element selection and zoom.
- [x] Approved single-value parameter correction and rescan; type-level impact warning and Undo verified.
- [x] Read-only scanning, `ExternalEvent` dispatch and `Transaction`-protected edits.
- [x] Project packaging, README and basic documentation.

**Known gaps:** demolished/other-phase elements; secondary design options; group/worksharing modification behavior; shared global settings; automated tests; performance on larger projects. REA research has not started. The optional Revit MCP bridge is not required for ModelGuard.

## 3. Prioritized execution backlog

| ID | Priority | Action | Deliverable | Acceptance criteria |
|---|---|---|---|---|
| MG-01 | P0 | Freeze known-good baseline | Git tag, clean build, backup test model | Existing scan/select/fix/rescan succeeds before changes |
| MG-02 | P0 | Specify scanning scope | Phase/design-option behavior documented in settings | Clear rule for included, excluded and ambiguous elements |
| MG-03 | P0 | Implement phase filtering | Shared element-eligibility check | Demolished/out-of-scope elements excluded as configured; in-scope elements retained |
| MG-04 | P0 | Implement design-option filtering | Same eligibility layer | Main model/primary/secondary cases give expected results |
| MG-05 | P0 | Run larger-model validation | `docs/SCAN-BASELINE.md` | Record model, configuration, element counts, issue counts, duration and observed false positives |
| MG-06 | P1 | Filter issues by rule | Dashboard filter | Visible rows, selected issue and total labels behave consistently |
| MG-07 | P1 | Export issues to CSV | UTF-8 CSV export | All fields correctly escaped; documented whether export uses all or filtered issues |
| MG-08 | P1 | Introduce project-specific settings | Versioned config schema + loader | Two projects can use different parameters/rules without overwriting each other |
| MG-09 | P1 | Build settings editor | Rule/category/parameter controls | Users can validate and save config without editing JSON manually |
| MG-10 | P1 | Add automated tests | Test project + fixtures | Parsing, settings and validation helpers tested; regressions fail visibly |
| MG-11 | P1 | Harden correction preflight | Clear errors for groups, ownership, read-only and stale elements | No silent change; denied edits produce actionable reason; transaction safety retained |
| MG-12 | P2 | Batch correction with review | Multi-select + preview + confirmation | All affected elements shown, partial failures handled and documented |
| MG-13 | P2 | Validate codes against approved lists | Project-owned NS 3451/TFM mappings | Detect invalid codes without inventing replacements |
| MG-14 | P2 | BCF issue export | Standards-aligned BCF package | Exported issues import successfully into a chosen target tool |
| MG-15 | P2 | Evaluate SaaS direction | Discovery notes and architecture decision | Explicit evidence of user need before multi-tenant backend work |

**Rule:** Complete P0 accuracy work before adding batch automation. Never introduce automatic parameter writes without explicit user review.

## 4. Execution phases

### Phase A — Stabilize the core (first work session)

- [x] **MG-01:** Commit/tag the working version and keep a clean release artifact and disposable test model.
- [ ] Reproduce scan → inspect → select → approved fix → rescan → Undo; record expected counts.
- [x] **MG-02:** Define defaults for active/selected phase, demolished elements, main model and primary/secondary options.
- [ ] Set up a repeatable test matrix, including doors in rated vs. unrated walls, type and instance parameters, and missing/empty parameters.

**Gate A:** Can restore and demonstrate the baseline without relying on recent uncommitted changes.

### Phase B — Correct scan accuracy

- [x] **MG-03 / MG-04:** Add reusable eligibility filtering to element collection so every rule sees the same scan scope.
- [ ] Add controlled test elements: existing, new, demolished, different phases, main model, primary option, secondary option.
- [ ] Compare expected and actual findings, recording both false positives and false negatives.
- [ ] Rerun all previously passing validation and correction scenarios.
- [x] **MG-05:** Scan Snowdon Towers or another authorized representative model; log duration, checked count, issues by rule and unexpected results.

**Gate B:** Documented expected-versus-actual results match for controlled phase/option tests; core workflow has no regressions.

### Phase C — Make results useful

- [x] **MG-06:** Add rule-level dashboard filters and an explicit filtered/overall count distinction.
- [x] **MG-07:** Export a consistent issue schema to UTF-8 CSV (rule, element ID, category, parameter, current value, description, severity, model identity if available).
- [ ] Test commas, quotes, line breaks, non-ASCII Norwegian characters and empty values; verify opening in Excel.
- [ ] Confirm selection and correction continue to target the correct element when filters are active.

**Gate C:** A user can isolate one rule, locate an issue, and share a correct issue report.

### Phase D — Configuration and reliability

- [x] **MG-08:** Design project-level settings with safe default fallback and schema versioning. Decide where config lives and how model identity is tracked.
- [x] **MG-09:** Add an editor with guardrails for nonexistent/duplicate parameters and type-versus-instance ambiguity. *(Built and verified in Revit 13 Oct, `SCAN-BASELINE.md` section 4.)*
- [x] **MG-10:** Add fast automated tests around JSON parsing, settings validation, parameter-value conversion and pure rule logic wherever it can be isolated from Revit.
- [ ] **MG-11:** *(Groups, read-only and stale elements done and groups verified in Revit; worksharing ownership untested.)* Preflight worksharing ownership, groups, linked elements and read-only conditions; preserve explicit approval and transaction rollback.
- [ ] Conduct a clean-install test on a fresh Revit session and document installation/upgrade procedure.

**Gate D:** Two project configurations behave independently, correction failures are understandable, and tests catch common regressions.

### Phase E — Advanced workflows (only after Gate D)

- [ ] **MG-12:** Implement batch fixes with previews, full affected-element lists and careful type-parameter handling.
- [x] **MG-13:** Support project-approved code lists, separating *missing*, *invalid* and *unverified* values. *(Built and verified in Revit 13 Oct, `SCAN-BASELINE.md` section 5.)*
- [ ] **MG-14:** Export BCF issues and test import into at least one existing coordination platform.
- [ ] Benchmark larger models and optimize only measured bottlenecks.

**Gate E:** Advanced operations are verified on disposable or explicitly authorized models and are recoverable.

## 5. REA research track — deferred (decided 13 Oct, `OPEN-QUESTIONS.md` Q5)

**Purpose:** Use [Reverse Engineer Anything](https://github.com/morluto/rea) to understand software structure and compare architecture patterns, **not** to copy proprietary software.

1. [ ] Verify REA's current README, license, install requirements and supported analysis methods.
2. [ ] Select a lawful analysis target: **ModelGuard's own compiled DLL** first; optionally a third-party open-source sample whose license permits the intended analysis.
3. [ ] Document the permitted target, license, research question and method before running analysis.
4. [ ] Map assembly structure, namespaces, entry points, validation rules, Revit dispatch and write operations; compare observations with ModelGuard source.
5. [ ] Record concrete architectural improvements and limitations in `docs/REA-FINDINGS.md`.
6. [ ] Create backlog issues only for findings that solve a real ModelGuard problem.

**Stop conditions:** No proprietary competitor decompilation without appropriate legal authorization; no access-control bypass, credential inspection or copying source. If setup takes more than a short research session, continue product work and return later.

## 6. Validation matrix

| Scenario | Expected behavior | Status |
|---|---|---|
| Door in rated wall, required rating absent | Issue shown | Previously verified in controlled test |
| Door in unrated wall where rule doesn't apply | No issue | Previously verified in controlled test |
| Valid TFM / MMI data | No missing-value issue | Previously verified in controlled test |
| Type parameter correction | Warns about all affected instances | Previously verified in controlled test |
| Empty proposed fix / canceled confirmation | No write | Previously verified in controlled test |
| Demolished door or element in excluded phase | No out-of-scope issue | **To implement/test** |
| Secondary design option excluded by setting | No out-of-scope issue | **To implement/test** |
| Grouped element / workshared ownership conflict | Explains why correction can't proceed | **To test/harden** |
| Duplicate parameter names / reused element IDs | Correctly resolves or refuses ambiguities | Code hardening reported, edge cases untested |
| Large representative model | Stable results and recorded timing | **To measure** |
| Rule filter and CSV export | Consistent counts and faithful export | **To implement/test** |

## 7. Working method for each task

1. **Specify:** Write expected user behavior, constraints and test cases in the issue description.
2. **Implement:** Ask the coding agent for the smallest isolated change; avoid refactoring unrelated working code.
3. **Build:** Compile against the installed Revit version and capture real compiler output.
4. **Test:** Run the affected workflow in a disposable Revit model. Never claim in-Revit verification based on compilation alone.
5. **Review:** Check model-writing changes especially carefully; use an independent code review for transaction, selection and parameter logic.
6. **Document:** Record results, screenshots/counts where useful, known limitations and a Git commit.

**Definition of done:** Functional acceptance criteria met, no regression in scan/select/fix/rescan, tests or manual evidence recorded, documentation updated, committed.

## 7a. Status on 13 October 2026

Built: MG-01 to MG-10 (MG-09 unit-tested only). Open before tagging v0.2:
1. ~~Click through the settings editor and project settings in Revit~~: done 13 Oct.
2. MG-11 worksharing ownership messages (needs a workshared model and a second user).
3. Design options set up by hand (`docs/SCAN-SCOPE.md`), and opening the CSV in Excel.
4. Decisions Q1 and Q7 in `docs/OPEN-QUESTIONS.md`.

Gate D is not passed until 1 and 2 are done, so Phase E (MG-12 to MG-14) has not been started.

## 8. Immediate next three actions

**Start here—do not build a new plugin from scratch.**

1. **MG-01:** Preserve and rerun the existing known-good build. Create a baseline note with reproducible counts.
2. **MG-02 → MG-04:** Define, implement and test phase/design-option scan scope; these are the highest-risk known accuracy gaps.
3. **MG-05:** Run one larger-model scan and document what changed relative to the controlled test model.

Only then proceed to dashboard filtering and CSV export.

## 9. Release checklist (v0.2)

- [ ] P0 issues resolved and regression-tested.
- [ ] Controlled scan test matrix and large-model metrics documented.
- [ ] Dashboard rule filtering working.
- [ ] CSV export working and verified.
- [ ] No unexpected model changes during scans.
- [ ] User-approved fixes use correct parameter scope and safe transactions.
- [ ] Version, installation instructions and known limitations updated.
- [ ] Build packaged and tagged in Git.

## 10. Deferred product strategy

Do **not** treat cloud features as a prerequisite for a useful desktop product. After v0.2 is stable, interview target users about configuration friction, model-delivery routines, correction volume, reporting needs and willingness to pay. Use findings to decide whether ModelGuard remains a Revit add-in, adds collaborative reporting, or becomes a SaaS offering. Only introduce cloud storage, accounts or a multi-tenant dashboard when those features address observed needs.
