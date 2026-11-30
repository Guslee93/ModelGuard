# Change report: <title>

**Date:** <yyyy-mm-dd> · **Branch:** `<branch>` @ `<commit>` · **Built by:** <O / X / S / S+ / Cline>

One report per big change (the definition is in `AGENTS.md`). Write it for a reviewer who has not seen the diff.

## 1. What this change does

<Three to six sentences: the result the user sees, and why it was needed.>

## 2. Scope

| Area | Touched? | Files |
|---|---|---|
| Product code (`src/`) | yes/no | |
| Tests (`tests/`) | yes/no | |
| Docs / plans / orders | yes/no | |
| Safety path (preview, token, batch, transactions) | **yes/no** | |
| Build, release, settings format | yes/no | |

## 3. Changes, file by file

| File | What changed | Why |
|---|---|---|
| | | |

## 4. Decisions taken, and by whom

| # | Decision | Alternatives rejected | Consequence if it is wrong |
|---|---|---|---|
| 1 | | | |

## 5. Verification

Paste the commands and their summary lines. Do not paraphrase them.

```
<dotnet build …>
<dotnet test …>
<any grep or script you used to check consistency>
```

- Build: `0 Error(s)`, warnings: <count, and whether new>
- Tests: <count before> → <count after>, all passing
- In Revit / in the page: <what was run, or "not run — gate step">

## 6. Risks and known gaps

| Risk | Where | What would show it | Mitigation |
|---|---|---|---|
| | | | |

## 7. What the reviewer must check

Specific and checkable. Each line names a file and a claim that can be falsified.

1. <file>: <claim to verify>
2. … (at least four lines)

## 8. Not done, and follow-ups

- <what this change deliberately leaves out, and which order or milestone covers it>

## 9. Evidence

- Commit(s): `<sha> <subject>`
- Tests: `<TestClass.Test_Name>` …
- Related orders / reports: `docs/agent-orders/<ID>.md`, …
