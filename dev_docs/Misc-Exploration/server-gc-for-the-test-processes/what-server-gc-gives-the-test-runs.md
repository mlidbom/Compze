# What server GC gives Compze's test runs

**On a 32-processor machine, whole-suite runs took 4% less wall time on server GC, at the same processor time and a
third more peak memory. On CI's 4-processor runners, no change showed beyond the runners' own variation.** So the test
processes stay on workstation GC: CI is Compze's gate, and where its whole suites run. Measured 2026-12-09, on the branch
compze-suites-on-server-gc, whose commits 28165875a to 97ef47ef3 ran the test processes on server GC from
Directory.Build.targets.

`C-Test -ServerGc` runs them on server GC for one run, with no rebuild: for a local whole-suite run, which it makes about
4% faster, and to compare the two again as the code changes (Magnus asked for it, 2026-12-09).

The idea came from Cloyt's suites, whose hub lost 14% of its processor time waiting for the one heap's allocation
lock, and took about 8% less processor time and a third less wall time on server GC (topic
104f885affdd4227aa2e5f48fd4ce7c5). Compze's tests gain far less. Why wasn't measured: most likely they spend much more
of their time waiting, on the database servers and on each other, than allocating.

## Threadripper, alone

Whole-suite runs of `dotnet test Compze.AllProjects.slnx --no-build -m:8 -- xUnit.MaxParallelThreads=8`, as
C-Run-TestRun runs it, on the default combinations (MySql:Microsoft with NamedPipes and with Tcp), alternating the GC,
after one uncounted warm-up run of each. One build served both: the workstation runs passed `-e DOTNET_gcServer=0`,
which reaches the test processes and the processes they start, and overrides their runtimeconfig.json. Every run passed.

| GC | Wall seconds | The run's processor-seconds | The rest of the machine's | Peak memory, all the run's processes at once | The largest process's |
|---|---|---|---|---|---|
| server | 135.4, 134.3 | 1,632, 1,644 | 852, 822 | 2,479 MB, 2,452 MB | 733 MB, 534 MB |
| workstation | 141.4, 140.8 | 1,657, 1,642 | 816, 803 | 1,837 MB, 1,859 MB | 333 MB, 333 MB |

- **The wall time is the slowest test assembly's,** Compze.Tests.Integration: 111 to 112 s on server GC, 118 to 119 s
  on workstation GC. Compze.Tessaging.Specifications took 92 s against 94 to 95 s. The assemblies' times added up to
  345 to 347 s against 356 to 358 s.
- **The rest of the machine** is mostly the MySQL server the tests use, on the same machine.
- **Which GC ran:** C-Get-ServerGcThreads, sampled every 5 seconds, found 32 server GC threads in every test process
  of the server runs, one for each logical processor, and none in those of the workstation runs. So the thread count
  doesn't show how many heaps DATAS let a process use.
- Threadripper's cores are about half as fast as Magnus's machine's, and it has two memory nodes: it overstated
  Cloyt's gain, so the gain on Magnus's machine may be smaller still.

## CI

C-Compare-CiTestTimes, for three full CI runs on server GC against the five latest full runs of the same 14 jobs on
workstation GC (48231751779, 48222211502, 48218859358, 48206678923, 48204229302). Seconds of the tests, summed over the
jobs, against the sum of each job's median; the builds, which the GC doesn't change, show how fast the run's runners
were.

| Run | Linux tests | Linux builds | Windows tests | Windows builds |
|---|---|---|---|---|
| 48234352834 | 1,053 s against 1,201 s, -12% | -7% | 1,062 s against 1,026 s, +4% | +2% |
| 48235777105 | 1,173 s against 1,201 s, -2% | -1% | 1,068 s against 1,026 s, +4% | +7% |
| 48238059044 | 1,249 s against 1,201 s, +4% | +22% | 1,083 s against 1,026 s, +6% | +5% |

A single job's test time varies by 15 to 20% between full runs of the same code. The Linux tests moved with their builds,
so with the runners' speed. The Windows tests took 4 to 6% longer in all three runs, but their builds did too, 2 to 7%:
a small loss can't be distinguished from slower runners.

The first run failed one Tessaging specification on Windows; the failure is unexplained, and was assigned to compze-owner-rep
as a hunt of its own.

## How it was measured

`measure-on-threadripper.ps1`, beside this file, with C-Compare-Commands, whose C-Measure-Command gives the peak memory
of the run's job object: the most private memory its processes had committed at once.
