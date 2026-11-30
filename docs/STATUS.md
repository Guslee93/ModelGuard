# ModelGuard status report

## ModelGuard 2.0: where it stands (27 Oct 2026)

Built from `docs/MODELGUARD2-PRD.md` following `docs/superpowers/plans/2026-10-26-modelguard-2-build.md`.

| Milestone | Status | Evidence |
|---|---|---|
| M1 Engine | ✅ Done | Every issue carries a catalogue check ID (32 checks); health score from PRD section 7; `Ruleset` section in the settings; score card and Checks table on the 2.0 page; a broken ruleset keeps the last valid one. 538 unit tests. Revit run on ClientModel: same 15,807 findings as before M1 (`SCAN-BASELINE.md` section 6) |
| M1 gate review | ✅ Done | Claude code review + Codex inspection (REVISE, 3 findings); all 10 pooled findings fixed in `6c59d0b`; Codex re-inspections found 5 more: 4 fixed (2 of them after the last Codex round, not re-reviewed by Codex), Revit warnings in the score moved to M4.7 and per-check scope to M4.8 |
| M2 Pane + isolate | ✅ Done (merged 27 Oct) | Dashboard in a dockable pane; one click isolates a check in the "ModelGuard" 3D view (section box, red/amber filters, rest see-through grey, one undo step). Self-test on ClientModel: own work 0.47–0.62 s for 359–2,718 elements, total 6–7 s; the isolate that creates the view 22 s (`SCAN-BASELINE.md` section 7). 557 unit tests |
| M2 gate review | ✅ Done | Codex inspection (REVISE, 5 findings) + code-review medium (7): fixed in `c7af07f` docking clearing the isolation, `ShowElements` leaving the view, false "Scanning" text, reused IDs when stepping, stale step list after a rescan, the page latching a refused isolate, an undone clear never cleared again. Follow-up `abe0797`: isolate refuses to change ModelGuard's filters when another view uses them (Codex R01), caches the fill pattern and sets (own work now 0.02–0.31 s), and the borrowed-view fallback counts as a result. Open: related elements checked by ID only at isolate time (R02); docked pane opens at 320 px; isolating after a pane close re-greys and regenerates (up to ~5 min on ClientModel); rooms show nothing in 3D |
| M3–M5 orchestration | ✅ Done (27 Oct) | Tiers (O/X/S/S+/G), a routing table with dependencies, the work-order template and the hand-in rules are in `docs/superpowers/plans/2026-10-27-agent-orchestration.md`. A review split group B into contracts (B1) and collectors (B2), capped the M4 fan-out at two orders, gave the approval token to O's contract with X building it, and added the hand-in check, the failure table and the milestone log. Big changes now carry a report in `docs/reports/` that Claude must read before merging (`AGENTS.md`, "Change reports"). Fix note 27 Oct: the report goes in the same commit as the change, the fire-class format (Y6) moved to the M4.1 contracts row, the hand-in wording for the test count matches `AGENTS.md`, and worksharing is postponed (build plan, "Postponed: worksharing"). Branch `mg2/m3-fix` created |
| M3.0 plan | ✅ Done (27 Oct) | `docs/superpowers/plans/2026-10-27-modelguard-2-m3-fix.md`: preview and Apply in one Revit call behind a modal preview, a single-use plan token checked by `ApprovalGate`, an executor that re-checks every row and writes one Transaction per row inside one assimilated TransactionGroup. Codex review: REVISE ×2 (FR-01 "not rated" values, document binding, `fixable` flag, integer "000"), APPROVED in round 3. FR-01 stays in M3 with typed values (Gustav) |
| M3 work orders | ✅ Written (27 Oct) | `docs/agent-orders/M3.1.md`, `M3.3a.md`, `M3.3b.md`, `M3.2.md`, `M3.4b.md`; log `mg2-m3-fix.log.md`. Codex checked them with the plan: REVISE (group failure reported as applied, queued scan before a fix, self-test proof gaps, plan/order drift), APPROVED in round 5. Next: M3.1 (Codex) and M3.3a (Antigravity) in parallel |
| M3 Fix loop | ✅ Gate passed (4 Nov) | All four orders built by Minimax and merged (659 tests). Revit gate run by Claude on ClientModel (never saved): self-test `fix-batch` 45/45 applied, read back and restored, `fix-batch-size` 61/61 in 14 s; by hand a 59-row CL-02 batch = one undo entry `ModelGuard: CL-02 (59 changes)`, one Ctrl+Z restores it; MM-01 and FR-01 refusals name the row; 1.0 single fix unchanged. One bug found and fixed at the gate (`5398023`: the preview never received its plan). Findings for later: the CL-02 fix raises CL-11 and CL-03, preview footer not sticky. Details: `docs/agent-orders/M3.gate-checklist.md` |
| Scope cut (4 Nov) | ✅ Decided | 2.0 is narrowed to the 90-second demo loop: M3 fix loop (CL-02, MM-01, FR-01), FR-02 as a Guided check, minimal CSV change log, demo seed script and model, light visual pass, README, recording, tag v2.0.0. Deferred to 2.1: the other new checks, all deletion fixes, exceptions, delivery checks in the pane, warnings in the score, 50,000-element performance work, extended HTML report. Details: build plan, "Scope cut" |
| M4 work orders | ✅ Written (4 Nov) | Branch `mg2/m4-demo` from master. Decisions: Y6 `EI30` (Gustav), Y5 and Y7 by Claude on Gustav's word (project TFM form, MMI target 400). Orders: M4.1 FR-02, M4.3 CSV change log, M4.5 demo seed script (pyRevit button) + `docs/DEMO-MODEL.md`. Order of work: M4.1 → M4.3 → M4.5 → M4 gate |
| Remaining 2.0 | Planned | M4 orders → M4 gate on the demo model (also review the CL-02 template rows that raise CL-11/CL-03) → M5.1 light polish (sticky preview footer) → M5.3 measure → M5.4 README → M5.5 recording (you) → M5.6 release. Worksharing stays postponed |

