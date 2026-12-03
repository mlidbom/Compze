# One DbPool service for the LAN

One process hosts a **Tessaging endpoint over TCP** for up to one PostgreSQL, one MySQL and one SQL Server
instance. For each instance, the service takes an exclusive lock, keeps the reservations in memory, and replies with
a connection string. Tests connect directly to SQL. Both SQLite providers stay local.

Built on the branch `dbpool-service`: `src/Compze.DbPool.Service` (the service, a .NET tool),
`src/Compze.DbPool.ServiceClient` (how the server providers reach it), `test/Compze.DbPool.Service.InternalSpecifications`.

## Decisions taken while building it

- **One path** (Magnus, 2026-12-03, topic `6638fae0c92d4ae3ace52bccd49213d2`): the PostgreSQL, MySQL and SQL Server
  providers always reserve through a service; the machine-wide state serves SQLite alone. Nothing starts a service
  automatically, "no more than we would automagically go starting a sql server". CI and developers start one, as they
  start their SQL servers: `C-Start-DbPoolService`, or the CI step in `.github/actions/build-and-test`.
- **A consumer may run the service as a child process of its own** (2026-12-03, compze-owner-rep forwarding
  tooling-with-magnus: Magnus decided the tooling relies on no machine-level settings, so it installs no service, and starts
  one over the PostgreSQL server it runs itself). `run --configuration <file> --address-file <file> --stop-when-stdin-closes`,
  with `RegistryServerPort` 0: the service writes the value of `COMPOSABLE_DBPOOL_SERVICE` to the file once it runs, and
  stops when its input ends, as when its parent ends. A loopback `ListenOn` keeps its registry server on that address alone.
  This isn't starting a service automatically: the consumer starts its own, as it starts its own SQL server. The steps are
  in the service's README.
- **System.Text.Json** on the wire (Magnus, same topic).
- **Where the service is:** `COMPOSABLE_DBPOOL_SERVICE=<machine>:<port>`, or this machine at port 7531 when unset. The
  service runs the across-machines registry server itself, at that port on every address, and its endpoint announces
  itself there; a client finds the endpoint again after a restart.
- **One service per SQL instance** (Magnus, 2026-12-03, topic `1006bfe5d9944310ad577977cd0d441e`): a configuration file
  can't name a pool, so every service a consumer starts lends the one pool, `compze_dbpool`, whose name prefixes its
  databases' and names its lock. A second service on an instance tries for the lock for 10 seconds, the time a killed
  service's server may take to notice it, then refuses to start, naming the owner's machine and process. Only the
  service's specifications, through internals, start services of pools of their own, beside the one that owns the
  instances: in process, or as a child process through Compze.Tests.DbPoolService.ChildProcess.Internals.
- **Reservations in memory, no table on the server** (Magnus, 2026-12-03, topic `b0b85d390b3b44efa7696f850df98e8d`):
  "I don't think we need to try to guarentee anything across restarts of the service." This replaced a reservation table
  written before each answer.
- **A restarted service reuses the databases it finds** (Magnus, 2026-12-03, same topic, "Yes please"). On taking the
  lock, at start or after losing it, the service resets each database of its pool it finds and lends it again, even one a
  test still holds. It names its databases with the pool name and an id, `compze_dbpool_000001`, and creates new ones with
  ids after those it found. Retiring what it found instead, and creating every database anew, cost about 100 creates and
  drops for each engine after each restart, and a full-suite failure: see the measurements.
- **No request ids:** a pool holds one database per reservation name, so a retried reservation gets the same database.
  Returning a pool the service no longer knows answers as a return did.
- **Held past its reservation:** the pool measures it by its own clock and throws on disposal, as before; the service
  retires the database by its own.
- **A pool waits at most 30 seconds at the service** for a database (`HowLongAPoolWaits`), where it waited 45 on its own
  machine: the service handles each tommand as a unit of work, whose transaction aborts after 45 seconds, and a tommand
  that waited that long had no time left to be answered. The configuration refuses more than 35.
- **Resets run asynchronously, all at once** (Magnus: "Why limit it to that?" and "Why synchronous SQL?"), and drops
  two at a time: nothing waits for a drop, and PostgreSQL's `DROP DATABASE` waits for a checkpoint of the whole cluster.
- **The service's own connections are unpooled,** so it leaves no connection open to a database it reset.

## Ownership and database state

| PostgreSQL | MySQL | SQL Server |
| --- | --- | --- |
| `pg_try_advisory_lock` in `postgres` | `GET_LOCK` | `sp_getapplock` in `master`, `Session` owned |

