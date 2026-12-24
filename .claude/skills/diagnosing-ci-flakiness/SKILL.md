---
name: diagnosing-ci-flakiness
description: >-
  How to find the cause of a test that flakes or fails in CI: reading the load summary and the thread pool state a CI
  run records, what a healthy runner measures, the fingerprint of thread-pool starvation, hunting a flake that won't
  reproduce locally with the flake-hunt workflow, and reading the dumps and the PostgreSQL log in the job log. Use it
  when a CI run fails, or a test times out, runs slowly or fails only sometimes, on the runner or locally: before
  concluding anything about the runner's load, and before rerunning CI to get it green.
---

# Diagnosing CI flakiness: read what the run recorded, then hunt the flake in CI

A CI test that flakes has a cause in the code, and the runner being overloaded is the last hypothesis: the
always-loaded rule on diagnosing CI flakiness says why. This is how to find the cause.

The evidence is already captured — read it before theorising. The CI `Build and Test` step
(`.github/actions/build-and-test/action.yml`) prints a `vmstat` load summary every run, pass or fail:
peak/avg run-queue (`r`), min idle CPU%, iowait, and the busiest samples — judge them against the printed
`logical CPUs`. On Windows it prints the same from performance counters, with how long each drive's writes took.
Separately, `NamedPipeTransportClient` puts the ThreadPool state (free workers, pending
items) into the exception when a connect times out. Saturated looks like run-queue far above the CPU count
with idle near 0, sustained; healthy looks like run-queue near/below it with idle to spare.

Measured baseline, 2026-11-14: the 35 Linux test jobs of three green runs, each job testing four combinations on
**4 logical CPUs**.

- **Over the whole test run, idle averaged 38–78% and the run-queue 1.2–5.1.** MySql jobs are the busiest (idle
  38–60%), SqliteMemory jobs the calmest (62–78%).
- **Every green job has busy seconds too:** idle touches 0–8% in each, the run-queue peaks at 11–26, and at least ten
  of a job's 240–430 seconds have a run-queue of 7 or more. So the peak and the minimum tell nothing by themselves.

Judge by the averages, and by how long the busy stretch lasted. With that much idle on average, a 10-second timeout
is something waiting on an event that isn't arriving, a code or DB cause — not the machine. The box takes ~1.5× a
dev machine's time on pure-CPU work, by an earlier measurement. (`COMPZE_MACHINE_SLOWNESS=5.0` is conservative
padding for perf-test thresholds only, not a measurement of the box.)

A second fingerprint the instruments catch: ThreadPool **pending work draining at ~1 item/second while live
threads climb by ~1/second** is thread-pool starvation from *blocking* code — the machine is fine; the process
is strangling itself, because the pool injects threads that slowly once its minimum is busy. Async code must
never block a pool thread. The 2026-07 case: Windows' named-pipe connect is synchronous under the hood and ran
per-send; fixed by the transport's connection pooling. Reproduce such cases locally with
`DOTNET_PROCESSOR_COUNT=4` — small-machine starvation is invisible on a many-core dev box.

That local reproduction can fail where CI's succeeds: the 2026-11-12 case reproduced in none of ~200 local runs,
`DOTNET_PROCESSOR_COUNT=1` included, and in 11% of Linux CI runs. When a flake won't reproduce locally, hunt it in CI
rather than theorise further:

- **A partial CI run** runs the CI test jobs of the combination a flake showed in, once, and leaves the rest of
  GitHub's runners to others: `gh workflow run ci.yml --repo mlidbom/Compze --ref <branch> -f persistence-layers=PgSql
  -f transports=Tcp -f operating-systems=Linux`, and `-f test-filter='FullyQualifiedName~<the test's class>'` to run
  only its tests. It suits checking a fix, or a flake that shows often; `ci.yml`'s header lists the choices. It never
  verifies a commit: a release, and main, need a full run, started with no choices.
