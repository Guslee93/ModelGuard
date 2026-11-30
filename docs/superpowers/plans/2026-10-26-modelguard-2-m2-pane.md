# ModelGuard 2.0 M2 (Pane + Isolate) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (Claude coordinates in this session) with claudex-loop:codex-build for every task marked **Builder: Codex**. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the 2.0 dashboard from its floating window into a Revit dockable pane, and let one click isolate a check's findings in a dedicated "ModelGuard" 3D view with a section box and severity colours.

**Architecture:** A WPF `Page` registered as a dockable pane at startup hosts the same WebView2 page; all page traffic moves from `DashboardWindow` into one `DashboardHost` class. Isolation is split like M1: a Revit-free planner decides which elements, which colours and which section box; one Revit service applies it to the ModelGuard view in a single view-only transaction.

**Tech Stack:** C# 12, .NET 8, Revit 2025 API (`IDockablePaneProvider`, `View3D`, `OverrideGraphicSettings`), WebView2 (Revit's copy), HTML/D3, xUnit.

**Spec:** `docs/MODELGUARD2-PRD.md` sections 6 (Isolate step), 9 (pane, interaction details), 12 (SAFE-07, PERF-03); master plan `docs/superpowers/plans/2026-10-26-modelguard-2-build.md` (M2 section).

**Decisions taken on 2026-10-26 (from Gustav):**
- **One kept view.** A single 3D view named "ModelGuard", created the first time a check is isolated and reused after. Its section box and overrides are reset on every isolate. It stays in the model (others see it after sync to central), but ModelGuard never changes the user's own views or any element.
- **Claude runs the spikes and Revit tests through computer use** (since 27 Oct: only at the gate, reading the Task 7 self-test log first), on `ClientModel_local.rvt`, never saving (Undo greyed and no save prompt on close are the checks). Notes on driving Revit: memory `revit-computer-use-pitfalls`.

**Decisions taken by Claude (change them in review if you disagree):**
- Switching to another model while the pane is open shows a banner "This dashboard shows <scanned model>. Scan <active model>" instead of rescanning automatically: a ClientModel scan takes ~50 s.
- Isolation is the one kind of model change ModelGuard makes without a preview: it only touches the ModelGuard view (section box, per-element overrides in that view, activation) and is its own undo step named "ModelGuard: isolate". The PRD's SAFE-01/SAFE-07 get a sentence saying so (Task 6).
- The modeless `DashboardWindow` is deleted when the pane replaces it (Task 4). ModelGuard 1.0 is untouched.

## How this plan is run (from 27 Oct, to save tokens)

- Revit is tested once, at the gate (Task 8), mainly by reading the self-test log (Task 7). Between tasks: build, unit tests, and the page in the browser pane with sample data.
- Old Tasks 4 + 8 are now Task 4; old 6 + 7 are now Task 6; the self-test is the new Task 7; the gate is Task 8.
- Task 5 (Codex) can run while Claude does Task 4. A fresh session per one or two tasks; this plan and memory are the brief.
- Gate review: one Codex inspection and `code-review` medium.

## Global Constraints

- Revit 2025 only; `ElementId.Value` (64-bit) everywhere.
- "Isolation never changes the user's own views: it uses a dedicated "ModelGuard" 3D view and removes its overrides when the pane closes." (SAFE-07)
- Isolation transactions are named exactly `ModelGuard: isolate` and `ModelGuard: clear isolate`, change only the ModelGuard view, and never an element's parameters or geometry.
- Every request from the page is checked against the current scan (`scan` id) and the scanned document key before Revit is touched, as select and fix already are.
- "ModelGuard makes no network calls." (SAFE-06) The page stays embedded in the DLL.
- Isolate target (revised after spike S2, agreed by Gustav 26 Oct and in the PRD): **ModelGuard's own work under 1 s**; the total including Revit's redraw is measured and recorded per model (S2 on ClientModel: ~10–18 s for 47 elements with the first design, ~197 s for 2,718).
- ModelGuard 1.0 builds, runs and keeps its behaviour; its tests stay green.

## Review Focus

