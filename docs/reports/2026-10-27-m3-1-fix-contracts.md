# Change report: Fix contracts, providers and scan delta

**Date:** 2026-10-27 · **Branch:** `agent/M3.1` @ uncommitted · **Built by:** X (Codex)

## 1. What this change does

Creates reviewable fix plans for CL-02, MM-01 and FR-01 without accessing Revit. A plan includes old and proposed values, target identity, scope, and reasons. Shared type parameters collapse into one row unless their proposed values conflict. Empty values and deletion batches beyond the safety limit cannot be ticked. Rescan comparisons report changed failing counts in a stable order.

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes | Models/Fixes.cs, Models/ScanDelta.cs |
| Tests (`tests/`) | yes | FixesTests.cs, ScanDeltaTests.cs, ModelGuard.Tests.csproj |
| Docs / plans / orders | yes | M3.1.report.md, this report |
| Safety path (preview, token, batch, transactions) | **yes** | Pure preview contracts and SAFE-03 selection only; no model writes |
| Build, release, settings format | test compile list only | Two authorized csproj entries; no settings-format change |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| src/ModelGuard/Models/Fixes.cs | Contracts, providers, selection, undo names and banners | Implements the frozen bulk-preview rules |
| src/ModelGuard/Models/ScanDelta.cs | Ordered failing-count comparison | Shows what a rescan changed |
| tests/ModelGuard.Tests/FixesTests.cs | 35 test cases | Required scenarios and three additional boundaries |
| tests/ModelGuard.Tests/ScanDeltaTests.cs | Five test cases | Delta direction, missing checks, ordering and scores |
| tests/ModelGuard.Tests/ModelGuard.Tests.csproj | Two Compile lines | Links pure production sources into tests |
| docs/agent-orders/M3.1.report.md | Advisory evidence and limitations | Independent hand-in review |
| docs/reports/2026-10-27-m3-1-fix-contracts.md | This report | Repository big-change requirement |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | Host: single-node build and test flags | Sandbox helper-node build | Cannot establish proof otherwise |
| 2 | Host: no commit; coordinator commits after review | Frozen order's agent commit | Hand-in count intentionally remains zero |
| 3 | Implementation: fresh provider per For call; Plan snapshots fire settings | Global provider/settings state | Reusing one provider for a different preview replaces settings; caller must preserve preview lifetime |
| 4 | Implementation: duplicate instance targets skip after first row | Duplicate writes or silently dropped findings | Reviewer may prefer different message/policy for malformed duplicate input |

## 5. Verification

```text
cmd /d /c "dotnet build ModelGuard.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false && dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false"
Build succeeded.
    1 Warning(s)
    0 Error(s)
Time Elapsed 00:00:13.94
Passed!  - Failed:     0, Passed:   597, Skipped:     0, Total:   597, Duration: 933 ms - ModelGuard.Tests.dll (net8.0)

cmd /d /c 'dotnet test ModelGuard.sln -c Release --no-build -m:1 -nodeReuse:false --filter "FullyQualifiedName~FixesTests|FullyQualifiedName~ScanDeltaTests"'
Failed!  - Failed:    37, Passed:     0, Skipped:     0, Total:    37, Duration: 61 ms - ModelGuard.Tests.dll (net8.0)
```

The failure above is the required pre-implementation red run against compiling NotImplementedException stubs. Final filtered run:

```text
Passed!  - Failed:     0, Passed:    40, Skipped:     0, Total:    40, Duration: 108 ms - ModelGuard.Tests.dll (net8.0)
git diff --check
(no output)
rg -n "using Autodesk|NotImplementedException" src/ModelGuard/Models/Fixes.cs src/ModelGuard/Models/ScanDelta.cs
(no matches)
```

- Build: `0 Error(s)`, one pre-existing CS8602 warning in ModelGuardWindow.xaml.cs:423; no new warnings.
- Tests: 557 before to 597 after, all passing, none skipped. Both ModelGuard and ModelGuard2 built.
- In Revit / in the page: not run; pure logic order.
- Full outputs and uncommitted hand-in checks: `docs/agent-orders/M3.1.report.md`.

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| Wrong provider lifetime | FixProviders private provider | Custom fire settings differ during approval | Keep provider used for Plan through validation; review at M3.3b |
| Revit integration not proven | Later candidate/executor work | Actual storage or ownership facts differ | M3.2 gathers trusted facts; gate runs Revit |
| Duplicate tally IDs | ScanDelta.Compare | ToDictionary throws | Existing scan contract supplies one tally per check |

## 7. What the reviewer must check

1. Fixes.cs: CL-02 Repair is Auto, Parts is Suggested, other diagnoses skip with Why.
2. Fixes.cs: fire validation calls InputProblem first and normalizes Integer text before IsRated.
3. Fixes.cs: shared type conflicts leave every conflicting finding skipped, with no row.
4. Fixes.cs: Ticked excludes empty values and all Delete rows when total Delete count exceeds 50.
5. ScanDelta.cs: missing counts become zero, unchanged checks disappear, known order precedes ordinal unknown IDs.
6. ModelGuard.Tests.csproj: only the two authorized source links were added.
7. FixesTests.cs: all required named tests exist and tests use real TfmDiagnosis calls.

## 8. Not done, and follow-ups

- No Revit facts, writes, transactions, approval token, or UI integration: M3.2 and M3.3b.
- No FR-01 format repair: M4.1.
- No commit, push or publication: coordinator owns the eventual single commit.

## 9. Evidence

- Commit(s): none; coordinator commits after hand-in review.
- Tests: FixesTests (35 cases), ScanDeltaTests (5 cases); 40 new passing cases.
- Related order: `docs/agent-orders/M3.1.md`; SHA256 checked against the frozen attachment.
- Related report: `docs/agent-orders/M3.1.report.md`.