- **The flake-hunt workflow** (`.github/workflows/flake-hunt.yml`): push a branch named `flake-hunt/<what>` with the
  workflow's combination and test project set, and `HUNTED_TEST_FILTER` to run only the hunted tests of a big project,
  with `LOAD_WHILE_HUNTING` when they flake only under the rest of the project's load: the workflow's header says how.
  By default one push runs them 20 times on each of 8 runners. `ci.yml` skips such branches. As in CI, both start
  the DbPool service with DbPool's GitHub action `start-dbpool-service`, which first starts the runner's own server:
  PostgreSQL or MySQL on Linux, PostgreSQL or SQL Server LocalDB on Windows. SQL Server on Linux runs in a service
  container. Unless `LOAD_WHILE_HUNTING` is on, a hunt with a database starts the service afresh for each run.
  On PostgreSQL it also drops the pool databases and restarts PostgreSQL first. The hunt lists each run's slowest tests.
- **One hunt at a time, across all aigents, on at most 8 runners at once.** A CI run takes nearly every runner the
  account has, and several hunts at once are a logjam that keeps anything else from running (Magnus, 2026-12-05, topic
  2584f97bd5a84eb18a9f133d6dcb08b9). Look at `gh run list --workflow flake-hunt.yml` before pushing one: a hunt that
  starts while another is queued or under way fails at once, naming it. A hunt waits while any CI run is queued, and
  yields to the CI runs that a release or top-priority work waits for: cancel it, and hunt again after them. CI runs on
  pushes to main only: a work branch's CI is started by hand, when its results are needed, with
  `gh workflow run ci.yml --repo mlidbom/Compze --ref <branch>` (Magnus, 2026-12-05, same topic).
- **Size a hunt to the failure rate, not to as many runs as fit.** Distinguishing a 2% flake from none takes 150 to 300 runs:
  after 150 runs without a failure, a 2% flake was still missed 5% of the time, after 300, 0.2% of the time. Distinguishing
  two rates takes far more: 3 failures in 160 runs before a change and 4 in 160 after it showed only that the
  flake was there before the change, not that the change made no difference. Lower `RUNS_PER_RUNNER`, or the runners,
  when fewer runs answer the question.
- **A slow test that passes says nothing:** only failed tests print their output. To see where a slow one's time goes,
  make it fail with its evidence on the hunt branch: `flake-hunt/windows-sqlite-accountmanagement-stall`'s
  `UserStoryTest` samples the thread pool, the process's processor time and GC every half second on a thread of its
  own, and fails any user story past 10 s with the samples. Its timestamped log then shows each gap.
- **Make a test's own timeout leave a dump:** `WaitAsyncDumpingTheProcessOnTimeout` (Compze.Tests.Infrastructure)
  dumps the process while the awaited work is still stuck, and names the thread pool's state in the exception.
- **Read the dumps in the job log,** not the artifact: on failure CI prints each dump's thread pool, threads,
  pending awaits (`dumpasync` — where a stuck async operation is suspended) and stacks. Pool workers all parked
  in blocking waits, work items queued and the CPU idle is starvation; the parked frames name the culprits.
  `dumpasync` sees only code compiled with the compiler's state machines, and Compze is compiled with runtime async
  since .NET 11 (dotnet-dump 10.0.750501, 2026-11-14): a flake hunt that needs it sets `RUNTIME_ASYNC` to `false`.
- **PostgreSQL logs lock waits and statements over a second** on Linux. Read the **PostgreSQL server log** step
  after Build and Test or Hunt, even when it failed. A lock wait identifies the lock holder and a slow statement
  shows its SQL and duration.
- **Compze's own log names a slow database call, a slow lend, and what each tessage in flight waited for:** search a
  failed test's output for these first.
  - "A SQL statement took", "A SQL query took … until its result began to arrive" and "Opening a connection took" are
    warnings for a call of two seconds or more (`LongDatabaseWaits` in Compze.Internals.Sql.Common), with the server, the
    database and the statement.
  - "Compze.DbPool: the lend of a database … took", on the standard error, is a lend or join of two seconds or more,
    from Compze.DbPool 0.31.1-alpha on.
  - When the testing host's disposal times out waiting for its endpoints to come to rest, its exception names, for
    each tessage still in flight, who holds it, since when, and the holder's step and for how long (`TessageHolderStep`):
    such as a delivery stream "reading the delivery stream sequence number of its predecessor", or an inbox
    "running its handlers".

  windows-ci-silent-ten-seconds-hunt (2026-12-11) needed a probe of its own to see what these now show.