1. The user switches to another model (or closes the scanned one) and clicks a check row: isolation must refuse with the "active model is not the one that was scanned" message, not act on the wrong document. Test: Task 8 step 3.3 (the document check is Revit-side, like select and fix).
2. An element was deleted (or its ID reused) since the scan: it is skipped and counted in the status ("2 elements no longer exist"), never selected by a reused ID. Test: Task 5 `Targets_SkipMissingElements` (planner gets only existing elements) and Task 6 step 6.
3. The pane is closed while a check is isolated, or Revit closes the document first: overrides are cleared when possible and nothing throws. Test: Task 8 step 3.4.
4. The ModelGuard view is borrowed by another user (workshared): isolation falls back to select-and-zoom with a message naming the owner. A second user can't be simulated on this PC, so the decision is unit-tested: Task 5 `ForOwnership_OtherUser_SelectOnly`; Task 6 reads the owner with `WorksharingUtils.GetCheckoutStatus` and passes it in.
5. A check with thousands of elements (CL-02: 2,718 on ClientModel): isolation stays usable. S2 showed the cost is Revit's selection and redraw, not the colouring, so above 50 elements ModelGuard colours and frames them but doesn't select them. Test: Task 5 `Plan_SelectsOnlySmallSets`, Task 8 self-test timing.

---

### Task 0: Branch and baseline

**Builder:** Claude.

- [ ] **Step 1:** Branch `mg2/m2-pane` from `master` @ `518cfde`, worktree `.claude/worktrees/mg2-m2-pane` (done when this plan was written).
- [ ] **Step 2:** `dotnet test tests/ModelGuard.Tests` → `Passed: 538`. `dotnet build ModelGuard.sln -c Release` → `0 Error(s)`.
- [ ] **Step 3:** Commit this plan: "M2 plan: dockable pane and isolate".

### Task 1: Spike S1 — WebView2 in a dockable pane

**Builder:** Claude (Revit test via computer use). Throwaway code is allowed in this task; Task 4 replaces it.

**Files:**
- Create: `src/ModelGuard2/UI/DashboardPane.xaml` (WPF `Page` with one `wv2:WebView2` named `Browser` and a `TextBlock` `LoadError`, like `DashboardWindow.xaml`)
- Create: `src/ModelGuard2/UI/DashboardPane.xaml.cs`
- Modify: `src/ModelGuard2/App.cs` (register the pane; a temporary ribbon button "Pane (spike)")

**Interfaces:**
- Produces:
  ```csharp
  public partial class DashboardPane : Page, IDockablePaneProvider
  {
      public static readonly DockablePaneId Id = new(new Guid("96767870-5fd9-4ed2-aff0-1a6e2333f750"));
      public void SetupDockablePane(DockablePaneProviderData data); // FrameworkElement = this; InitialState docked Right; VisibleByDefault = false
  }
  ```
- `App.OnStartup` calls `application.RegisterDockablePane(DashboardPane.Id, "ModelGuard", pane)`. The spike button runs `app.GetDockablePane(DashboardPane.Id).Show()`.
- WebView2 starts on the page's first `Loaded` (a hidden pane has no window handle yet), with the same user-data folder as today: `%LOCALAPPDATA%\ModelGuard\WebView2`. It navigates to the embedded `dashboard.html`. On the page's `ready` message the spike posts `{"type":"status","text":"Pane spike: page ready","kind":"ok"}` back.

