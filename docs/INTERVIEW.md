# ModelGuard: interview outline and talking points

A 10-minute presentation followed by a demo. Speak from your BIM experience. The code is the evidence, not the story.

---

## 1. The problem (1 min)
- Models handed over at each phase must carry required information: fire ratings, TFM classification, MMI.
- Today that is checked with schedules, filters and Solibri/IFC checks, often late and often by hand.
- Missing data is found at handover, when it is expensive to fix and hard to trace back to the element.

## 2. Who needs it (30 s)
- BIM managers: quality control before deliveries, MMI milestones and IFC exports.
- Architects: fix their own data while modelling, without leaving Revit.
- The value is in **finding and fixing in the same place**, with the context of the element.

## 3. What ModelGuard does (demo, about 7 min)
Scan → dashboard → select → fix with confirmation → rescan. See `DEMO.md`.

## 4. How the Revit API connects to C# (1 min)
- Revit loads a .NET 8 DLL listed in a `.addin` manifest file in the add-ins folder.
- `IExternalApplication` adds the ribbon tab at startup. `IExternalCommand` runs when the button is clicked.
- The code references `RevitAPI.dll` / `RevitAPIUI.dll`. Revit provides them at runtime, so they aren't shipped.

## 5. How scanning works (1 min)
- `FilteredElementCollector` queries the model by category, e.g. every door instance.
- Each rule implements `IValidationRule.Validate(document)` and returns plain `ModelIssue` objects.
- Rules only read the model. That keeps scanning safe to run at any time.

## 6. How parameters are accessed (1 min)
- A value can live on the **instance** or on the **type**. `ParameterReader` checks the instance first, then the type, and remembers which one it found.
- Each parameter has a storage type (text, integer, number, element reference), and "empty" means something different for each. A number with no value isn't the same as an empty text.
- Built-in parameters (Fire Rating) and shared parameters (TFM, MMI) are read the same way, by name.

## 7. How transactions make changes safe (1 min)
- Revit refuses model changes outside a `Transaction`. A transaction is also one undo step.
- `ParameterFixer` has two steps: **Prepare** validates and lists every element affected, then the user confirms, then **Apply** runs one transaction and rolls back on any failure.
- Type parameters change every element of that type, so the confirmation shows the count and the IDs. This was a hard requirement: never change many elements silently.

## 8. Modeless window and ExternalEvent (30 s; a good technical detail)
- The dashboard stays open while you work, but Revit only accepts API calls from its own thread when it is ready.
- Button clicks queue work in `RevitDispatcher`. Revit runs it through an `ExternalEvent`.

## 9. The rule engine (30 s)
- `IValidationRule` is the contract. TFM and MMI share `RequiredParameterRule`, so each is about 15 lines.
- Requirements come from `ModelGuard.settings.json`: parameter names, categories, allowed MMI levels. Nothing is hard-coded or invented.
- New rule = one class + one line in `ModelScanner`. The dashboard and fixing work automatically.

## 10. How AI was used (1 min, be direct)
- I worked with Claude Code as the implementation partner. I made the product and BIM decisions, prepared the test cases, and tested every milestone in Revit myself.
- Every feature was accepted only after a test in Revit with known expected counts. That's why there is a test-data generator.
- A second model, OpenAI Codex, reviewed the code that changes the model. It found real edge cases: reused element IDs, two parameters with the same name, and success being misreported. Those were fixed.
- What I learned: specifying requirements precisely and verifying them matters more than typing the code. I can explain every part of the architecture, and I'm still learning C# in depth.

## 11. What's next (30 s)
- Settings editor in the UI; per-project settings saved in the model.
- NS 3451 and more TFM validation (format checks against a code list, not just "not empty").
- Batch fixes with a preview of all changes; an exported quality report (Excel/BCF).
- Rules for acoustics and fire-rating consistency (door rating ≥ wall rating).
- Performance testing on large models; automated tests for the rules.
- Longer term: results pushed to a dashboard for project-wide tracking (the SaaS direction).

---

## Likely questions

| Question | Short answer |
|---|---|
| Why not a schedule or a view filter? | They show data, but don't explain *why* something is required, take you to the element, or guard type-parameter edits. |
| Why only doors in fire-rated walls? | Not every door needs a rating. The requirement follows from the wall. The scope can be changed in settings. |
| What if two parameters have the same name? | ModelGuard detects it and refuses to edit, because it can't know which one is meant. |
| How do you know it works? | Planted test data with known expected counts, and tested at each milestone in Revit 2025. Untested parts are labelled as untested in the README. |
| Did you write the code? | AI wrote most of it to my specification. I directed the architecture and the requirements, and did all the testing. I can walk through any file. |
| Thread safety? | Only Revit's own thread touches the API, through ExternalEvent. The window only queues requests. |