The 2026-11-12 case: an endpoint's router parked a pool thread in its registry wait for the endpoint's whole life,
and the PostgreSQL sql layers prepared statements synchronously from async code; on a 4-processor runner the
pool's 4–5 threads were all parked and a recording hung in a synchronous socket read for over 10 seconds.

**Synchronous tests starve the pool that a server in the same test process responds on.** xUnit v3's conservative
scheduler runs each test on a pool thread, as many at once as the runner has processors: the pool's minimum. A test
that waits seconds for a program, as the script scenarios wait for pwsh in `Process.WaitForExit`, holds its thread
throughout. A Kestrel stand-in in that process then responds only once the pool adds a thread: after 0.5 s, or, with the
machine's processors 80% busy or more, after a second for each thread the pool has (`PortableThreadPool.GateThread`).
`Task.Wait` notifies the pool that its thread blocks, and the pool adds threads at once; a wait on a wait handle, such as
`Process.WaitForExit`, doesn't. The 2026-12-11 case: ReleaseScripts.Specifications on CI's 4-processor Windows runners,
88% busy, failed 14% of runs. Its stand-ins responded up to 4.4 s late, each response the instant a pool stall ended. Since
then, `ScenarioSpecification<TOutcome>` (DevScripts/ScriptScenarios) runs each scenario on a thread of its own, which
`IAsyncLifetime.InitializeAsync` awaits. The probe that showed it, on the branch
`flake-hunt/script-scenarios-thread-pool`, has a thread of its own queue a work item every 100 ms and log each that
runs 200 ms or more late. Beside those stalls it logs when each stand-in got and responded to a request, and when each
script's read started and ended.

**A program a test runs can leave a detached child that outlives it.** gh 2.106 ends by starting `gh send-telemetry`,
detached, with the temporary folder as its working directory. A scenario that deleted its own temporary folder right
after found it "being used by another process", in 2% of runs, once the scenarios ran fast enough to get there first.
The script scenarios set `GH_TELEMETRY=false` for every program they run. When a folder is in use right after the
programs that used it ended, list the processes started since then: the same hunt's `ScenarioRepository.Dispose` does.

**A synchronous socket read that the server never responds to, with the server idle, is a send that never left.**
Npgsql 9 sends the second and later statements of a *synchronous* command, and flushes the whole command, from the
thread pool, while the calling thread waits in `recv`. With the pool starved, `pg_stat_activity` shows as many idle
backends in wait event `ClientRead` as the client has threads in `NpgsqlReadBuffer.Ensure`: each side waits for the
other. The 2026-11-24 case: the memory image state store's two-statement reads stalled 1.6–30 s under forty units of
work from `Task.Run`, on a 32-core machine, until each statement became a command of its own. `psql` from
`C:\Program Files\PostgreSQL\18\bin` reads `pg_stat_activity` on any of the test servers during a stall.

**On Linux, a synchronous socket read waits for a thread-pool thread too, even when the server has responded.** .NET
emulates a synchronous operation on a socket that has gone non-blocking, as Npgsql leaves every socket. The epoll thread
wakes a reader already queued itself, but readiness that arrives before the reader is queued goes to the thread pool,
and only a pool thread then wakes the reader: now and then, by a race. The fingerprint, in a dump: the reader in
`SocketAsyncContext.PerformSyncOperation`, on a `ManualResetEventSlim`, while the `SocketAsyncEngine.EventLoop` thread
sits idle in `WaitForSocketEvents`; and the database logs the statement as done at once (PostgreSQL: the lock taken
with no wait logged). Windows' synchronous socket reads block for real, so it never reproduces there. The 2026-11-25
case: the memory image state store's deck specification ran forty synchronous units of work through `Task.Run`, all
but one blocked their pool threads waiting for the deck, and the one holding it waited 7–30 s for a reply that had
arrived; endpoint tests beside it timed out in the same starvation. Blocking actors of a test belong on threads of
their own (`Task.RunOnDedicatedThreadAsync` from Compze.Threading, `TestingTaskRunner`).

