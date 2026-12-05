# DbPool becomes its own fproj: the plan

Magnus's go, 2026-12-05, on topic `19b92c97e9604146a4c12d503fa6bdc6`; the decisions are on topic
`5b3e4b0e1b0141da9a334a585cad5dc8`, and the evidence is in `dev_docs/dbpool-coupling-inventory.md` at the repository
root. Built by `dbpool-service`, on its branch of that name, one release per step, each through `compze-owner-rep`.

**Where it ends:** the repository `mlidbom/Compze.DbPool`, checked out at `C:\Dev\Compze.DbPool`, with the seven
`Compze.DbPool*` packages under their names of today. Its shipped code uses Compze.Threading and
Compze.Threading.Interprocess alone, by their public APIs, from nuget, with version floors. Its specifications also
take Compze.Must, Compze.xUnitBDD and Compze.Threading.Testing from nuget. Compze takes DbPool and its service from
nuget, through one new package per database, which hold what is Compze.Sql's.

## Where it stands

- **Steps 1 to 3 released together, 2026-12-05** (Create Releases 47490903259): Compze.DbPool 0.12.0, the providers,
  Compze.DbPool.ServiceClient 0.7.0, Compze.DbPool.Service 0.5.0, and Compze.Sql.Testing with its four database packages
  at 0.1.0, all `-alpha`. Both machines' services run 0.5.0, their `RegistryServerPort` renamed `Port`.
- **A patch released, 2026-12-05** (Create Releases 47499206413): a connection per request left a TIME_WAIT each,
  which used up a machine's ports for a service on that machine at some 130 requests a second. The client aborts each
  connection once it has read the answer (ServiceClient 0.7.1), and the service waits for that (Service 0.5.1), which
  also goes on accepting past a connection its client reset in the listening queue. Both machines' services run 0.5.1.
- **Step 4 is built on the branch** (as built, under the step). It waits for the interprocess identity change, which edits
  DbPool and releases first: step 4 merges that release, then ships.

## The steps

Each step leaves both builds green and ships on its own. The first four happen in this repository; the fifth moves
the files.

### 1. Compze.Sql's test-database integration moves to Compze's side (1–2 days)

- **The schema fallback goes.** Both DbPool services run 0.4.0, which sets schemas up, so `DbPoolServiceLender.SetUpHere`
  and the set-up each server provider passes for it go, and with them the providers' use of Compze.Sql's schema
  managers.
- **DbPool can be built without a container:** one public factory per database, taking the reservation length. The
  pool's type becomes an interface, as Compze's rules prefer, since nothing outside DbPool creates or derives from it.
- **New, in Compze: one package per database** holding `MsSqlTestDatabases()`, `MySqlTestDatabases()`,
  `PgSqlTestDatabases()`, `SqliteTestDatabases()` and `SqliteMemoryTestDatabases()`: the pool's registration in
  Compze's dependency injection, one pool per root shared by its clones, and the clearing of the driver pools Compze
  derives for operations that commit on their own (`PoolsOfTheirOwn`), before the pool gives its databases back, through
  a callback the server factories take, which runs before each database goes back.
  - **Names, approved by Magnus on 2026-12-05:** `Compze.Sql.MicrosoftSql.Testing`, `Compze.Sql.MySql.Testing`,
    `Compze.Sql.PostgreSql.Testing` and `Compze.Sql.Sqlite.Testing`, and `Compze.Sql.Testing`, which holds
    `TestDatabaseSchemas` and the registration the four share. The extension methods keep their names.
- **Gone from DbPool:** Compze.Sql.Common, Compze.Sql.<database> and Compze.DependencyInjection, and the friend grants
  from Compze.Sql to DbPool.
- **Released:** the DbPool libraries, and the five new packages at `0.1.0-alpha`.

### 2. DbPool drops SystemCE, Logging, Contracts and Underscore (1–2 days)

- **The conveniences are copied** as plain BCL code. The type-name formatter that builds the key of the machine-wide
  state keeps it byte for byte, so an old and a new DbPool on one machine go on sharing their SQLite reservations.