- [ ] **Step 1:** Implement the three files above. Build: `0 Error(s)`.
- [ ] **Step 2:** Deploy (build both add-ins, copy DLL + `.addin` into `%APPDATA%\Autodesk\Revit\Addins\2025\<name>\` — `deploy.ps1` with `-ExecutionPolicy Bypass` is refused in auto mode).
- [ ] **Step 3 (computer use):** Start Revit, open ClientModel, click "Pane (spike)". Record in `docs/M2-SPIKES.md` (new):
  1. The pane appears docked right and shows the page; the status line reads "Pane spike: page ready".
  2. Drag it to float, dock it left, resize it to ~380 px wide: the page reflows (sidebar collapses under 980 px).
  3. Open the Revit Home tab and come back: the page is still loaded (no blank WebView2).
  4. Hide the pane with its ×, click the button again: it comes back without restarting WebView2.
  5. Close Revit and start it again: the pane remembers dock position and size (Revit stores this itself).
  6. Time from click to page ready, first and second time.
- [ ] **Step 4: Go / no-go.** Go if 1–4 pass. No-go means: stop, write what failed in `docs/M2-SPIKES.md`, and ask Gustav whether to keep the floating window and do isolation from there (the rest of this plan then skips Tasks 4 and 8).
- [ ] **Step 5:** Commit: "M2 spike: WebView2 in a dockable pane".

### Task 2: Spike S2 — isolation mechanics

**Builder:** Claude (Revit test via computer use). Throwaway command; Task 6 is the real service.

**Files:**
- Create: `src/ModelGuard2/Commands/IsolateSpikeCommand.cs` (temporary ribbon button "Isolate (spike)")

**What it does** on the current dashboard scan's CL-02 issues (first 47, then all 2,718), each part timed with `Stopwatch` and shown in a TaskDialog:
1. Find the 3D view named "ModelGuard" or create one (`View3D.CreateIsometric` with the first 3D `ViewFamilyType`) — `Transaction("ModelGuard: isolate")`.
2. Set its section box to the union of the elements' bounding boxes, padded by 1 m (3.28084 ft).
3. Override the elements' projection and cut colours in that view: critical red `#E5484D`, warning amber `#F59E0B`.
4. Make everything else half-tone, trying in this order and keeping the first that works: (a) `View.SetCategoryOverrides` with `SetHalftone(true)` for every model category shown, element overrides with `SetHalftone(false)`; (b) temporary isolate (`View.IsolateElementsTemporary`) instead of half-tone.
5. Activate the view (`uiDoc.ActiveView = view`, outside the transaction), select the elements, `ShowElements`.

- [ ] **Step 1:** Implement. Build: `0 Error(s)`. Deploy.
- [ ] **Step 2 (computer use):** run it for 47 and for 2,718 elements. Record in `docs/M2-SPIKES.md`: time per part; whether 4a keeps the findings coloured (element override wins over category half-tone) or 4b is needed; whether `IsolateElementsTemporary` needs a transaction; what one Ctrl+Z undoes (the whole isolate, or part); that no other view changed (open {3D} and a floor plan before and after: no change); Undo history entry name.
- [ ] **Step 3: Decision.** Record which half-tone method Task 6 uses, and whether the 1,000-element override cap from Review Focus 5 is needed (needed if 2,718 elements take over 3 s).
- [ ] **Step 4:** Close Revit without saving (no save prompt = no change outside the session's undo stack). Commit: "M2 spike: isolation mechanics measured".

### Task 3: One host for page traffic

**Builder:** Claude.

**Files:**
- Create: `src/ModelGuard2/UI/DashboardHost.cs` — everything in `DashboardWindow.xaml.cs` that isn't the window itself: `RunScan`, `OnPageMessage`, `IssueFor`, `Select`, `Fix`, `Confirm`, `Export`, `RequestExport`, `OpenSettings`, `SendData/SendStatus/SendBusy/Post`, the settings guard, scan state.
- Modify: `src/ModelGuard2/UI/DashboardWindow.xaml.cs` (keeps only window code and forwards to a `DashboardHost`)
- Modify: `src/ModelGuard2/UI/DashboardPane.xaml.cs` (uses the same host)

**Interfaces:**
- Produces:
  ```csharp
  // As built (after spike S1 showed the pane's browser can be replaced): the host doesn't own a browser.
  public sealed class DashboardHost
  {
      public DashboardHost(RevitDispatcher revit, System.Windows.Threading.Dispatcher ui, Func<Window?> owner);
      public static Task<CoreWebView2> StartPageAsync(WebView2 browser);   // profile, settings, embedded page
      public void Attach(CoreWebView2 page);             // talk to this page; latest data/status resent on its "ready"
      public void Detach(CoreWebView2? page);
      public bool RunScan(UIApplication app, string? priorStatus = null);
      public void RequestExport();
      public void OpenSettings();
      public string ScannedDocKey { get; }
      public event Action? ScanCompleted;
  }
  ```
  `owner` gives the Save dialog and the settings window an owner (the window, or Revit's main window for the pane).

- [ ] **Step 1:** Move the code; no behaviour change. Build: `0 Error(s)`; tests: `Passed: 538`.
- [ ] **Step 2 (computer use, regression):** with the window: scan, select an issue (double-click), Export CSV, Settings… opens. Same four in the pane.
- [ ] **Step 3:** Commit: "Dashboard page traffic lives in DashboardHost, shared by window and pane".

### Task 4: The pane replaces the window

**Builder:** Claude. (Was Tasks 4 and 8; merged on 27 Oct.)

**Files:**
- Modify: `src/ModelGuard2/UI/DashboardPane.xaml.cs` (production version of the spike)
- Modify: `src/ModelGuard2/App.cs` (subscribe `ViewActivated` and `DockableFrameVisibilityChanged`; remove the "Pane (spike)" button)
- Modify: `src/ModelGuard2/Commands/LaunchDashboardCommand.cs`, `ExportIssuesCommand.cs`, `OpenSettingsCommand.cs`, `SelfCheckReportCommand.cs` (use the pane's host)
- Modify: `src/ModelGuard2/Web/dashboard.html` (a stale-model banner)
- Delete: `src/ModelGuard2/UI/DashboardWindow.xaml`, `DashboardWindow.xaml.cs`, `src/ModelGuard2/Commands/PaneSpikeCommand.cs`

**From spike S1 (`docs/M2-SPIKES.md`), required:**
- Keep the S1 fix: the `WebView2` is created in code on every `Loaded` and disposed on `Unloaded`; the host resends its latest data when the page says `ready` (finding A).
- Don't scan on `Loaded`: Revit loads a hidden pane when a model opens (finding B). Scan on the button, as below.
- Give the pane a usable first width (~420 px) via `DockablePaneState` (finding D).

**Behaviour:**
- `ModelGuard 2.0` button: shows the pane; if the active document's key differs from `ScannedDocKey` (or nothing scanned), scans it. Export/Settings buttons show the pane first, as they opened the window before.
- `ViewActivated` with a different document than the scanned one: post `{"type":"stale","model":"<active title>","scanned":"<scanned title>"}`. The page shows a banner "This dashboard shows <scanned>. Scan <active>" with a Scan button, and Select/Fix/Isolate stay refused by the existing document-key checks. Switching back hides the banner.
- `DockableFrameVisibilityChanged` for this pane with `DockableFrameShown == false`: queue `IsolationView.Clear` (Task 6) through the dispatcher (a no-op until Task 6).
- `DashboardHost.ScanCompleted` stays (the self-test uses it); the window's bring-to-front goes with the window.

- [ ] **Step 1:** Implement. Build, tests green; a search for `DashboardWindow` and `PaneSpike` in `src` finds nothing.
- [ ] **Step 2:** Check the banner in the browser pane with sample data (post a `stale` message from the console). No Revit test here: the gate covers it.
- [ ] **Step 3:** Commit: "ModelGuard 2.0 opens as a dockable pane; the floating window is gone".

### Task 5: Isolation planner

**Builder:** Codex. **Files:**
- Create: `src/ModelGuard2/Dashboard/IsolationPlan.cs`
- Test: `tests/ModelGuard.Tests/IsolationPlanTests.cs`
- Modify: `tests/ModelGuard.Tests/ModelGuard.Tests.csproj` (link the file)

**Interfaces:**
- Consumes: `ModelIssue` (`ElementId`, `ElementUniqueId`, `RelatedElementIds`, `CheckId`, `IsCategoryIssue`), `Severity`, `RulesetSettings.SeverityOf`.
- Produces:
  ```csharp
  public sealed record Box(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ);   // feet, model coordinates
  public sealed record IsolationTarget(long ElementId, Severity Severity, Box? Bounds);
  public sealed record IsolationPlan(IReadOnlyList<IsolationTarget> Targets, Box? SectionBox, int Skipped, bool SelectElements);
  public enum IsolationMode { View, SelectOnly }
  public static class IsolationPlanner
  {
      public const double PaddingFeet = 3.28084;      // 1 m
      public const int SelectLimit = 50;              // S2: selecting/zooming thousands takes minutes; above this, colour and frame only
      // Elements to isolate for these issues: each issue's element plus its related elements, no category issues,
      // the highest severity when an element appears in several issues, sorted Critical first then by ElementId.
      public static IReadOnlyList<(long ElementId, Severity Severity)> Elements(IReadOnlyList<ModelIssue> issues, Func<string, Severity> severityOf);
      // Section box = union of the targets' boxes padded on every side; targets without a box don't count; null if none has one.
      // SelectElements = targets.Count <= SelectLimit.
      public static IsolationPlan Plan(IReadOnlyList<IsolationTarget> targets, int skipped);
      // Next element for "click again": (current + 1) % count; 0 when count is 0.
      public static int Next(int current, int count);
      // Workshared view owned by someone else: SelectOnly, with the message the page shows.
      public static (IsolationMode Mode, string? Message) ForOwnership(string? viewOwner, string currentUser);
  }
  ```

**Tests (exact values):**
- `Elements_IncludeRelated_NoCategoryIssues` — issue on 7 with related 8, 9 + a folded category issue → 7, 8, 9.
- `Elements_HighestSeverityWins` — element 7 in a Warning (CL-03) and a Critical (CL-02) issue → (7, Critical).
- `Elements_SortedCriticalFirst` — (9 Warning), (3 Critical), (5 Critical) → 3, 5, 9.
- `Plan_SectionBoxIsPaddedUnion` — boxes (0,0,0,1,1,1) and (5,5,5,6,6,6) → (−3.28084, −3.28084, −3.28084, 9.28084, 9.28084, 9.28084).
- `Plan_TargetsWithoutBoxDontCountForTheBox` and `Plan_NoBoxes_NullSectionBox`.
- `Plan_SelectsOnlySmallSets` — 50 targets → `SelectElements` true; 51 → false; all targets are kept either way.
- `Targets_SkipMissingElements` — `skipped: 2` is carried to the plan (`Skipped` 2).
- `Next_Wraps` — (0, 3) → 1; (2, 3) → 0; (5, 0) → 0.
- `ForOwnership_OtherUser_SelectOnly` — ("anna", "gustav") → SelectOnly, message "The ModelGuard view is borrowed by anna. Showing the elements by selection instead."; (null, "gustav") and ("gustav", "gustav") → View, null.

- [ ] **Step 1:** Work order to `.claudex/work-orders/M2-T5-isolation-plan.md`; `codex-build` in a temp worktree; inspect; run tests. Runs while Claude does Task 4.
- [ ] **Step 2:** Commit: "Isolation planner: elements, section box, cap, next, ownership".

### Task 6: Isolate from the page

**Builder:** Claude. (Was Tasks 6 and 7; merged on 27 Oct.) **Files:**
- Create: `src/ModelGuard2/Services/IsolationView.cs`
- Modify: `src/ModelGuard2/UI/DashboardHost.cs` (commands `isolate` with `keys`, `isolate-next`)
- Modify: `src/ModelGuard2/Web/dashboard.html`
- Modify: `docs/MODELGUARD2-PRD.md` (SAFE-01/SAFE-07: isolation is the one previewless change, view-only, its own undo step)

**Interfaces:**
- Consumes: `IsolationPlanner` (Task 5), `ElementSelector.DocumentKey`, the Task 2 decision.
- Produces:
  ```csharp
  public static class IsolationView
  {
      public const string ViewName = "ModelGuard";
      // Returns the status text, e.g. "Isolated 47 elements (CL-02) in 0.4 s. 2 no longer exist."
      public static string Isolate(UIApplication app, string scannedDocKey, IReadOnlyList<ModelIssue> issues, Func<string, Severity> severityOf, string label);
      public static string ZoomTo(UIApplication app, string scannedDocKey, long elementId);
      public static void Clear(UIApplication app);          // removes ModelGuard's overrides from the view, if the doc is still open
  }
  ```
- Elements whose `UniqueId` no longer matches are counted as skipped (same check as `ElementSelector`).
- **How it colours (spike S2 decisions, `docs/M2-SPIKES.md`):** two `SelectionFilterElement`s "ModelGuard critical" / "ModelGuard warning" hold the ids and are applied to the view as filters with solid red/amber; the other model categories get ~60 % surface transparency and grey lines (never half-tone: it can't be undone per element). No temporary isolate. Select and `ShowElements` only when `plan.SelectElements`; otherwise `ZoomToFit` the section box. The view is set up once to be light (scope boxes, levels, grids, reference planes, section/elevation marks and links hidden; coarse detail). Its id is cached per document. The first isolate in a model says it is creating the view and may take a while.
- If the gate shows that filter colours don't hold over the transparent categories, fall back to colour + section box without greying and note it in `docs/M2-SPIKES.md`.
- The name "ModelGuard" is reserved: the first non-template `View3D` with that exact name is the ModelGuard view (created if none exists). This rule goes into the PRD with the SAFE-07 sentence, so a team knows not to use that name for its own views.
- Before the transaction, `WorksharingUtils.GetCheckoutStatus(doc, view.Id, out owner)` feeds `IsolationPlanner.ForOwnership`; SelectOnly falls back to `ElementSelector`-style select and zoom with the message.

**Page behaviour (PRD section 9 "Interaction details"):**
- Checks table: click a row → `send({ cmd: 'isolate', scan, keys: <issue keys with that check_id>, filter: '<ID> <name>' })`; clicking the same row again → `send({ cmd: 'isolate-next', scan })`. The selected row gets `is-sel`.
- Issue drawer: new "Isolate" button next to "Select in model" → `isolate` with that one key.
- Keyboard in the Checks table: Up/Down move the selected row, Enter isolates it.
- Status line shows the host's status text. Fix only what is clearly broken at 380 px and 600 px wide; the full `impeccable` pass is M5.

- [ ] **Step 1:** Implement. Build, tests green.
- [ ] **Step 2:** Check the page in the browser pane with sample data: a row click posts the right `keys`; the second click posts `isolate-next`; keyboard works; no console errors.
- [ ] **Step 3:** Write the PRD sentence. Commit: "Checks rows and the issue drawer isolate in the ModelGuard 3D view".

### Task 7: Self-test command

**Builder:** Claude. Used at this gate and every later one, so a Revit test costs one log read instead of dozens of screenshots.

**Files:**
- Create: `src/ModelGuard2/Commands/SelfTestCommand.cs`
- Create: `src/ModelGuard2/Dashboard/SelfTestReport.cs` (Revit-free record, PASS/FAIL rules and JSON writer; unit-tested)
- Modify: `src/ModelGuard2/App.cs` (the "Self-test" button is added only when `%APPDATA%\ModelGuard\selftest.on` exists, so users never see it)

**What it does, on the active model, never saving:**
1. Scan through the pane's host; record scan time, score, issue count and count per check.
2. Fingerprint the {3D} view and the active view (section box, filters, category overrides) before isolating.
3. For each check ID listed in `selftest.on` (default `RM-01, FR-01, MM-01, CL-02`): isolate; record own-work time, total time (after `RefreshActiveView`), targets, skipped, selected yes/no, and the ModelGuard view's filters and colours read back.
4. `Clear`; read back the ModelGuard view (expect none of ModelGuard's overrides) and the fingerprints (expect unchanged).
5. Write `Documents\ModelGuard\selftest\<model>-<yyyyMMdd-HHmm>.json` and show one TaskDialog with the path and PASS/FAIL per line.

- [ ] **Step 1:** `SelfTestReport` tests first (JSON shape; PASS/FAIL: own work < 1 s, user views unchanged, overrides cleared). Implement the command. Build, tests green.
- [ ] **Step 2:** Commit: "Self-test command writes a JSON report for gate testing".

### Task 8: Measure and gate

- [x] **Step 1:** Deploy; create `selftest.on`.
- [x] **Step 2 (computer use, few screenshots at scale ≤ 0.6, or `mcp-server-for-revit` if it connects):** open ClientModel, click ModelGuard 2.0, run Self-test, read the JSON. Copy the timings into `docs/SCAN-BASELINE.md` section 7. Target: own work < 1 s; record the total.
- [x] **Step 3 (computer use, only what the log can't show; one screenshot each):**
  1. The ModelGuard view after isolating RM-01: red elements in a section box, the rest transparent grey.
  2. Ctrl+Z once: the isolate is undone as one step; the Undo list says "ModelGuard: isolate".
  3. Open a second model (a new empty project) → banner; click a CL-02 row in ClientModel's pane → the "not the one that was scanned" message.
  4. Close the pane while isolated, reopen: no ModelGuard colours left. Close the model while isolated: no error dialog.
  5. Close Revit: "Do not save the project" (and "Keep ownership" if asked).
- [x] **Step 4:** `verification-before-completion`: tests, build.
- [x] **Step 5:** One Codex inspection (claudex runner `inspect --builder claude`, base `518cfde`) and Claude `code-review` medium; one fix round, then report residuals.
- [x] **Step 6:** Update `docs/STATUS.md` (M2 row) and the master plan's M2 checkboxes.
- [x] **Step 7:** Lesson (Concept → Revit example → your code → why) on dockable panes and the ExternalEvent bridge, 3 questions; wait for answers. Given 27 Oct; answers not given yet.
- [x] **Step 8:** `finishing-a-development-branch` → merge into `master` after Gustav's OK.
