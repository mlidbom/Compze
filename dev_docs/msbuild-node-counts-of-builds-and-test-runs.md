# MSBuild node counts of the DevScripts' builds and test runs

**The DevScripts build with 8 MSBuild nodes, and C-Test runs 8 test assemblies at once,** where dotnet by default uses
one node for each logical processor: 32 on Magnus's machine and on threadripper. A machine with fewer logical processors
than that gets one for each, as before. `$script:DefaultMaxCpuCount` and `$script:DefaultMaxParallelTestAssemblies` in
`DevScripts/Compze.psm1` hold the numbers; every command that builds, packs or cleans, such as C-Build, C-Pack, C-Clean,
C-Test's build and C-Compare-PublicApi, passes the first as `-maxCpuCount` unless given `-MaxCpuCount`, and C-Test and
C-Run-TestRun the second, unless given `-MaxParallelAssemblies`.

## Why

- **Magnus's machine is shared,** by several sessions' builds and test runs at once, and is short of processor time and
  memory. Its builds investigation of 2026-11-28 counted 787 MSBuild runs with 31 worker nodes in 35 hours, 530 of them
  started by Compze's DevScripts: 314 C-Test runs, 197 builds and 19 packs. Cloyt's builds hook couldn't cap them,
  since the dotnet call is inside the module.
- **On a machine of 32 logical processors, 32 nodes buy no speed,** measured below, and cost processor time and memory
  that the machine's other work needs.

## Builds: 8 nodes against 32

Compze.AllProjects.slnx on threadripper, 2026-11-29, main at c8c0a8efe. Seconds of wall time; processor-seconds of the
whole machine during the run, which was otherwise idle at about 1.5 cores busy.

| Build | 8 nodes: seconds | 32 nodes: seconds | 8 nodes: processor-seconds | 32 nodes: processor-seconds |
|---|---|---|---|---|
| No-op, nodes started for it | 20.9, 21.4, 21.7, 22.4 | 29.4, 29.9, 30.4, 32.9 | 346 to 373 | 836 to 944 |
| No-op, nodes reused from earlier builds | 14.0, 13.2, 13.0, 12.2 | 20.1, 14.3, 11.4, 11.2 | 192 to 250 | 223 to 569 |
| Rebuild (`--no-incremental`) | 47.4, 48.5 | 52.6, 55.1 | 782, 817 | 1,376, 1,464 |

- **Nodes started for the build,** as for the first build in a while, or with node reuse off: 8 nodes are 30% faster,
  for less than half the processor time.
- **Nodes reused from earlier builds,** node reuse's usual case: once 32 warm nodes exist, in the third and fourth rounds, a
  no-op build with all 32 takes about 1 s less than with 8, for about the same processor time. The first rounds show what
  getting there costs: 24 nodes more to start, and then to warm up.
- **A rebuild:** 8 nodes are 10% faster, for 45% less processor time.
- **Idle nodes hold memory:** after these builds, threadripper's 31 idle reusable nodes held 5.6 GB of working set, 3.1 GB
  of it private, for up to 15 minutes after their last build. 8 nodes hold about a quarter of that.

Cloyt's own solution, measured on threadripper by tooling-with-magnus before this: a no-op build took 9 s with 8
nodes against 18 s with 32, one changed file 12 s against 22, and a full rebuild 22 to 26 s against 28, at half the
processor time.

## Test runs: how many test assemblies at once

The same machine and commit, `dotnet test` on the default combinations, as C-Run-TestRun runs it. Every run passed, 33
test assemblies of 5,966 tests in all.

| Test assemblies at once | xUnit's MaxParallelThreads | Seconds | The run's processor-seconds |
|---|---|---|---|
| 8 | xUnit's default, 32 | 84.3, 82.6, 82.4 | 846, 821, 809 |
| 16 | xUnit's default, 32 | 83.9, 84.1, 84.3 | 892, 876, 885 |
| 32 | xUnit's default, 32 | 85.0, 83.0, 84.8 | 879, 893, 888 |
| 16 | 8 | 83.3, 83.4 | 783, 789 |
| 32 | 8 | 83.7, 82.9 | 810, 813 |

- **How many at once doesn't change how long a run takes.** One test assembly takes most of it:
  Compze.Threading.Specifications, 71 to 80 s of the run's 83, started within 10 s of the run's start at every setting.
  The 32 others add up to about 130 s, which 8 at once fit beside it with room to spare. Run beside more assemblies, the
  slowest gets slower: 71 s beside 7 others, 74 to 75 s beside 15, 78 to 80 s beside 31.