- **`caf()` is copied into DbPool,** with specifications of its own: a completed await continues where it is; an
  incomplete one whose task completes on a dedicated thread resumes on the thread pool. Each copy names the other.
- **A pool never disposed is reported on standard error;** with the AppContext switch
  `Compze.DbPool.FailFastOnAPoolNeverDisposed`, which DbPool's test sprojs turn on, its finalizer ends the process instead,
  saying where the pool was created. An assembly fixture, `FinalizersRunAtTheEndOfTheTestRun`, has the finalizers run
  before a test run ends. Compze's test harness no longer reads DbPool's leaks. As built by `dbpool-drops-systemce`.
- **Logging goes, simply:** the information and debug lines go; the three warnings (a SQLite reset redone, a lost
  connection to the service, a pool never disposed) go to standard error. `DbPool.SetLogLevel` goes.
- **Contracts' assertions become the BCL's checks,** since the decisions name only the two Threading packages.
- **Released:** the DbPool libraries and the service.

### 3. DbPool's client and service speak a protocol of their own (3–5 days)

- **The protocol:** TCP, one request and one reply per connection, JSON through the BCL's System.Text.Json, a version
  in every request. Three operations: open a pool, reserve a database (with its schema, or none), return a pool. The
  client names the pool it opens, so a retry after a lost reply opens nothing twice; reserving and returning already
  bear a retry.
- **Kept, each with a specification:** the first synchronous reservation with every thread-pool thread held (the
  synchronous path uses blocking sockets, no thread-pool work at all); the retry after a lost reply; 5 seconds to find
  a service the first time, 30 to find one again; a full pool, an unreachable service and a refusal told apart.
- **One switch, at port 7531 as now** (Magnus, 2026-12-05: no stage serving both protocols). The client and the
  service switch in one release, and I update both machines' services as it ships. A branch not yet merged with main
  past it fails its PostgreSQL, MySQL and SQL Server tests against the machines' services until it does; SQLite and CI,
  which starts the service from the branch's own source, are unaffected. `compze-owner-rep` tells the aigents.
- **Gone from the client and the service:** Tessaging, Hosting, Serialization.SystemTextJson, the dependency injection
  packages and TypeIdentifiers. The service keeps Microsoft's hosting, for running as a Windows service, and the
  database drivers.
- **Measured again:** lending times, from this machine against threadripper's service, against today's.
- **Not HTTP on Kestrel** (spike of 2026-12-05, topic `f4a4880bf26e42c5a2c3f4f07d7128db`): `HttpClient.Send` never completes a
  request that needs a new connection while every thread-pool thread is held. SocketsHttpHandler opens connections as
  thread-pool work, a `ConnectCallback` included, and reusing a pooled connection that its scavenger has checked waits on the
  pool too. Its timeouts don't fire under starvation either; a socket's own receive timeout does.
- **As built** (branch `dbpool-own-protocol`): each message is its length in 4 bytes, big-endian, then that much JSON
  (`DbPoolServiceWire`). The client connects to the first of the machine's addresses that answers, on threads of its own, and
  reads and writes blocking sockets whose receive and send timeouts, 45 seconds, end a wait for a service that stops
  answering. The service listens dual-stack (IPv6Any with `DualMode`) unless `ListenOn` is a loopback address. The
  configuration file's `RegistryServerPort` is `Port`: the machines' installed services need the rename as they are updated.