A specification that holds every pool thread on purpose belongs in its project's `WithEveryThreadPoolThreadHeld`
namespace, which CI runs on Linux with `DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1`, so that the epoll thread wakes
every reader itself: see `dev_docs/synchronous-database-sockets-on-linux.md`. The namespace's policy sees only a
specification that holds the pool through `EveryThreadPoolThreadHeld`. The 2026-12-05 case: a tevent store specification
held it by starting 128 blocking units of work with `Task.Run`, so CI ran it with the default sockets, and it failed about
one run in fifty. In a dump (flake hunt 47513053549), `threadpool -wi` showed the reader's wake-up, a
`SocketAsyncEngine+SocketIOEvent` in the global queue, behind 114 of the units of work in the high-priority global queue,
while all 14 workers waited on that one read. The pool added a thread now and then, and each took another unit of work
that waited too, until the connection timed out after 15 s. dotnet-dump 10.0.750501 crashed partway through that dump's
`clrstack -all`, losing the rest of the stacks.

**A dump taken on a timer comes late when the pool is starved:** a timer's callback runs on the pool, so it fires once
the pool frees up, after the stall. `WaitAsyncDumpingTheProcessOnTimeout` has a thread of its own write the dump at the
deadline since 2026-11-25; a test that dumps another way needs the same. Taking a dump freezes the process for
seconds, so other tests of the run may fail beside the one that dumped.

