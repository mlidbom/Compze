# How much of a full CI run repeats the same tests

Measured 2026-12-05 for Magnus's question on topic 614ccecc243d4a5083d91d27f58b3488: how much of the full matrix's time is
spent running the exact same tests again and again?

**What came of it, the same day:** Magnus chose [his variant](#magnuss-variant-the-test-projects-without-pct-tests-once-on-each-operating-system)
and [every pair of components](#every-pair-of-components-instead-of-every-combination) together, not the proposal below.
`.github/scripts/lib/CiTestJobs.ps1` declares the matrix they made, and says why. This document measured the matrix as it
was before them, of 24 jobs with every combination; the scripts beside it read that matrix's job and artifact names.

**40% of a full run's test time, 114 of 289 runner-minutes, runs a test again with the same value of every pluggable
component the test exercises.** Running each such case once would take a full run from 373 to about 246 runner-minutes
(34% less), and its longest job from 25 to about 18.5 minutes. The proposal below does that without dropping any
combination of components that a test exercises.

## What a full run costs

Green full run 47476105630 (2026-12-05, 24 test jobs), from the timestamps in each job's log. Run 47473610745 gives the
same picture: 363 runner-minutes, 54 of them building.

| Phase | Runner-minutes | |
|---|---:|---|
| Setup: checkout, .NET, the database containers | 7 | 10 s a job; 30–40 s with a database container |
| Build of `Compze.AllProjects.slnx` | 54 | 2.2 minutes in every job |
| Test step: in the test assemblies | 280 | |
| Test step: between the test assemblies | 31 | ~2 s to start each of the 33–39 test hosts |
| After the tests | 1 | |
| **Total** | **373** | |

The run took 61 minutes from start to end (run 47473610745: 55). Its longest job took 25 minutes; the rest was waiting
for runners: a job waited a median 24 minutes (14 in the other run), at most 39, while other runs, flake hunts and other
branches, held them.

## What the test time goes to: by the components a test exercises

A **component-free test** is one that exercises no pluggable component: every test outside `[PCT]` and `[PCTSerializer]`.
It can't reach the components: they exist only inside the matrix's cases. Of the `[PCT]` tests, each is classed by what
its cases exercised in any job: the persistence layer when a case reserved a pool database, the transport when a
transport server started or a tessaging connection ran. Every `[PCT]` test builds a container, so the DI container counts
as exercised in all of them.

A case is **repeated** when another case of the same test, on the same operating system, has the same value of every
component the test exercises. Today each Linux job runs a `[PCT]` test for its 4 DI containers, and there are 18 Linux
jobs and 6 Windows jobs, so each test runs on 72 Linux and 24 Windows combinations whatever it exercises.

| Class of tests | Test methods | Linux | Windows | Share | Distinct | Repeated |
|---|---:|---:|---:|---:|---:|---:|
| Component-free | 3,024 | 48 min | 18 min | 23% | 6 min | **61 min** |
| `[PCTSerializer]` | 112 | 1 | 0 | 0% | 0 | 1 |
| `[PCT]`, DI container and serializer only | 473 | 13 | 3 | 6% | 2 | 14 |
| `[PCT]`, transport, no persistence | 195 | 27 | 11 | 13% | 15 | **24** |
| `[PCT]`, persistence, no transport | 377 | 19 | 3 | 8% | 7 | **15** |
| `[PCT]`, persistence and transport | 426 | 114 | 31 | 50% | 144 | 0 |
| **All** | 4,607 | | | 289 min | 174 min | **114 min (40%)** |

"Distinct" counts each distinct set of values once per operating system: a component-free test once on Linux and once on
Windows; a transport test for each DI container, serializer and transport; a persistence test for each DI container and
persistence layer, with Newtonsoft on SqliteMemory as today.

- **Magnus's hunch holds for the component-free tests:** 3,024 test methods, a quarter of the test time, run 24 times
  where once on each operating system would do. `Compze.Threading.Specifications` alone takes 1.6 minutes of each job on
  average.
- **The hunch needs one refinement:** a test that exercises the transport and no database needs each transport, but not
  each persistence layer; one that exercises the database and no transport needs each persistence layer, but not each
  transport.
- **Half of the test time repeats nothing:** the tests that exercise both, mostly `Compze.Tessaging.Specifications` and
  `Compze.Tests.Integration`, need every combination the matrix has. Cutting there is a different decision: see
  [further levers](#further-levers-each-a-decision-of-its-own).

### How it was measured, and how far to trust it

- **Per-test times** come from TRX files, which CI uploads only for a failed job (the `dumps-*` artifacts). Each of the 24
  job configurations had one from the last 12 hours, from different commits between 2026-12-04 17:45 and 2026-12-05
  03:47. Their test time totals 289 minutes, against the 280 the green run's own logs report.
- **Wall time per class:** the tests of an assembly run in parallel, so each assembly's wall time in each job is shared
  out by its classes' summed test durations.
- **What a test exercised is read from its captured logs,** which is approximate. Tests that use a SQLite file they
  declare themselves, and some DbPool service specifications, reserve no pool database and land in a class without
  persistence. That inflates the "DI container and serializer only" class, at most by its 6%, and moves little else. The
  proposal doesn't rely on it: there the test infrastructure records what each case exercises.
- **The estimates per job** take a job's time to fall with the share of its test time it no longer runs. An assembly whose
  wall time is one long test doesn't shrink so, and the estimates can be off by a minute either way.

## The proposal: each test runs once for each set of values of the components it exercises

### The rule

On each operating system, a test runs once for each distinct set of values of the components it exercises, and nowhere
else:

- **A component-free test,** and a `[PCTSerializer]` test, which runs both serializers in every job anyway: once on Linux
  and once on Windows.
- **A `[PCT]` test:** once for each combination of values of the components it exercises. The DI container and the
  serializer always count as exercised: telling them apart could save at most part of the 14 repeated minutes of the
  "DI container and serializer only" class.

Of the cases with the same set of values, the one that runs is the one on the **first matching combination**: the first
combination, in the order of the run's matrix, that has those values. The order puts SqliteMemory and AspNetCore first, so
a test that exercises no persistence runs on SqliteMemory, and one that exercises no transport runs on AspNetCore. On
Linux the Release job, SqliteMemory:Newtonsoft:AspNetCore, comes first of all.

### How a test's needs are known reliably: declared on the test, verified as it runs

- **`[PCT]` keeps its meaning:** a test that exercises the persistence layer and the transport, run on every combination,
  as today. A narrower declaration says what else a test exercises, such as `[PCT(Exercises.Transport)]`, on the test or
  on its class: 231 of the 240 test classes with `[PCT]` tests are of a single class of tests.
- **The test infrastructure records what each case exercises,** where the component is used rather than where it is
  read: a pool database reserved or a domain database declared, a transport registered or started, or the test reading
  `TestEnv.SqlLayer` or `TestEnv.Transport` itself. `CurrentTestsEndpointHost.Create` reads all four components today;
  it would hand them on without counting them as exercised.
- **A case that exercises a component its declaration leaves out fails,** naming the component and the declaration to
  add. So a declaration can't drop coverage silently: it fails on the first run, locally or in CI. Declaring too much
  costs only time.
- **The first declarations are generated** from a run that records what every case exercised.

Alternatives weighed:

- **By test assembly:** reliable only for the 23 of 35 test assemblies with no matrix tests; most of the repetition is in
  the mixed ones.
- **Measured from the logs,** as above: an estimate, not a guarantee.
- **Found out while running:** run a test's first combination, then skip the combinations that match it on what it
  exercised. Nothing to declare, but a job can't know before running a test whether another job runs it, and what a test
  needs stays invisible in its code.

### How the jobs share the work

The jobs stay as they are, one for each persistence layer, serializer and transport, each with the 4 DI containers. What
changes is that each job knows the run's whole matrix for its operating system, not only its own four combinations:

- **ci-selective-dispatch** (in progress) adds a first job, "Choose the test jobs", that chooses the run's test jobs from the
  full matrix declared in `.github/scripts/lib/CiTestJobs.ps1`. It would also hand each job the run's matrix for its
  operating system, which the job writes into its combinations file beside its own part.
- **The matrix theory** gives each `[PCT]` test only the rows of the job's own part that are the first matching
  combinations of what the test declares.
- **A partial run** has the matrix of the jobs it chose, so it still runs each test once in them.
- **The component-free tests** run in one job on each operating system: on Linux the Release job,
  SqliteMemory:Newtonsoft:AspNetCore, and on Windows SqliteMemory:AspNetCore. The other jobs give `dotnet test` a filter
  that selects only the matrix's cases, by a trait on their rows, and skip the 23 test projects that have none.
- **Locally,** the combinations file is the whole matrix and all of it is the job's own, so C-Test deduplicates the same
  way: a test that exercises no transport runs once instead of twice on the two default combinations.

### Its effect

Each job of green run 47476105630, and estimated with only the cases no other job runs:

| Job | Today | Proposed | Keeps of its test time |
|---|---:|---:|---:|
| Linux MsSql:AspNetCore | 25.2 min | 18.5 min | 71% |
| Linux MsSql:NamedPipes | 18.9 | 11.6 | 57% |
| Linux MsSql:Tcp | 18.6 | 11.3 | 56% |
| Linux MySql:AspNetCore | 23.9 | 17.1 | 69% |
| Linux MySql:NamedPipes | 20.0 | 12.3 | 57% |
| Linux MySql:Tcp | 22.0 | 13.9 | 57% |
| Linux PgSql:AspNetCore | 19.1 | 13.4 | 67% |
| Linux PgSql:NamedPipes | 18.0 | 10.2 | 50% |
| Linux PgSql:Tcp | 19.5 | 11.3 | 49% |
| Linux Sqlite:AspNetCore | 12.2 | 7.3 | 53% |
| Linux Sqlite:NamedPipes | 12.2 | 6.4 | 42% |
| Linux Sqlite:Tcp | 11.1 | 5.6 | 39% |
| Linux SqliteMemory:Newtonsoft:AspNetCore (Release) | 12.7 | 12.7 | 100% |
| Linux SqliteMemory:Newtonsoft:NamedPipes | 10.9 | 7.1 | 58% |
| Linux SqliteMemory:Newtonsoft:Tcp | 10.7 | 6.7 | 57% |
| Linux SqliteMemory:AspNetCore | 13.5 | 10.1 | 74% |
| Linux SqliteMemory:NamedPipes | 10.2 | 6.3 | 58% |
| Linux SqliteMemory:Tcp | 10.4 | 6.5 | 56% |
| Windows Sqlite:AspNetCore | 15.1 | 9.4 | 56% |
| Windows Sqlite:NamedPipes | 12.7 | 6.9 | 40% |
| Windows Sqlite:Tcp | 12.4 | 6.9 | 46% |
| Windows SqliteMemory:AspNetCore | 18.0 | 18.0 | 100% |
| Windows SqliteMemory:NamedPipes | 13.8 | 9.2 | 57% |
| Windows SqliteMemory:Tcp | 11.8 | 7.7 | 60% |
| **Runner-minutes** | **373** | **246** | 34% less |

- **The longest job** goes from 25.2 to 18.5 minutes; in run 47473610745, from 20.4 to 14.8.
- **The two jobs that run the component-free tests** keep all they run today. Windows SqliteMemory:AspNetCore, at 18
  minutes, could hand them to a lighter Windows job.
- **A run still starts 24 jobs,** but frees each runner sooner. The wait for runners, a median 14 to 24 minutes in the two
  runs, comes from what all runs together ask of GitHub; it falls with each run's runner-minutes, by how much these data
  can't tell.

### What CI loses

- **Repetition as an accidental flake detector.** Of the 100 failed CI runs from 2026-12-03 04:11 to 2026-12-05 02:12,
  31 failed in only one to four jobs, and 22 distinct tests flaked in them. 4 of those are component-free, and would run
  twice per CI run instead of 24 times. 8 exercise persistence and no transport, and would run a third as often. That job
  moves to the flake-hunt workflow, run on purpose: a test repeated many times there catches what CI's repetition caught
  by chance.
- **Variety of load around a test.** A component-free test now also runs beside a MySQL or SQL Server container and
  beside other jobs' mix of tests; it would run in two jobs only.
- **Linux Debug for the component-free tests.** They would run in Release on Linux and in Debug on Windows; today they
  run in both on Linux. No code in `src` or `test` has `#if DEBUG`, `Debug.Assert` or `[Conditional("DEBUG")]`.
- **A component-free test that depends on a job's servers** would run in one job only. None was found: no component-free
  test's time differed between the jobs in a way that its commit didn't explain.

## Magnus's variant: the test projects without `[PCT]` tests once on each operating system

Asked on the topic, 2026-12-05: leave `[PCT]` as it is, and run the tests that don't use it once on Linux and once on
Windows, as a test solution of their own.

- **Its effect:** 373 to about 300 runner-minutes, 20% less, and the longest job from 25.2 to 21.8 minutes; with two jobs
  of their own for those tests, about 6 and 7 minutes each, about 306. The proposal above: 246, and 18.5.
- **What it removes:** from 22 of the 24 jobs, the 25 test projects that hold no `[PCT]` test, 63 of the 289 test
  minutes, and starting their test hosts. What it leaves: the 53 repeated minutes of `[PCT]` cases, and the 5 minutes of
  component-free tests inside the 10 test projects that have `[PCT]` tests too.
- **It loses no combination:** a test outside `[PCT]` can't reach the job's components. None of the 25 projects' tests
  reserved a pool database or started a transport, and no test's time in them varied between jobs beyond what its
  commit explained. The 38 tests outside `[PCT]` that do reserve a database or start a transport, of a kind they choose
  themselves, such as a SQLite pool or named pipes, are all in the 10 mixed projects, so they would go on running in
  every job.
- **FlexRef decides how it can be built.** A solution that leaves out a source project makes its projects reference that
  project's package, so its tests would test a released package instead of the commit. Either each solution holds every
  source project and only the test projects are split between them, or every job builds `Compze.AllProjects.slnx` as
  today and gives `dotnet test` only the test projects it should run. What leaving the 25 test projects out of the build
  would save is unmeasured: at most their share of the 2.2-minute build.

## Every pair of components instead of every combination

Asked on the topic, 2026-12-05: how much of every combination could go, losing very little of the realistic odds of
catching a bug?

- **The arrangement:** each job runs one or two DI containers instead of four, chosen so that every container still
  meets every persistence layer, every transport and every serializer: 23 combinations on Linux instead of 72, 12 on
  Windows instead of 24. Only the combinations file of each job changes.
- **With the variant above,** a full run would take about 160 runner-minutes instead of 373, and its longest job about
  13 minutes instead of 25; the jobs with a database server, 6 to 10 minutes. Estimated as above, with the `[PCT]` cases'
  time falling with the number of DI containers a job runs; a long single test doesn't shrink, so jobs may come out a
  couple of minutes longer.
- **What it gives up:** a bug that shows only with three particular components at once, such as one DI container with
  one persistence layer and one transport.
- **What our record says of such bugs:**
  - The failed runs of July to November 2026 followed the persistence layer, the transport and the operating system, not
    the DI container (commit fc61ab357, which put the four containers into one job).
  - In the failed jobs of the two days to 2026-12-05 02:12, the failed `[PCT]` cases fell evenly on the containers: 82
    Microsoft, 79 Autofac, 82 DryIoc, 77 LightInject.
  - The container bugs found in late November, DryIoc's and LightInject's disposal going on outside the thread pool
    (commits b729f56a5, 1fa24324f), failed with that container whatever the persistence layer and transport.
- **A serializer with a container:** the container only creates and disposes the serializer. A bug there shows with that
  container whatever the serializer, or with that serializer whatever the container. Pairs still put each serializer with
  each container.
- **Pairs would also cover what the matrix lacks today:** Newtonsoft with the server persistence layers. Today it runs on
  SqliteMemory only.
- **The matrix stops multiplying:** with every combination, each new value of a component multiplies it. The third
  transport took Linux from 48 combinations to 72, and a fourth would make it 96. With pairs, its size is set by the two
  largest dimensions, 5 persistence layers by 4 DI containers, 20 pairs, so a new transport or serializer adds next to
  nothing.

## Attributes of their own for the tests that exercise part of the matrix

Asked on the topic, 2026-12-05: should the tests that exercise only the transport, only the database, or neither, use
`[PCT]` at all?

- **Why they do:** `[PCT]` is the only attribute the test infrastructure takes components from, and it takes all four.
  `TestEnv.SqlLayer`, `TestEnv.DIContainer`, `TestEnv.Serializer` and `TestEnv.Transport` are `PCTAttribute`'s dimension
  values by position, and `CurrentTestsEndpointHost.Create` reads all four whenever a test creates a testing host,
  registering the persistence layer's DbPool whether its endpoints use a database or not. A test that needs a container
  or a transport had no other attribute to use.
- **An attribute of their own instead,** such as one of DI container, serializer and transport, made with xUnitMatrix, is
  better than the declaration proposed above: a test can't read a component its attribute lacks, so one that touches the
  database fails, as the proposal's verification would make it.
- **What it takes:**
  - `TestEnv` reads a dimension by its type, not its position, and fails naming the dimension the test's attribute lacks.
  - The test infrastructure reads the persistence layer where a database is used, such as by an exactly-once endpoint or
    a tevent store, not when it creates the host.
  - Each attribute reads a combinations file of its own, which CI writes only into the jobs that should run its tests.
    Locally the build derives it from the main one.
- **Its worth after the variant and pairs:** about 20 runner-minutes more.

## Further levers, each a decision of its own

- **Every pair of components instead of every combination:** [its section](#every-pair-of-components-instead-of-every-combination).
  It is the todo of 2026-11-14 at the matrix in `ci.yml`.
- **Fewer jobs.** Each job's fixed cost, setup, the build and starting the test hosts, would be about 3 minutes: 76 of the
  246 runner-minutes. After the proposal, the light jobs, such as Sqlite and SqliteMemory with NamedPipes or Tcp, are 6 to
  7 minutes each, half of it fixed. With the matrix handed to every job, which job runs which combinations no longer decides what is
  covered, so merging them would change only configuration.
- **Test assemblies run one at a time in each job** (`dotnet test -m:1`). Not examined here.

## Reproducing the measurement

The scripts beside this document, run with Python and the gh CLI logged in. The artifacts hold every test's captured
logs: about 2 GB for the 24 jobs, so give the evidence a folder under `$env:TEMP`.

```powershell
python -I dev_docs/ci-matrix-repetition/fetch_ci_evidence.py 47476105630 $env:TEMP/ci-evidence
python -I dev_docs/ci-matrix-repetition/classify_tests.py $env:TEMP/ci-evidence
python -I dev_docs/ci-matrix-repetition/report.py $env:TEMP/ci-evidence
```

- **`fetch_ci_evidence.py`:** the green run's jobs and logs, and the newest failure artifact of each job configuration.
  Artifacts expire after 7 days, and exist only for failed jobs.
- **`classify_tests.py`:** reads the TRX files and classes each test by what its cases exercised.
- **`report.py`:** the tables above.
