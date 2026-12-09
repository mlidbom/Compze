---
name: project_crashed_test_process_output_is_in_the_trx_stdout
description: "When a Compze test process crashes (FailFast, exit), dotnet test shows only \"[FATAL ERROR] Xunit.Sdk.TestPipelineException\" after ~60 s; the reason is in the TRX's Output/StdOut, which C-Test prints since 2026-12-05; plain dotnet test still doesn't"
metadata:
  node_type: memory
  type: project
  originSessionId: a50d57f8-8102-4585-afb3-5bb752a8f52c
  modified: 2026-12-08T06:08:28.527Z
---

Under the xUnit v3 VSTest adapter that Compze's tests use, a test process that crashes shows in console output and in
the TRX's RunInfos only as `[FATAL ERROR] Xunit.Sdk.TestPipelineException`, after the adapter waits about 60 seconds.
What the process wrote, such as an `Environment.FailFast` message with its stack, is in the TRX's
`<ResultSummary><Output><StdOut>`, ending with the adapter's line `Test process crashed with exit code N.`; in console
output only with `--logger "console;verbosity=detailed"`.

Since 2026-12-05 (main 45692291b, Magnus's go on topic b4df3455d7ba4d1e9eb1c337d18319cd), C-Test and C-Test-Commit
print that output after the failed tests, cut in the middle past 60 lines, and keep the TRX, saying where. A plain
`dotnet test`, NCrunch or CI log still shows only the TestPipelineException.

Traps found building it: a normal failing test also writes an Error RunInfo (its `[FAIL]` line) and its message into
StdOut, so only the adapter's crash line tells a crash apart; and a process that crashes in its first test leaves no
TestDefinitions in its TRX, so nothing in it names the DLL except the adapter's `Discovering: <assembly>` line.

Also: .NET runs no finalizers at process exit, so a finalizer-based check, such as DbPool's never-disposed pool
detector, needs a forced GC inside the run: Compze.Tests.Infrastructure's `FinalizersRunAtTheEndOfTheTestRun`
assembly fixture. A forced GC in a ProcessExit handler doesn't fail the run.

A test process that ends normally is not killed: its ProcessExit handlers run to completion (a 3-second one did, checked
2026-12-08), and what they write to standard error lands in the same TRX StdOut. C-Test deletes the TRX unless a process
crashed, so that output goes unseen in C-Test runs, such as Compze's TestProcessDirectory naming files it couldn't
delete at exit. On Linux the runtime keeps its diagnostics sockets in TMPDIR while a process runs.

**How to apply:** when a run outside C-Test reports a TestPipelineException, read the TRX's StdOut before guessing.
Related: [[feedback_check_build_warnings_with_c_build]].