- **Measured** on threadripper, alone, with `test/Compze.Tests.DbPoolLendingTimes/measure-against-a-service-of-its-own.ps1`:
  a service of the pool `lending_times` beside the installed one, on threadripper's servers, the measurement on the same
  machine, each run after one that left the pool's databases there. Medians in ms, Tessaging → own protocol: a new pool's
  first reservation (an open and a reservation); a pool's later reservation; one of 16 pools reserving at once; returning 3
  databases; reservations a second with 16 pools; the process's first reservation, once.

  | | new pool's first | later | 16 at once | returning 3 | a second | process's first |
  |---|---|---|---|---|---|---|
  | PostgreSQL | 2.5 → 3.9 | 1.6 → 2.7 | 1.1 → 2.4 | 1.6 → 3.3 | 60.4 → 63.0 | 338 → 183 |
  | MySQL | 1.4 → 2.9 | 1.1 → 1.8 | 0.9 → 2.2 | 2.4 → 3.4 | 85.9 → 85.5 | 170 → 116 |
  | SQL Server | 1.5 → 5.1 | 0.8 → 2.2 | 0.9 → 2.6 | 1.7 → 3.2 | 46.5 → 47.4 | 149 → 106 |

  Each exchange costs about 1 to 2 ms more than over Tessaging's lasting connection: a connection of its own, made on a
  thread of its own. Throughput, which the writes to the databases bound, is unchanged, and the process's first reservation
  is faster, with no registry to search. The machine's own loopback: across the network each exchange adds a TCP handshake,
  which this didn't measure.

### 4. Compze takes DbPool and its service from nuget (2–3 days)

- **DbPool's specifications get a harness of their own,** out of the unpublished Compze.Tests.Infrastructure: each
  database in turn, child processes, and the fixture that holds every thread-pool thread, copied.
- **Compze stops building DbPool:** its sprojs leave `Compze.AllProjects.slnx` and Compze.Tests.CodePolicies, so FlexRef
  restores them as packages; CI installs the service tool from nuget, at the version a tool manifest names, instead of
  building it; the root `nuget.config` gets the shared feed, with `Compze.*` on both feeds, as
  `dev_docs/consumer-nuget-sources.md` says.
- **DbPool's own CI workflow,** which runs its specifications on SQLite and the three servers, runs here only when
  DbPool's files change. The same file moves with them in step 5.
- **As built** (branch `dbpool-service`):
  - **The harness,** `test/Compze.DbPool.Tests.Infrastructure`: `[PCT]` is a one-dimensional Compze.xUnitMatrix matrix of
    `SqlLayer`, run on the layers `TestUsingSqlLayers` lists, which the build makes from its example (SQLite alone) and copies
    into each specification's output. `DbPoolTestBase` creates its pools as a consumer does, with `IDbPool.PgSql()` and the
    like. DbPool's performance tests, which never ran, are deleted. The specifications take Compze.Must, Compze.xUnitBDD,
    Compze.xUnitMatrix and Compze.Threading.Testing.
  - **Compze:** DbPool's sprojs, the harness and `Compze.Tests.DbPoolLendingTimes` are in `Compze.DbPool.slnx` alone.
    Compze.Tests.CodePolicies loads none of them, and its checks that only DbPool met went; it scans the assemblies of the
    solution's projects alone, as Compze's tests load DbPool's from its packages. The root `nuget.config` maps `Compze.*` to
    `nupkgs`, the shared feed and nuget.org: Compze.Threading.Interprocess, which few of Compze's test sprojs reach as a
    project, restores as a package for DbPool's.
  - **CI** runs the service as the tool at the version `.config/dotnet-tools.json` pins, from the tool's package
    (`.github/scripts/start-dbpool-service.sh`): `dotnet tool run` would run it in a child process the stop script can't reach.
  - **DbPool's CI,** `.github/workflows/dbpool-ci.yml`: a job per SQL layer on Linux, each server in a service container with a
    DbPool service built from the commit, and the SQLite layers on Windows.
- **Until the move, Compze releases no DbPool:** its release tooling packs what `Compze.AllProjects.slnx` holds. A DbPool fix
  then waits for step 5.
- **What it costs Compze from then on:** its tests run DbPool's packages against its own Compze.Threading and
  Compze.Threading.Interprocess. A breaking change to either API breaks DbPool there until DbPool releases against it, which it
  can do only once Compze has released the change. So such a change keeps the old API through one release: Compze adds the new
  one, DbPool moves to it, Compze removes the old.

### 5. The move (1 day)