**A transaction that stays active long past its timeout, on an idle machine, is .NET 11.0.0 losing the timeout:**
[dotnet/runtime#136986](https://github.com/dotnet/runtime/issues/136986). Threads starting transactions with new timeouts
at the same moment can break the list `TransactionTable` holds timeouts in, and every transaction beyond the break then
runs on and commits. A test process, with its tests in parallel, does that now and then. The 2026-11-27 case, CI run
46034651748: a tevent's handling with a timeout of a second ran ten seconds and committed. Late timer ticks under load
were blamed for its first sighting, wrongly. `TransactionScopeCe.ExecuteAsync(action, timeout)` has a timer of its own
since; the other units of work's 45-second backstop does not.

**A cancelled SQL Server command still waiting on a lock:** sample `sys.dm_exec_requests` while the blocking
transaction remains open. SqlClient 6.1.3 can clear a cancellation it has just registered as it starts a reader.
The 2026-12-07 outbox case showed `LCK_M_X` on the second publication's delivery stream counter update.
The reproduction and the server's acknowledgement before cancellation are in `dev_docs/hacks-and-fragile-ways.md`.

**On SQL Server, "Incorrect syntax near" a stray character, or "The incoming tabular data stream (TDS) protocol stream
is incorrect. The TDS headers contained errors.", for a statement that is fine, means the server received a garbled
request.** Two causes are known, and what the server received distinguishes them:

- **SqlClient's EventSource was enabled or disabled while the command was written.** SqlClient 6.1.3's
  `TdsParser.WriteRPCBatchHeaders` reads `SqlClientEventSource.Log.IsEnabled()` twice: to size a request's headers, and
  to decide whether to write the 26-byte trace header. When the two reads disagree, the server reads the trace header's
  length and activity id as the statement's text, "Incorrect syntax near" a random character, the same one for every
  command of a thread, whose activity id it is; or it reads the statement's text as headers, "The TDS headers contained
  errors". An `EventListener` that enables SqlClient's EventSource, created or disposed while other threads run commands,
  does it, as can a tracing tool that attaches. The 2026-12-03 case (CI run 47132788206) and the 2026-12-06 cases (CI run
  47649648845, and a threadripper gate with three at the same instant) were this: `CancelSqlClientCommandAtBeginExecute`
  created and disposed a listener around each command it cancelled, from 2026-12-02 until 2026-12-07, when it became one
  listener for the life of the test process. 10 s of `SELECT 1` on four threads beside a listener created and disposed in
  a loop failed 2,993 of 55,562 commands; beside a listener that stays, none.
- **Two users of one physical connection.** SqlClient reads on past a response's final DONE token when more bytes are
  already in its buffer, so a reader that throws from `TrySetMetaData` after an error followed by another result set in
  one `ExecuteReader` means two requests reached the server on one session before the reader read.

**Capture what the server received,** with an extended-events session on the server, which changes nothing in the test
process. For the 2026-12-06 case it showed the batch as the single character U+001A, 26, the trace header's length.
Drop the session afterwards (`DROP EVENT SESSION compze_garbled_statements ON SERVER`):

```sql
CREATE EVENT SESSION compze_garbled_statements ON SERVER
ADD EVENT sqlserver.error_reported(
    ACTION(sqlserver.sql_text, sqlserver.session_id, sqlserver.client_connection_id, sqlserver.database_name)
    WHERE ([error_number] = 102 OR sqlserver.like_i_sql_unicode_string([message], N'%TDS%')))
ADD TARGET package0.ring_buffer(SET max_events_limit = 500)
WITH (MAX_DISPATCH_LATENCY = 1 SECONDS);
ALTER EVENT SESSION compze_garbled_statements ON SERVER STATE = START;
-- Read it, with QUOTED_IDENTIFIER ON: the events are in the XML of
-- sys.dm_xe_session_targets.target_data, joined to sys.dm_xe_sessions on the session's name.
```

The 2026-11-26 case, CI run 45886748771: "Incorrect syntax near '쑀'" for a single-statement SELECT on a fresh connection
of its own, seen once in a few hundred SQL Server jobs, came before that listener, and 320 runs of its project in a flake
hunt didn't repeat it: its cause wasn't found. Hunting it and the 2026-12-03 case found and fixed two real defects:
`IAsyncLock`, then `AsyncLockCE`, let work started under a hold enter after the hold had ended, and the sql layer's pool put a transaction's
connection back in SqlClient's pool before SqlClient's own completion handler had run, which then doomed the connection
in the next transaction that took it: "The requested operation cannot be completed because the connection has been
broken".

What that hunt left for the next one:

- **The flake-hunt workflow runs on SQL Server** (persistence `MsSql`), and with `di: every` on the four DI containers in
  one process, as each CI test job did until 2026-12-05, when CI went to every pair of components, one or two
  combinations to a job (`.github/scripts/lib/CiTestJobs.ps1`).
- **A probe for two users of one SQL Server physical connection,** on the branch `flake-hunt/mssql-garbage-probe-perf`:
  it listens to SqlClient's diagnostic events and reports two commands in progress at once on one `ClientConnectionId`,
  and a close while one is, with both commands' SQL, parameters, transactions and stacks. Two traps it hit: SqlClient
  completes an async command's task before it writes the command's After event, and under runtime async the awaiting
  code may run its next command on another thread meanwhile, so a command ends when Compze's code returns from it; and
  `RuntimeHelpers.GetHashCode` collides among the tens of thousands of SqlConnections a test process makes, so it
  identifies them by a serial number in a `ConditionalWeakTable`. The endpoint catalog's lock session, a connection of
  its own outside the pool, still gives the first trap's false positive.
- **SqlClient's diagnostic events also start work at an exact moment inside SqlClient,** for a deterministic
  specification of a race: `WhenSqlClientHasClosedTheConnectionThatRan` in Compze.Sql.InternalSpecifications runs an
  action once a connection is back in SqlClient's pool, before its close returns.
- **The 2026-12-07 hunt's tools,** on the branch `experiment/sqlclient-eventsource-toggling`: a script that runs
  Compze.Sql.InternalSpecifications in several processes at once on threadripper; a probe, opt-in, that records each
  physical connection's history from SqlClient's diagnostic events and writes it when a command on it fails garbled; and
  the experiment that toggles SqlClient's EventSource beside commands. Without them, the project's own loop on threadripper
  (`C-Test -Filter 'FullyQualifiedName~Compze.Sql.InternalSpecifications' -Iterations 40`) showed the flake once in 40.

**On Windows, the system's temp folder is on C:, the runner's operating-system disk, and its flushes stall for
seconds.** The 2026-11-27 case, CI run 46021615668: two AccountManagement user stories on file SQLite held their
databases for 67-68 s against the DbPool's 65-second reservations. Their timestamped logs, from a flake hunt, showed two
kinds of gap, with the CPU idle and nothing pending in the thread pool: a fresh database's first writes (a dump caught
threads in `sqlite3_step` running schema DDL), and an endpoint's container closing its connections, each close a WAL
checkpoint that Microsoft.Data.Sqlite's `ClearPool` runs under one lock for the whole process, so the endpoint disposals
of every test wait for each other. Same code, the pool's files moved to D:: 27 user stories over 10 s in 40 runs on C:,
none on D:, and the suite twice as fast. CI stored them in `RUNNER_TEMP`, on D:, from then until Compze dropped SQLite on
2026-12-05. Defender's real-time protection is off on those runners, and both
drives are excluded. AccountManagement.Tests had taken 45 s to 2 m 45 s in 11 of the last 150 or so runs of the two
SQLite jobs on Windows, against 30-40 s otherwise, unnoticed while no test failed.
A stall on Windows with the CPU idle and no backlog in the pool: look at what the test stores on C: first.