```text
Ready → Reserved → NeedsReset → Preparing → Ready
Preparing (creating) → Reserved, for the reservation that waited for it
Reserved  → Retired    on expiry
Preparing → Retired    on a failed reset or creation
Retired   → dropped, and forgotten, once nothing is connected to it
```

On taking the lock the service records as needing a reset every database named as the pool's that it finds.

## Measured against the in-process pool, 2026-12-03

On threadripper, alone, its own three servers, the combinations `PgSql`, `MySql` and `MsSql` with Microsoft DI,
System.Text.Json and AspNetCore; the service on the Tessaging transport. `test/Compze.Tests.DbPoolLendingTimes` times
the reservations, each followed by a write to its database; the same commit on main measures the in-process pool.
Four builds of the service: a reservation table and synchronous resets, at most four at once (**table, 4 resets**);
the table and asynchronous resets with no limit (**table, async**); reservations in memory (**memory**).

- **Median, in ms:** a new pool's first reservation; a pool's later reservations, the pool holding up to 31 databases;
  16 pools at once, each reserving three databases and returning them, with how many reservations a second, and a
  return.

  | | first | later | 16 at once | a second | returning 3 |
  |---|---|---|---|---|---|
  | **PostgreSQL**, in-process | 151 | 142 | 247 | 33 | 7.0 |
  | table, 4 resets | 4.3 | 2.4 | 482 | 27 | 5.4 |
  | table, async | 4.4 | 2.6 | 2.9 | 64 | 6.1 |
  | memory | 2.0 | 331 | 1.3 | 55 | 1.8 |
  | **MySQL**, in-process | 27 | 169 | 90 | 79 | 6.7 |
  | table, 4 resets | 13 | 5.0 | 360 | 38 | 69 |
  | table, async | 12 | 5.0 | 109 | 38 | 346 |
  | memory | 1.7 | 20 | 1.1 | 87 | 2.3 |
  | **SQL Server**, in-process | 22 | 63 | 73 | 139 | 26 |
  | table, 4 resets | 6.3 | 2.5 | 156 | 94 | 23 |
  | table, async | 4.0 | 2.4 | 47 | 168 | 58 |
  | memory | 1.7 | 331 | 2.2 | 410 | 4.2 |