- **8 at once use the least processor time,** about 7% less than 16 or 32.
- **xUnit's MaxParallelThreads at 8, rather than its default of one thread for each logical processor, saved about 10% of
  the processor time,** at the same wall time, with 16 or 32 assemblies at once. With 8 at once it saves 18%: see below.
  Not made C-Test's default: it is a change of its own to propose.
- **On Magnus's machine, loaded,** a C-Test of 2026-11-28 ran 34 test assemblies, 32 at once: the slowest took 75 s, they
  added up to 485 s, and the run 76 s. 485 s over 8 at once is about 61 s, still less than the slowest, so 8 at once
  should take no longer there either. That is an estimate: the machine was too busy to time on.

### 8 test assemblies at once, with xUnit's MaxParallelThreads at its default and at 8

**MaxParallelThreads at 8 cut the run's processor time by 18%, and its wall time by about 1 s,** with 8 test assemblies
at once, C-Test's default. Threadripper, 2026-11-29, main at cf0032b7a, in four rounds that alternated the two settings,
after one uncounted warm-up run of each. Every run passed: 33 test assemblies of 5,970 tests in all. The run's
processor-seconds are those of the run's own processes; the whole machine's add what the rest of the machine used
meanwhile, about 1.7 cores.

| xUnit's MaxParallelThreads | Seconds | The run's processor-seconds | The whole machine's processor-seconds |
|---|---|---|---|
| xUnit's default, 32 | 82.7, 82.8, 82.3, 83.1 | 819, 839, 834, 864 | 963, 985, 1,002, 1,082 |
| 8 | 81.3, 81.4, 81.3, 82.9 | 683, 673, 686, 725 | 817, 806, 829, 975 |

- **The first three rounds:** the run's own processor time 830 processor-seconds on average with xUnit's default, 681 with
  8, 18% less; the whole machine's 983 against 817, 17% less. The wall time 82.3 to 82.8 s against 81.3 to 81.4 s.
- **The fourth round was disturbed in both settings,** under C-Compare-Commands' limit of 4 cores: a download by aria2c
  began on threadripper during it, and Windows Defender scanned beside it at 1 to 2 cores, by the machine stall
  recorder. Its runs cost more processor time at both settings, and the saving stays about the same: 864 against 725.
- **The slowest test assembly is no slower with 8 threads:** Compze.Threading.Specifications took 70.5 to 70.8 s with
  xUnit's default, 69.8 to 70.6 s with 8. The test assemblies' times, by their TRX files' start and finish, added up to
  313 to 326 s with xUnit's default, 292 to 305 s with 8.
- **The figures for xUnit's default agree with the first table's row of 8 at once,** 809 to 846 processor-seconds, in
  the run's own processor time: that table's processor-seconds are evidently the run's own too, not the whole machine's.
- **Measured as below,** with C-Compare-Commands, from the branch faster-no-op-build at 6d007c728, where it isn't merged
  yet, and its C-Measure-Command. MaxParallelThreads was passed as C-Run-TestRun passes it, as a RunSettings argument:
  `-- xUnit.MaxParallelThreads=8`. `COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY` was `true`, as C-Test sets it.

## How it was measured

- **On threadripper,** an AMD Threadripper 1950X of 16 cores and 32 logical processors with 64 GB, idle otherwise: a core
  about half as fast as Magnus's Ryzen 9 9950X3D, which also has 32 logical processors. Magnus's machine was too busy to
  time on.
- **With C-Measure-Command,** in rounds that alternate the settings, each run started once the machine had been quiet for
  a few seconds (`Wait-UntilTheMachineIsQuiet`, from C-Compare-Commands). C-Measure-Command turns node reuse off. The
  runs with nodes reused from earlier builds turned it on again in their command line, and their nodes' work, outside the
  run's job object, counts in the machine's processor time.
- **The processor time is the whole machine's,** C-Measure-Command's command and rest-of-the-machine processor time
  added. The command's alone misses the work of processes outside its job object: reused nodes, the compiler server, and
  Windows Defender scanning what a build writes, about 7 cores during a rebuild.
- **Test runs were `dotnet test Compze.AllProjects.slnx --no-build --logger trx -m:<n>`,** which is what C-Run-TestRun
  runs, on the default combinations, SqliteMemory with Microsoft, Newtonsoft and AspNetCore or NamedPipes. The database
  servers' connection strings were set to nonsense, so that no test could reach threadripper's servers, which Magnus's
  machine's tests use with the same database names.
- **One trap:** pwsh on these machines is the Microsoft Store's, and a command line that starts it runs outside
  C-Measure-Command's job object: its processor time all counts as the rest of the machine's. The command lines started
  dotnet directly.