**SQL Server LocalDB stores a database on C: unless CREATE DATABASE names its files.** It puts one in the profile folder
of its Windows account, whatever its default folder is set to (the machine-wide `DefaultData` of its version is ignored:
probed 2026-12-10). The 2026-12-09 cases, CI runs 48431315825 and 48447626773: the DbPool service readied no database
within its 30 s as the tests started ("8 being created or set up"), and in run 48428318008 a deck specification's commit
waited past 10 s for the server, with the thread pool idle. The Windows jobs print, since: the runner's load and each
drive's write times (`Record-WindowsLoad.ps1`, `Show-WindowsLoad.ps1`), LocalDB's waits and its reads and writes by
drive (`Show-SqlServerLocalDbWaits.ps1`), and how long each of the pool's databases took to create
(`Show-SqlServerLocalDbLog.ps1`). They showed C:'s writes at 4 to 23 ms on average with seconds up to 460 ms, D:'s under 1
ms, and eight creations at 21 s as the tests started. With DbPool's `MicrosoftSqlDatabaseFolder` on D:, the slowest
creation took 6.3 s, and SQL Server's `WRITELOG` waits fell from 231 s to 32 s at most in a job.

**LocalDB still waits for C: with the pool's databases on D:,** whose tempdb, system databases and default trace stay
there. The 2026-12-09 case, CI run 48234352834: a scheduling specification went silent for 10 s and failed at the host's
disposal, a tevent still held by its delivery stream. The 10 s was the disposal's own wait for no tessages in flight
(`AwaitNoTessagesInFlightAsync`, 10 s by default), not a connection's timeout; the database work of both endpoints was slow
throughout, and a best-effort test beside it stalled at the same seconds. On 2026-12-10, run 48654995909, three such
specifications took 10 s each exactly while C:'s writes took 1.4 to 2.4 s, with LocalDB's longest page latch wait at 6.3 s.
The hunt of it (`flake-hunt/windows-silent-ten-seconds`): on runners whose C: was healthy, about 470 runs of the class showed
no stall; with C: kept busy (`SLOW_C_DRIVE_WHILE_HUNTING`), 7 in 480 stalled 7 to 19 s, each in SQL Server or a DbPool lend,
as a dump and a probe of SqlClient's slow operations showed (a DDL statement 5.3 s, an inbox insert 4.4 s), and none in
the transport. What didn't move LocalDB off C:: a junction for its instances folder, which left SQL Server denied access to
master's files, and `ALTER DATABASE tempdb MODIFY FILE` with a restart, after which tempdb was still on C:. With the default
trace off alone, the same hunt had 3 stalls in 480: indistinguishable. A hunt's first run on each runner starts cold: its
first scheduling specification took up to 9 s.

**LocalDB's resource database is on C: too, beside its program, and a system procedure's first run reads its code from
there, one page at a time.** The 2026-12-11 case, CI run 48805197963: a specification's `sp_rename` hit SqlClient's 30 s
timeout, with C:'s writes at 401 ms on average. A lock was suspected first, wrongly: SQL Server counts a wait that ends in a
timeout in full, and the job's wait statistics had no Sch-M wait. The hunt (`flake-hunt/type-id-interning-rename`, run
48837905815), whose probe sampled the rename's request and read its session's waits, showed the first rename in each
runner's instance waiting for about 80 of the resource database's pages, 1.6 to 2.8 s with C: kept busy, and none of the
2,500 renames after it taking a second; the default trace, off on half the runners, made no difference. On a cold instance,
`sp_rename` read 126 of its pages, and `ALTER SCHEMA ... TRANSFER` none. A statement slow only the first time in a Windows job:
look at what it reads from the resource database, which `Show-SqlServerLocalDbWaits.ps1` lists since.

