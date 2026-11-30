# <ID>: <one-line title>

**Tier:** X / S / S+ · **Order type:** Revit-free / Revit-side · **Milestone branch:** `mg2/<milestone>` · **Your branch:** `agent/<ID>` · **Parallel group:** <A/A2/A3/B1/B2/C> · **Depends on:** <order IDs, or "nothing">

Follow `AGENTS.md` at the repository root. Do only what this order says.

## Goal

<Two or three sentences: what the user gets, and why.>

## Files

Create:
- `<path>`
- `docs/agent-orders/<ID>.report.md` (always yours to write)

Modify (only these):
- `<path>`: <what changes>

## Interface

```csharp
// Exact signatures the rest of the code will call. Do not rename.
```

## Tests to write first

Revit-free orders only. Delete this section for a Revit-side order — the gate checklist replaces it.

- `<TestClass>.<Test_Name>`: <input> → <expected>
- …

## Gate checklist

Revit-side orders only; delete otherwise. The orchestrator runs this in Revit at the gate, so every line must be
observable: a click path, a value read back, or an exact expected line in the self-test JSON.

1. <do this in Revit> → <what must appear, change, or read back>
2. <undo / close / reopen step> → <what must still be true>
3. <what must NOT happen> → <the absence that proves the safety rule (SAFE-01…07) holds>

## Steps

1. Create your branch: `git switch -c agent/<ID> mg2/<milestone>`; confirm with `git branch --show-current`.
2. Write the tests above; run `dotnet test ModelGuard.sln -c Release --filter "FullyQualifiedName~<TestClass>"`: they
   fail. (Revit-free orders only.)
3. Implement.
4. Run the full suite and the build (see `AGENTS.md`, "Done means").
5. Run the two checks in `AGENTS.md`, "Before you hand in", and paste both outputs in the report.
6. Write `docs/agent-orders/<ID>.report.md` and commit once: "<plain sentence>".

## Done when

- <checkable outcome>
- Build `0 Error(s)`, all tests pass, report written, both hand-in checks pasted.
- Change report in `docs/reports/` if this counts as big (see `AGENTS.md`, "Change reports"); otherwise say
  `no report: trivial` in the commit body.

## Out of scope

- <what a well-meaning agent might also do but must not>
- Not <the neighbouring order's job> — that is order `<ID>`.
