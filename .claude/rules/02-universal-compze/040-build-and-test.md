# Build and test

## Prerequisites

- .NET SDK (version specified in `global.json`, at the repository root)
- PowerShell with the DevScripts module imported: see [DevScripts](050-devscripts.md)

## Building

```powershell
C-Build                  # Build the solution (preferred); its last line counts the warnings in every project, compiled or not
C-Build -Clean           # Deep clean then build
dotnet build Compze.AllProjects.slnx  # Alternative: direct .NET CLI
C-Build-Website          # Build the website with DocFX: fails, listing them, on any warning
```

Every command that builds, packs or cleans the solution, C-Test's build and the release commands included, builds with 8
MSBuild nodes unless given `-MaxCpuCount`. With MSBuild's node reuse off, 4 nodes need no gap from machine-manager, one
such command at a time: `$env:MSBUILDDISABLENODEREUSE = '1'; C-Build -MaxCpuCount 4`. At 8, ask it for a gap first.

A change to a published page (`_docs/`) is checked with `C-Build-Website`, and, when the page's example code
(`_docs/*.cs`) changed, with `C-Build`, which compiles it.

## Building on threadripper

Follow the `running-on-threadripper` skill to send the commit and create its worktree. From each new Compze
worktree there, run `sh .claude/attach-shared-claude-config.sessionstart-hook.sh` before importing the module
and running `C-Build`. The hook attaches the shared catalog that the build verifies. If PowerShell cannot find
`sh`, use Git for Windows' shell, `& "$env:ProgramFiles/Git/bin/sh.exe"`, with the same argument.

## Running tests

```powershell
# DevScripts (preferred) — C-Test BUILDS BY DEFAULT
C-Test                         # Build + run the tests, skipping each test assembly unchanged since it passed
C-Test -All                    # Build + run all tests
C-Test -NoBuild                # Skip building, just run tests
C-Test -SingleThreadedTesting  # Sequential execution (for debugging)
C-Test -Iterations 5           # Run suite 5 times, show summary
C-Test -Clean                  # Deep clean + build + test
C-Test -FullGitReset           # Full git clean + build + test

# A subset of the tests, on chosen combinations of pluggable components, or both
C-Test -Filter "FullyQualifiedName~MyTestClass"
C-Test -Combinations 'PgSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes'
C-Test -Combinations 'MsSql:Microsoft:NamedPipes' -Filter "FullyQualifiedName~CQRS.TaggregateStores"
C-Test -Filter "FullyQualifiedName~ExactlyOnceThroughput" -ShowOutput  # also what the passing tests wrote, such as measurements
```

C-Test skips each test assembly whose inputs, what it loads when it runs, are the same as in a run in this checkout in
which it passed: the files in its output folder, the environment variables whose names start with `COMPOSABLE_`, and the
.NET runtimes installed. A changed comment changes no input. It lists what it skipped; `-Verbose` says why each of the
others runs. A test project whose tests read outside its output folder says so in its project file: see C-Test's help.

`-Filter` starts the test hosts of only the test projects whose built assemblies hold a class and method whose names, as
`<class>.<method>`, the filter can match, and lists them. A test's fully qualified name has a `+` between a nested class
and the class it is nested in: `FullyQualifiedName~Given_a_thing+when_it_moves`.

`-Combinations` runs the tests on those combinations, and leaves the configuration file and its copies (below) as they
were, also when the run fails or is interrupted. Use it rather than editing the file, which needs a rebuild, and whose
copies a restored file doesn't overwrite.

## Benchmarks: what code costs in nanoseconds and bytes

`test/Compze.Tests.Benchmarks` holds BenchmarkDotNet benchmarks, for comparing two versions of code too fast for a
stopwatch: `dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *ContainerClone*`. Add a benchmark class
there rather than a throwaway project. A size that must not grow is specified as well, with
`ManagedAllocation.BytesAllocatedBy` from Compze.Tests.Infrastructure.

## Test configuration

- Config file: `src/TestUsingPluggableComponentCombinations` (auto-created from `.example` on first build). The build
  copies it into each test project's output, which is what the tests read: after editing it, build again. A run with
  `-NoBuild` or `--no-build` silently uses the combinations of the last build.
- Format: `PersistenceLayer:DIContainer:Transport` (one combination per line, `#` to comment out)
- Default active combinations: `MySql:Microsoft` with each transport: `NamedPipes` and `Tcp`, the fastest of the server
  layers in a run of the suite on each, 2026-12-05. CI tests every pair of pluggable components, on
  Linux and on Windows, where it runs PgSql and MsSql, on the PostgreSQL and the SQL Server LocalDB that GitHub's
  Windows image has: `.github/scripts/lib/CiTestJobs.ps1` says how.
- What the DbPool service lends right now, and to which process: `compze-dbpool-service status`, or
  `compze-dbpool-service status --service threadripper:7531` for threadripper's.

## Testing policy

- **Test thoroughly**: a change to code, or to anything the build or the tests read, isn't done until the whole suite
  has passed on it: in CI with `C-Verify-ReleaseCommit -Branch <branch>`, which runs nothing on this machine or on
  threadripper, or with C-Test. A test assembly that C-Test skips counts as passed in its run: what it loads is the same
  as in a run in which it passed. A change to documents alone, or to comments alone, needs none of it.
- **Performance tests**: If they fail, rerun. Repeated failures are NOT acceptable — do not report success.
- **`COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY`**: Set to `true` (the default in CI and `C-Test`) to run
  performance tests as stress tests only, disabling timing assertions. Set to `false` to re-enable timing checks.
- **`COMPOSABLE_MACHINE_SLOWNESS`**: Set this environment variable (e.g., `5.0`) to adjust performance test
  timing expectations on slow machines. Only applies when stress-test-only mode is off.
- **Don't write one test per pluggable component** — use `[PCT]`
  (see [compze-test-conventions](../path-scoped/compze-test-conventions.md), which loads when touching `test/**`).