Known open points: at the M2 gate the ClientModel **local copy was saved once by mistake** (27 Oct 01:53, "Save locally" chosen by a mis-aimed click on the close dialog): it now holds the ModelGuard view and two empty selection sets; the central is untouched. ClientModel scores 76 / 100 after the gate fixes (was 69; SCAN-BASELINE.md F);
the score can drop when a mostly-passing check is switched off (correct for the formula, worth explaining in the UI).

The rest of this report is the ModelGuard 1.0 MVP status of 12 October, kept as history.

---

**Revit 2025 add-in · MVP status · 12 Oct 2026**
8 commits (`01f894a`) · about 1,430 lines of C# / XAML · .NET 8 · Revit API 2025

BIM model quality control inside Revit. ModelGuard scans for missing door fire ratings, TFM classification and MMI levels, lists the issues, takes you to the element, and fixes one value at a time with confirmation.

---

## Summary

| Question | Answer | Detail |
|---|---|---|
| Is it complete? | **As an MVP, yes** | All 10 deliverables in the brief exist, and the brief's definition of success has been shown in Revit: open, scan, find, select, correct, rescan. It is not yet a product you could give to a project team (see the gaps below). |
| Does the code look alright? | **Sound, with known gaps** | Clear structure, one place that writes to the model, correct use of Revit's threading model, and an independent review already applied. The main weakness is result accuracy on real projects: phases and design options are not filtered yet. |
| What should it add? | **Accuracy first, then reach** | Filter out demolished and design-option elements, then export issues and add per-project settings. Batch fixes, code-list validation and BCF come after that. |

---

## Milestones and test evidence

"Verified" means it was run in Revit 2025 and the result matched an expected count from planted test data in `GK_TEST_QA`.

| # | Milestone | Status | Evidence |
|---|---|---|---|
| M1 | Add-in loads, ribbon tab and button | ✅ Verified | Loaded on the Snowdon Towers sample: 142 doors read |
| M2 | Door fire-rating rule | ✅ Verified | 3 of 4 doors in fire-rated walls, 2 issues. The unrated door in a plain wall was correctly ignored |
| M3 | Issue dashboard | ✅ Verified | Totals, per-rule summary, issue table, details panel |
| M4 | Select Element | ✅ Verified (deleted-element message not tested) | Selected and zoomed to door 353972 |
| M5 | Safe parameter fix | ✅ Verified | Empty value refused, No cancels, type fix warned "2 elements", Yes applied, rescan cleared both issues, Ctrl+Z restored |
| M6 | TFM and MMI rules | ✅ Verified | 13 elements checked. TFM 6, MMI 7 → 6 after fixing `250` → `300` (instance, 1 element). `275` refused |
| M7 | README, packaging, demo script, interview outline | ✅ Done (demo not yet rehearsed) | `README.md`, `docs/DEMO.md`, `docs/INTERVIEW.md`, `dist/ModelGuard-Revit2025.zip` |
| — | Review hardening (reused IDs, duplicate parameter names, failed rescan after a fix) | ⚠️ Not tested | Implemented and built. Edge cases are hard to set up by hand. Normal fixes still work on this build |
| — | Full scan of a large real project | ⚠️ Not measured | No timing or issue counts yet for Snowdon Towers with all three rules |
| — | REA research (optional in the brief) | 📋 Not started | Deliberately deferred so the MVP came first |