- **Full suite** (`C-Test -All`, without the service's own specifications): in-process 537.7 s and 572.9 s, so runs vary
  by about 6%. Table, 4 resets: 508.5 s; an earlier build on an empty pool, which created every database during the run,
  629.7 s. Table, async: 569.2 s. Memory: 587.4 s.
- **Memory's later reservations measure creating a database.** That service had taken its lock four minutes before,
  and retired every database earlier runs had left, so each of the pool's 31 databases was created for it: about 330 ms
  on PostgreSQL and SQL Server, 20 ms on MySQL. The table's builds lent the databases earlier runs had left.
- **Memory's full suite had two failures.** One followed from such a restart: a PostgreSQL drop timed out after 180 s in
  `When_an_endpoint_releases_its_server_database`, while the service created a new pool's databases and dropped the old
  ones, each drop waiting for a checkpoint of the whole server. The other, a Tessaging specification on SQL Server,
  `When_stopping_with_an_inbox_command_blocked_on_the_database_server`, timed out stopping an endpoint, cause unknown.
  This build retired the databases a restarted service found; the next resets and reuses them.
- **MySQL's returns under the flood** took 346 ms with the table and asynchronous resets, and 2.3 ms in memory. That fits
  the guess that the table's commits waited behind the resets' DDL, which syncs InnoDB to disk hundreds of times.
- **Reusing what a restarted service finds** (`4af63fd0`, alone): after a restart, the median reservation was 1.2 to 2.4 ms
  on every engine, in every measurement but the process's first, as before the restart; a pool's later ones 1.6, 1.3 and 1.2 ms on
  PostgreSQL, MySQL and SQL Server, where retiring what it found had made each one a creation. Under the flood after the
  restart: 64, 64 and 446 reservations a second.
- **What bounds the flood is the test's own write,** now timed: opening a connection to the reserved database and creating
  a table took a median of 248 ms on PostgreSQL, 173 ms on MySQL and 25 ms on SQL Server, with 16 pools writing and the
  service resetting at once, against 1.2 to 2.0 ms for the reservation.
- **An earlier run of reuse** (`d0f8a4fc`) passed the full suite, in 681.2 s, but shared threadripper's servers with
  another branch's tests, having been started without `-Alone`: its times compare with nothing above.
- **PostgreSQL's checkpoints** on threadripper synced 30,000 to 156,000 files and took 2 to 14 minutes while test suites
  ran, by its own log of 2026-12-03, and each `DROP DATABASE` waits one out: three of the service's specifications timed
  out on drops so, and now wait up to 10 minutes. The tooling's gate measures a cluster of its own with fsync off for
  the same cost (topic `824a7f92037a46cf8b20312667659b26`).
- **The in-process pool on threadripper's SQL Server** lists databases the server no longer has: each such reservation
  takes 10 s before it creates the database again.

## Measured again on Tessaging's synchronous calls, 2026-12-03 evening

The same measurements, each run alone on threadripper: main at `2176cd47`, which released Tessaging 0.21.2-alpha, with
the lending program added (**in-process**); the branch at `8a7bc26e`, the prepared release, the service having run the
DbPool's tests just before (**service**).

| median, ms | first | later | 16 at once | a second | returning 3 | the test's write, 16 at once |
|---|---|---|---|---|---|---|
| **PostgreSQL**, in-process | 146 | 147 | 126 | 61 | 7.2 | 114 |
| service | 1.8 | 1.0 | 1.2 | 66 | 1.7 | 241 |
| **MySQL**, in-process | 56 | 348 | 276 | 30 | 5.0 | 218 |
| service | 1.8 | 1.1 | 1.1 | 86 | 2.2 | 142 |
| **SQL Server**, in-process | 114 | 111 | 78 | 154 | 29 | 2.1 |
| service | 1.5 | 1.1 | 2.1 | 470 | 4.8 | 23 |

- **Full suite** (`C-Test -All` on the three engines, without the service's own specifications): in-process 672.4 s, all
  passed; service 494.7 s, 26% less, with one failure: Compze.Tessaging.InternalSpecifications'
  `When_forced_stop_races_an_inbox_failure`, on MySQL, whose endpoint was "still retracting its address, 00:00:05 after
  forced stop" while threadripper's processors were 70-90% idle. Retracting an address updates the same-machine registry,
  which the DbPool doesn't touch. The earlier memory build's full suite also had an endpoint that timed out stopping; main's
  runs had none.
- **A reservation now costs about a millisecond on every engine;** under the flood, what bounds the rate is the test's own
  write, the connection it opens and the table it creates.
- The release's own check, `C-Test -All` on SQLite at the same commit, passed: 7,830 tests in 210.5 s.

## Still to do

- **Connecting still needs thread-pool threads.** Tessaging 0.21.2-alpha made a synchronous post need none, and with it
  CI's stall of about 100 s went (CI runs 47126555068, 47141539199). But `TypermediaClient` connects only asynchronously,
  and a process's first reservation, and its first after the service restarts, waits on that connect: on a starved pool it
  would still stall. `DbPoolServiceConnection.TheServicesEndpoint` has a `review:` at the wait.
- **After the release, reinstall threadripper's service from nuget.org.** Magnus said yes to one shared service on
  2026-12-03, on topic `b0b85d390b3b44efa7696f850df98e8d`: "I agree one service only. The memory caching is what makes it
  both blazing fast and reliable." It runs there since then as the Windows service `Compze.DbPool.Service`, installed as a
  global tool from the prepared build, configured in `C:\ProgramData\Compze.DbPool.Service\configuration.json`, with a
  firewall rule for its program. `C-Set-TestDatabaseServers -Computer threadripper` points this machine's tests at it.
- **Consumers of the server providers need a service once they upgrade.** ClaudeTooling's specifications use
  `Compze.DbPool.PostgreSql` 0.5.2-alpha against the hub's own PostgreSQL, which they point it at with
  `COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING`. The providers no longer read that variable: the tooling will
  start a service of its own over that server, as a child process of its run, as the service's README says. Without a
  service, each reservation waits 30 s, then throws saying how to start one.
- Reclaiming the legacy `Compze_DbPool_v1`–`v4` databases once nothing uses them.
- Removing what the trial runs left on threadripper's servers: the databases of the pools `compze_dbpool_branch_trial`,
  `compze_dbpool_branch_trial_2` and `compze_dbpool_measure`, and the reservation tables they had before the table went.
  The service doesn't take in those named with a stamp, as `compze_dbpool_measure_261203115810_000051`, which it named
  them with before it reused what it found.

**Later work** includes MSI/WinGet, Linux packaging and explicit renewal. Authenticated, encrypted transport
is **required before use outside the trusted LAN** because replies carry SQL credentials. Persistent
named sandboxes and multiple instances per engine are deferred.
