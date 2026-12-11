---
name: project_threadripper_runs_default_to_sqlite
description: "A C-Test run on threadripper through run-on-threadripper.ps1 tests only the default combinations (MySql:Microsoft with NamedPipes and Tcp) unless -Combinations names others; since 2026-12-09 release gates don't run there at all: they are C-Verify-ReleaseCommit in CI."
metadata:
  node_type: memory
  type: project
  originSessionId: 932a465e-fb44-4fc2-ad76-a6b3a88a3792
  modified: 2026-12-11T08:48:37.990Z
---

The Compze checkout that Cloyt's `C:\Dev\Cloyt\src\run-on-threadripper.ps1` makes on threadripper has the default
`src/TestUsingPluggableComponentCombinations`. Until 2026-12-05 that was SqliteMemory only, and a `C-Test -All` there
passed while two server-database-only specifications failed in CI on every server database (Compze.Tessaging
0.22.0-alpha's release, 2026-12-03). Since SQLite's removal (main 8fc8ce9bf, 2026-12-06) the defaults are
MySql:Microsoft with NamedPipes and Tcp.

**Why:** a brief's "the combinations run on threadripper" is only true when the run names them.

**How to apply:** release gates no longer run on threadripper (Magnus, 2026-12-09, topic
01ec891649c74fd494ea6e080aee1f5d): the gate is `C-Verify-ReleaseCommit` in CI, which covers every pair of pluggable
components. A filtered run on threadripper, where one is still useful, names its combinations with `-Combinations` or
covers only the defaults. Related: [[project_test_database_servers_on_threadripper]],
[[feedback_no_rerun_loops_of_whole_solution_test_runs]], [[project_sqlite_support_is_being_dropped]].