**Totals:** 6 milestones verified in Revit · 1 documentation milestone done · 2 items not yet tested or measured · 1 optional item not started.

---

## Code quality

### What is solid

- Rules only read the model. `ParameterFixer` is the single class that writes, always in one transaction with rollback.
- The modeless window never calls the Revit API itself. Work is queued through an `ExternalEvent`.
- Type parameters are handled explicitly. The confirmation lists every affected element ID.
- Requirements come from `ModelGuard.settings.json`. No codes, ratings or MMI levels are invented.
- Adding a rule takes one class. TFM and MMI are about 15 lines each on a shared base class.
- OpenAI Codex reviewed the code that writes to the model. All 4 of its findings were real and are fixed.

### Gaps found in this review

| Severity | Finding | Where | Fix |
|---|---|---|---|
| 🔴 High | **Demolished and other-phase elements are checked.** On a renovation project, demolished doors and walls will be flagged as missing fire ratings or MMI. | `Rules/RequiredParameterRule.cs:41`, `Rules/DoorFireRatingRule.cs:25` | Skip demolished elements (or limit the scan to a chosen phase), with a setting. |
| 🔴 High | **Secondary design options are counted.** Elements in non-primary design options appear as extra issues and inflate the count. | Same collectors | Check only the main model and primary options by default. |
| 🟠 Medium | **Fixing in workshared models is untested.** Groups are now verified in Revit (refused only when the group is placed more than once, as Revit does; see `SCAN-BASELINE.md` C). Ownership messages still need a workshared model with a second user. | `Services/ParameterFixer.cs` (`Preflight`) | Verify the ownership and workset messages in a workshared test model. |
| 🟠 Medium | **Settings are global, stored next to the DLL.** Every project shares one settings file, and the first scan fails if the add-in sits in a protected all-users folder. Real projects have different TFM and MMI requirements. | `Models/ValidationSettings.cs:35` | Store settings per project, in the model or next to the .rvt, with the global file as the default. |
| 🟠 Medium | **No automated tests.** All verification so far is manual in Revit. | Whole solution | Unit-test settings loading and value parsing now. The rules need a Revit test runner later. |
| ⚪ Low | **Smaller items:** stacked-wall members may each be reported; builds target Revit 2025 only; the DLL is unsigned, so Revit shows a security prompt; the ribbon button has no icon; a scan runs on Revit's thread, which is fine at this size but unmeasured on large models. | Various | — |

---

## Recommended features

### Now (before the interview, about a day)
- **Phase and design-option filtering.** Removes the false positives above. This gives the biggest gain in credibility.
- **Filter the dashboard by rule.** Click a rule summary line to show only its issues.
- **Export issues to CSV.** A file you can attach to a delivery or a BIM coordination meeting.

### Next (first real project)
- **Per-project settings and a settings editor.** Different TFM and MMI rules per project, edited in the UI.
- **Batch fix with preview.** Apply one value to several selected issues, with the complete list shown before Yes.
- **TFM / NS 3451 code-list validation.** Check codes against the project's own list, not just "not empty".
- **Fire-rating consistency.** Door rating at least the wall rating, e.g. EI 30 in an EI 60 wall.
- **BCF export.** Send issues into the coordination tools the team already uses.

### Later (product direction)
- **MMI requirements per delivery milestone**, e.g. 300 at detailed design, 400 at construction.
- **Acoustic rules.** Required dB values per door and wall type.
- **Revit 2024–2026 builds and a signed installer.**
- **Project dashboard.** Issue counts over time across models: the SaaS direction from the brief.

---

## Next steps

1. **Rehearse the demo** with a fresh `DEMO_TEST.rvt`, following `docs/DEMO.md`.
2. **Run a full scan on Snowdon Towers** to get real numbers for the interview and to see the phase and design-option false positives for yourself.
3. **Implement the "Now" features**, with phase filtering first.
4. **Learn the four key files:** `IValidationRule`, `ParameterReader`, `RevitDispatcher`, `ParameterFixer`.
5. **Revit MCP (optional).** The server is registered in Claude's settings, but its tools only load in a new session, and the Revit-side plugin still logs `Failed to create command instance` for all 6 commands. It would let Claude run scans and test data directly. ModelGuard does not need it.

---

*Built with AI assistance (Claude Code as implementer, OpenAI Codex as independent reviewer). Product decisions, BIM rules and all in-Revit testing by the project owner.*