- **The repository:** created once `compze-owner-rep` agrees; DbPool's files moved with their history; a solution,
  build files, `nuget.config`, and CI and publish workflows of its own, after FlexRef's. The DbPool commands of the
  DevScripts move with it (`C-Start-DbPoolService`, `C-Stop-DbPoolService`, `C-Update-InstalledDbPoolService`,
  `C-Watch-DbPool`); `C-Set-TestDatabaseServers`, which chooses Compze's test servers, stays. `C-Watch-DbPool` pins
  Compze.Threading.Interprocess 0.13: once DbPool takes 0.17, whose objects are named by their file, it pins 0.17 and
  opens the state's mutex as `IAwaitableMutex.Global(new FileInfo($"{stateFile.FullName}.signal"))`, as the
  `interprocess-identity-is-a-file` haigent described on 2026-12-05. Adopting that version raises
  `DbPoolMachineWideState.FormatVersion` with it, v4 to v5 in that haigent's branch: an earlier version locks the same file by
  another mutex. The state's name no longer comes from a SQLite SQL layer's type name, since step 2: each layer returns it as a
  literal, `IDbPoolSqlLayer.MachineWideStateName`.
- **One version for the whole family,** one changelog and one tag per release, so FlexRef's publish workflow serves
  with seven packages in place of one. The first release from the new repository takes a version above every package's
  current one. Without it, the new repository needs Compze's release tooling.
- **Magnus, then:** a nuget.org Trusted Publishing policy for owner MagnusLidbom, repository `mlidbom/Compze.DbPool`,
  workflow `publish.yml`, before its first release. I'll ask through `compze-owner-rep`, with these settings.
- **Compze deletes** DbPool's sources and what its release tooling knows of DbPool.

### 6. First after the move: a returned database's lock-holding sessions

From `compze-owner-rep`, Magnus on topic `54e2094d5a4e4b208d4352eb8eeab117`, the cause on topic
`9d84d6fcd4f0430eb9a7aaf080131406`.

- **The service:** when a database comes back, it ends only the sessions that still hold a lock in it (PostgreSQL's
  `pg_locks`; SQL Server's `sys.dm_tran_locks`, without the shared lock every connection holds on its database;
  MySQL's user-level locks in `performance_schema.metadata_locks`), reports it loudly, naming the reservation that gave
  the database back, then empties it and lends it again. Idle pooled connections hold no locks, so none is touched.
- **Compze, beside it:** the memory image store's message for a missing holder row names the second cause, a holder
  row dropped with the tables. After the move these are two releases, one per repository.

### 7. After the move: a pool's databases come back when its process ends

From `compze-owner-rep`, 2026-12-05, topic `951a56cef2db409ba5066e20f77b16b2`: a process that ends keeps its databases
reserved until the reservations lapse. An experiment's ~95 leaked pools blocked every SQL Server database for 30 minutes.

- **The wish:** tie a pool to the process that opened it, and have the service take its databases back when that process
  ends.
- **The likely way:** a connection the service watches, from DbPool's own protocol (step 3), which sees the process end
  as the connection closes.

### Owed beside the steps

- **Done, 2026-12-05 07:22Z: the 39 GB of the `compze_dbpool_v4_*` databases** on this machine's PostgreSQL, leftovers of
  the in-process pools from before the service, which nothing used any more: dropped, all 100.

## What changes for whom

- **Compze's tests,** DbPool's only consumer: the new adapter packages and their namespaces in place of
  `Compze.DbPool.<database>`; no `SetLogLevel`. The tooling, which runs a service of its own, takes the new client and service together.
- **No shipped Compze package depends on DbPool,** before or after.
- **The machines:** both services updated at step 3, as it ships, and after, by the standing approval of 2026-12-04.
- **Releases from then on:** a Tessaging or Compze.Sql release needs no DbPool release. A Threading fix that DbPool
  needs ships from Compze first.

## Things decided on the way

- **A callback for Compze's own driver pools,** not a wrapper in the adapter: Compze connects through connection strings
  it derives from the lent one, and keeps pools on them, which must be cleared before each database goes back however a
  container orders its disposal. The plan first said the adapter would clear them as it disposed the pool.
- **The starvation fixture is copied** into DbPool's harness. Whether Compze.Threading.Testing should offer it is a
  question I'll put on a topic of its own if the copy shows it belongs there.
