# M2 spikes

Results of the two spikes in `docs/superpowers/plans/2026-10-26-modelguard-2-m2-pane.md` (Tasks 1 and 2). Run by Claude
through computer use on `ClientModel_local.rvt`, Revit 2025, never saved (Undo greyed
before every close; the file still dates from 21 Oct).

## S1 — WebView2 in a dockable pane (26 Oct 2026) — **GO**

Spike code: `src/ModelGuard2/UI/DashboardPane.xaml(.cs)`, `Commands/PaneSpikeCommand.cs`, registration in `App.OnStartup`
with `DockablePaneId` `96767870-5fd9-4ed2-aff0-1a6e2333f750`, `VisibleByDefault = false`, docked right.

| # | Check | Result |
|---|---|---|
| 1 | Pane shows the page; page ↔ C# messages work | ✔ Docked at the far right next to the Project Browser; status "Pane spike: page ready (#1)". It opened only **200 px wide** |
| 2 | Float, dock, resize; page reflows | ✔ Dragging the title bar (slowly) floats it; widening to ~580–720 px reflows the page live (horizontal section bar, wide score card). Dock left not tried: same Revit mechanism as floating |
| 3 | Revit Home and back | ✔ Ctrl+D to Home and back: same page, not reloaded (#1, browser #1) |
| 4 | Close with × and reopen | ✔ Comes back instantly at the same place and size; WebView2 not restarted |
| 5 | Revit restart remembers the pane | ✔ Revit restores position, size **and visibility**: a pane open at exit reopens by itself when a model opens |
| 6 | Time from click to page ready | Not measurable: the page is already loaded before the button is pressed (see finding B), so Show is instant |

### Findings that change Task 4

- **A. Revit can rebuild the pane's host, which disposes a WebView2 declared in XAML.** On the first restart the restored
  pane showed "CoreWebView2 members cannot be accessed after the WebView2 control is disposed." Fix, verified on the next
  restart: create the `WebView2` in code on every `Loaded`, dispose and remove it on `Unloaded`, and ignore a start that
  finishes after its control was replaced. The page then reloads after a rebuild; the host must resend its data when the
  page says `ready` (it already keeps the latest data for that).
- **B. Revit loads a hidden pane's content when a model opens**, so WebView2 starts before the user asks for the pane.
  Good for speed; it means the first scan should not start on `Loaded` but on the user's click (or when the pane
  becomes visible).
