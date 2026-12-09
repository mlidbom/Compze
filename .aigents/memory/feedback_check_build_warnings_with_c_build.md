---
name: check-build-warnings-with-c-build
description: "C-Test hides its build output; read C-Build's last line, which since 2026-12-05 counts every project's warnings from each one's last compile, even when nothing recompiled"
metadata:
  node_type: memory
  type: feedback
  originSessionId: ada1c74c-f5e4-47c2-ae43-400a38a1609e
  modified: 2026-12-05T17:46:15.198Z
---

To know whether a change builds without warnings, run `C-Build` and read its last line, "Warnings in all N projects:
M". Filtering the output of `C-Test` (which builds first) for `warning ` proves nothing: its build output is not written
to the pipeline, so the filter matches nothing whatever the build said.

**Why:** on 2026-11-13 I converted two public registrars to extension blocks, checked for warnings only through
`C-Test | Select-String 'warning '`, saw none, and committed and pushed two CA1708 warnings. Compze's warnings policy
is zero warnings, fixed and not suppressed. (My own lesson, not something Magnus said.)

**Up-to-date builds:** MSBuild's own "N Warning(s)" counts only the projects it compiled, so on 2026-12-05 it said 0 after
a C-Test while the code had four warnings. Since f8020b8a0 (2026-12-05, topic 26a2f6457eba49879acd152891c7887c) C-Build
also reads each project's last compile's error log (`obj\...\X.sarif`) and its last line counts every project. A project
whose log is missing or stale, as after building an older commit, is named and left out of the count: then use
`C-Build -Clean`. In a checkout on an older main, MSBuild's line is all there is: use `C-Build -Clean` there.

**How to apply:** after the last code edit before a commit, run `C-Build` and check its last line, then `C-Test -NoBuild`
or `C-Test`. Related: [[write-tool-lf-breaks-exact-message-specs]].
