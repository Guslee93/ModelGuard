# Open questions

Collected while building on 12 October 2026. Each one has the default I used (or would use) so work isn't blocked. Answer inline or in chat.

## Decisions

### Q1. Scan-scope defaults (MG-02): are these right for your projects?
Implemented defaults (`docs/SCAN-SCOPE.md`):
- **Phase:** the last phase in the project, not the active view's phase.
- **Existing elements:** checked.
- **Demolished and temporary:** skipped.
- **Design options:** main model plus primary options.

The one most worth a second look: should *existing* elements be checked by default? In a renovation, the client may not expect TFM/MMI on existing elements. Changing it is one setting.

**Decided (13 Oct): keep the defaults.** Missing data that nobody sees is worse than an extra issue that can be dismissed, and the defaults match what Revit shows. Renovation projects untick *Existing elements* in their project settings.

### Q2. Where should project-specific settings live? (MG-08, not started)
| Option | Pros | Cons |
|---|---|---|
| **A. JSON file next to the model** (`<model>.modelguard.json`; for a local copy of a central model, next to the central file) | Visible, can be shared and version-controlled, no writes to the model | No local folder for cloud models (ACC/BIM 360) |
| **B. Inside the model** (Revit extensible storage) | Travels with the model, works for cloud and worksharing | Saving settings writes to the model (transaction, ownership, sync); invisible outside Revit |
| **C. Per-user folder keyed by model identity** (`%APPDATA%\ModelGuard\projects\…`) | Works for cloud models, no model writes | Not shared with the team |

**Decided (13 Oct):** A, with the global file underneath. Built in MG-08, see `docs/SETTINGS.md`. B could come later for cloud models.

### Q3. CSV delimiter (MG-07)
The delimiter follows the Windows list separator: `;` on Norwegian Windows, `,` on English. Excel then opens the file in columns on that machine, but a file made on a Norwegian PC and opened on an English one shows as a single column. Alternative: always `;`, which is common in Norway. **Default used:** follow Windows.

**Decided (13 Oct): keep following Windows.** A `sep=` first line was considered and rejected: Excel then ignores the UTF-8 BOM and Æ Ø Å come out garbled. For a file from a PC with another list separator, use Excel's *Data → From Text/CSV* (documented in the README).

### Q4. Severity column (MG-07)
The plan lists *severity* as a CSV column, but rules have no severity yet. Should missing fire rating count as *high* while TFM/MMI are *medium*? Or is severity per project (MG-08)? **Default used:** column omitted.

**Decided (13 Oct): not in v0.2.** A severity ModelGuard chooses itself would be an invented requirement. Later (v0.3): an optional per-rule `Severity` setting, empty by default, exported when set.

### Q5. Should the REA research track stay in v0.2?
See the review comment on the plan. **Default used:** not started; product work first.

**Decided (13 Oct): dropped from v0.2**, deferred indefinitely. It answers no current user problem, and ModelGuard's own source is already readable.

### Q6. Independent review is incomplete
Codex reviewed `v0.1.0..HEAD` twice. Round 1 found one real bug (formula injection through values starting with `-` in the CSV export), now fixed with tests. Round 2 found nothing new in the diff, but both rounds ended **BLOCKED**, not approved: the Codex sandbox on this machine rejects every file read (`blocked by policy`), so it saw only the diff and could not trace `ParameterFixer.Apply`, `ParameterReader` or the UI handlers. Fixing Codex's Windows sandbox read access (a Codex setting, which I didn't change) would allow a complete review. Until then, treat the MG-11 preflight as unreviewed beyond the diff.

**Decided (13 Oct): review before tagging v0.2.** Claude Code's own review of `v0.1.0..HEAD` (it can read the whole code) is the fallback until Codex's file access is fixed; it is not an independent review.

### Q7. Two findings from Snowdon Towers (MG-05)
- **Cased openings** (`Door-Opening` families) are in the Doors category, so they need a fire rating when they're in a rated wall. Exclude them by family name in settings? **Default used:** no change.
- **Missing parameter:** when TFM or MMI doesn't exist in the project, each element gets its own row (3,128 rows in Snowdon Towers). Replace this with one message per rule? **Default used:** no change, because it changes the issue list and the CSV.

**Decided and built (13 Oct):**
- Openings: new setting `DoorFireRating.ExcludeFamilyNameContains`, **empty by default** (an opening in a fire wall usually still needs a rated closure, so excluding one is a deliberate project choice). Also in the settings editor.
- Missing parameter: when a parameter is missing from **every** checked element of a category, one category issue replaces the per-element rows (no element ID; can't be selected or fixed). If it is missing on only some elements, per-element rows stay, because that is a real per-element problem.

## Needs you in Revit (can't be done from here)

1. Run `scripts\deploy.ps1` with Revit closed, then follow `docs/SCAN-BASELINE.md` sections 1-2.
2. **Design options:** the API can't create them. Manual procedure in `docs/SCAN-SCOPE.md`.
3. ~~**MG-05**~~: done on 13 Oct with Snowdon Towers through the bridge (`SCAN-BASELINE.md` section 3). Still worth timing click-to-results in the UI once.
4. **MG-11 preflight:** model groups verified through the bridge (12 Oct). Still needs a workshared test model with a second user (or a second local copy) to verify the ownership messages.
5. **CSV in Excel:** Excel isn't installed on this machine, so opening the CSV in Excel is untested. The file itself is verified (UTF-8 BOM, Æ Ø Å from real Revit data).
6. ~~**Revit MCP bridge**~~: works (used for all checks on 12 Oct). Its code runs inside an open transaction, so use `SubTransaction` or a `FailuresProcessing` handler, not `Transaction`.