- **C. Statics in `App` are visible from commands** (diagnostic: `App.Pane` was not null in the button's command), so
  the pane and the dispatcher can live on `App`.
- **D. Initial width.** Revit opened the pane 200 px wide. Task 4 should give `DockablePaneState` a floating rectangle /
  sensible width (about 420 px) so the first view is usable; after that Revit remembers what the user chose.
- **E. Desktop Connector / missing-links messages** appear on some opens of ClientModel and not others; a click on them can land
  on the sheet underneath once they close (hover highlight, no change). Move the mouse away before the next click.

## S2 — isolation mechanics (26 Oct 2026) — **GO, with a different design**

Spike code: `src/ModelGuard2/Commands/IsolateSpikeCommand.cs` ("Isolate (spike)" button). It scans once (50.5 s, 2,718
CL-02 elements), then isolates in a 3D view named "ModelGuard": section box (union of bounding boxes + 1 m), solid red
element overrides, the other model categories half-tone, activate, select, `ShowElements`.

### Timings on ClientModel (ms)

| Step | Run 1: 47 elements, view created | Run 3: 47 elements, view existed | Run 2: 2,718 elements |
|---|---|---|---|
| Find or create view | **45,287** (create) | 3,239 | 1,680 |
| Reset previous overrides | 19 | 280 | 85 |
| Section box | 119 | 24 | 1,050 |
| Element colour overrides | 78 | 23 | 306 |
| Half-tone 112 model categories | 3,951 | – | 305 |
| Commit (Revit regenerates the view) | **41,027** | 1,650 | **68,080** |
| Temporary isolate (run 3 only) | – | 8,343 | – |
| Activate view | 21,488 (first open) | 6 | 2 |
| Select + `ShowElements` | 7,062 | 4,949 | **125,644** |
| **Total** | ~119 s (+ scan) | ~18.6 s | **~197 s** |

Clear (reset overrides, category half-tone, section box): 12.5 s.

### Findings

- **F1. Half-tone can't be undone per element.** With the categories half-tone, an element override with
  `SetHalftone(false)` and solid red still draws **pale pink**: Revit combines half-tone from category and element as
  "either". Category half-tone is out.
- **F2. Temporary isolate needs a transaction** (`ModificationOutsideTransactionException` outside one) and took 8.3 s for
  47 elements. It also hides all context. Out.
- **F3. ModelGuard's own work is cheap** (under 2 s even for 2,718 elements). The time is Revit's: regenerating the 3D
  view on commit (1.7 s for a small section box, 68 s when the box spans the building) and selecting/zooming to many
  elements (5 s for 47, 126 s for 2,718).
- **F4. Creating the view the first time is expensive on a large model** (45 s create + 41 s first regenerate + 21 s
  first open ≈ 2 min). Once.
- **F5. Finding the view by collector costs 1.7–3.2 s** on this model.
- **F6. One isolate = one undo step** ("ModelGuard: isolate"): one Ctrl+Z undid the whole 2,718-element isolate. Undoing
  it also regenerates (~1.5 min).
- **F7. Remembering overridden elements in memory breaks with undo**: after the Ctrl+Z, Clear still "reset 2,718"
  overrides that undo had already removed.
- **F8. The default 3D view type shows scope boxes, levels, grids and reference planes**: on ClientModel the view is buried in
  green scope-box wireframes.
- **F9. Closing after an isolate**: Revit asks "Changes Not Saved" (choose *Do not save the project*) and then about
  borrowed elements (choose *Keep ownership*, which writes nothing to central). Neither model file changed; the central's
  `.slog` session log is updated on every session anyway.

### Decisions for Task 5 and Task 6

1. **Colour with view filters, not per-element overrides.** Two `SelectionFilterElement`s owned by ModelGuard ("ModelGuard
   critical", "ModelGuard warning") hold the element ids; the ModelGuard view gets them as filters with red/amber solid
   fill. Re-isolating replaces the ids in two elements instead of thousands of overrides, clearing is "empty both sets",
   and the state lives in the model so undo keeps it consistent (fixes F7). To verify first in Task 6.
2. **Grey the rest with category transparency + grey lines**, not half-tone (F1): e.g. 60 % surface transparency and grey
   projection lines on model categories; filter colours win over category settings. To verify first in Task 6; fallback:
   no greying, colour + section box only.
3. **No temporary isolate** (F2).
4. **Select and `ShowElements` only up to 50 elements**; above that, zoom to the section box (`UIView.ZoomToFit` after the
   box is set) and say "2,718 elements coloured; too many to select — pick a smaller group to zoom to each" (F3). The 1,000-element override cap in the
   plan is dropped: the cost isn't the overrides.
5. **Set up the view once to be light**: hide scope boxes, levels, grids, reference planes, section/elevation markers and
   links (F8); coarse detail level; hidden-line style. Expect this to cut regeneration too — measure in Task 9.
6. **Cache the view's id per document** (F5); look it up by name only when the cache misses or the element is gone.
7. **Tell the user the first isolate is slow** ("Creating the ModelGuard view — the first time takes a while on large
   models") (F4).
8. **The PRD's "isolate under 1 s" isn't reachable for Revit's redraw on ClientModel.** Proposed target: ModelGuard's own work
   under 1 s; the total (incl. Revit's redraw) recorded per model in Task 9. Agreed by Gustav on 26 Oct; PRD updated.

## Gate follow-up (27 Oct 2026)

- **Decision 2 verified, with a change:** filter colours do win over 60 % category transparency, but only in a *shaded*
  style. In hidden line the transparency doesn't show and walls hide the red doors. The ModelGuard view is now set to
  shaded with edges on every isolate (`c7af07f`), not hidden line (decision 5 changed).
- **Decision 4 changed:** no `ShowElements` on isolate. For rooms it opened a floor plan and left the ModelGuard view; the
  section box already frames the findings, so isolate selects (≤ 50) and zooms to fit.
- **Finding D only half fixed:** the 420 px floating rectangle doesn't apply when docked; docked, Revit uses
  `MinimumWidth` (320 px).
- Revit reports the pane hidden while it is docked or floated; clearing now waits until Revit is free and checks the
  pane is really closed.