**On a developer machine, Defender scans the temp folder, and a file open waits for its scan.** The 2026-12-05 case:
the interprocess object's specifications in Compze.Threading.Specifications timed out in about one full suite in three on
threadripper, never here, each call stuck in `CreateFile` under `InterprocessObjectFile.Read`. Threadripper's runs stored
their files in Magnus's temp folder, which Defender scans; the aigents' temp folder here, `C:\Dev\AgentTMP`, it doesn't.
The interprocess object then wrote a new file for every update and opened it for every read, so each read after an update
waited for a fresh scan (it keeps its file mapped for an instance's life since, and opens it once per instance), and under a full suite Defender's queue made that 0.3 to 2 s, past 10 s at worst. Its tests
took 41 to 55 s in all there, up to 8 s for one, against 3 s here: a passing run's TRX shows such slowness long before a
test fails. With `TEMP` in `C:\Dev\AgentTMP`, which Defender excludes there too, they took 15 s, none over a second.
Three things that looked like evidence and weren't:

- **"It finished 0 ms after the pool was released"** from `EveryThreadPoolThreadHeld`: writing the dump freezes the
  process, so a wait that ended meanwhile went on only as the pool was released. The pool now stays held after the dump.
- **Defender's own performance recording** (`New-MpPerformanceRecording`) showed no scan over half a second: the time
  is spent queued for a scan, which it doesn't count.
- **A probe process doing the same opens in the same folder** didn't stall: only the test process's files were waiting
  for scans.

What proved it was a kernel trace of the stall, with context-switch stacks, taken during a full suite on threadripper,
from an elevated shell. To repeat the capture there, follow the `running-on-threadripper` skill:
`xperf -on PROC_THREAD+LOADER+FILE_IO+FILE_IO_INIT+CSWITCH+DISPATCHER -stackwalk CSwitch+ReadyThread`, about 10 GB a
minute and a half. A program on TraceProcessor (`Microsoft.Windows.EventTracing.Processing.All`) listed each long wait
of the test process's threads, from `ICpuSchedulingDataSource.ThreadActivity`: the stack it waited at (`SwitchIn.Stack`)
and the thread that woke it (`ReadyThreadStack`). The opens waited in `WdFilter!MpAmPostCreate` → `MpDoScanFile`, woken
by Defender's `MpAsyncScanWorkerThread`. Others waited in `Ntfs!NtfsConvertToNonresident` for 0.3 to 0.9 s, a
synchronous write to a busy disk, as the object pads its staging file to its capacity.

**When SQL Server is slow and the DbPool service's log says nothing, read SQL Server's plan cache.** For each statement
it cached a plan of, `sys.dm_exec_query_stats` reports how often it ran, its slowest run and the processor time it used:

```sql
SELECT TOP 25 SUM(qs.execution_count) AS runs, MAX(qs.max_elapsed_time) / 1000 AS slowest_ms,
       SUM(qs.total_worker_time) / 1000 AS processor_ms, MAX(qs.last_execution_time) AS last_run,
       LEFT(MIN(SUBSTRING(st.text, qs.statement_start_offset / 2 + 1, 200)), 200) AS statement
FROM sys.dm_exec_query_stats qs CROSS APPLY sys.dm_exec_sql_text(qs.sql_handle) st
GROUP BY qs.query_hash ORDER BY SUM(qs.total_worker_time) DESC;
```

The 2026-12-05 case: a release gate on threadripper had five MsSql failures in Compze.Tests.Integration, all in
`WithEveryThreadPoolThreadHeld`. Three failed at teardown, with `DbPoolServiceRefusedException: ... didn't get to it
within 30 seconds`. Two timed out in SQL that needed no thread-pool thread. The service's log held only its tallies, and
kymo showed sqlservr on 15 to 25 of the 32 cores while Cloyt's specifications ran beside the gate. The
plan cache had the service's own search for the sessions holding locks in a returned database first: 12,000 s of
processor time, up to 45 s a run. The service's restarts had planned that search for every database while the
instance was quiet, and those cached plans listed every lock of the instance once for each of its user sessions. A
return waits for the search whenever a session is still connected to its database. DbPool 0.17.1-alpha lists the
locks once, and logs each request it rejects on a deadline as a warning. Compare the execution count and total worker time of the lock query across the stall.
