---
name: compze-tests-run-on-vstest
description: "Compze's own test projects use xunit.v3.mtp-off (VSTest); moving them to Microsoft Testing Platform is a deferred effort of its own"
metadata:
  node_type: memory
  type: project
  originSessionId: 6d8015cd-6a88-4763-9a9f-e933ea11de38
  modified: 2026-11-15T05:47:08.900Z
---

Compze's own test projects reference `xunit.v3.mtp-off`, so they run on VSTest. Moving them to Microsoft Testing
Platform was deferred as an effort of its own (Magnus, 2026-11-10): it touches CI's `--blame-hang` flags, the output
parsing of `C-Run-TestRun` and `C-Filter-TestOutput`, and the `--filter` syntax.

Consumers of the Compze.xUnit* packages choose for themselves, `xunit.v3.mtp-off` or plain `xunit.v3`, and need
NCrunch 5.23 or later for xUnit 4.

**Why:** so that nobody folds the move into other work, or takes VSTest for an oversight.

**How to apply:** raise the move with Magnus as a task of its own; don't start it as part of another change.
