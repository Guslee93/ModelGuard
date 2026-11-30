# ModelGuard demo script (about 7 minutes)

## Before the interview

- [ ] Make a fresh copy of the test file, e.g. `DEMO_TEST.rvt` (keep **TEST** in the name). Use an empty project with a few walls and a single door family loaded.
- [ ] Open it in Revit 2025, add the problems to show (a door without a fire rating in a rated wall, a wall with empty TFM, a wall with an invalid MMI), then **save**. (The Create Test Data add-in was removed; see README, *Test model setup*, to restore it.) That saved file is the demo starting point.
- [ ] Close and reopen the file, so the undo history is clean.
- [ ] Have `README.md` and the source code open in an editor (Visual Studio or VS Code) on `ParameterFixer.cs`.
- [ ] Practise once with a timer. If something breaks during the demo, reopen the saved file. It always starts from the same state.

## Script

| # | Do | Say (in your own words) |
|---|---|---|
| 1 | Show the plan view with the test walls and doors | "As a BIM manager I spend hours checking whether required information is filled in. ModelGuard does that check inside Revit." |
| 2 | Click **ModelGuard** | "One click scans the model. Three rules: door fire ratings, TFM classification, MMI. All requirements come from a settings file. ModelGuard never assumes a project rule." |
| 3 | Point at the rule summary line "3 of 4 doors are in fire-rated walls" | "It doesn't require a rating on every door. Only doors in fire-rated walls need one. That's a real BIM rule, not a blanket check." |
| 4 | Select a fire-rating row, read the details panel | "It tells me the value is empty, why it is required, and that this is a *type* parameter." |
| 5 | Click **Select Element** | "It takes me to the element. The window stays open while I work in Revit." |
| 6 | Type `EI 60`, click **Fix Selected…**. **Stop at the confirmation** | "Before anything changes, I see old and new value, and the warning that this type is used by 2 doors, with their IDs. Nothing changes silently." |
| 7 | Click **Yes** | "One transaction, one undo step. It rescans automatically and both issues are gone." |
| 8 | Select an MMI issue, type `275`, click Fix | "Validation: 275 is not an allowed MMI level, so it's refused." Then enter `300` and click Yes. "This one is an instance parameter, so only 1 element changes." |
| 9 | Press **Ctrl+Z** in Revit, then **Scan Model** | "Everything is reversible with normal Revit undo." |
| 10 | Switch to the code: `IValidationRule.cs`, then `ParameterFixer.cs` | See the architecture talking points in `INTERVIEW.md`. |

## If something goes wrong

- **No ModelGuard tab:** the add-in isn't installed. Run `scripts\deploy.ps1` with Revit closed.
- **0 issues:** the demo file was saved after a fix. Reopen the clean copy.
- **Revit shows a warning while you're fixing:** that's fine. Explain that ModelGuard uses Revit's own transaction, so Revit's normal checks still apply.
