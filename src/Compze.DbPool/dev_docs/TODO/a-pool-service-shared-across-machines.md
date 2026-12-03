# One DbPool service for the LAN

One process hosts a **Tessaging endpoint over TCP** for up to one PostgreSQL, one MySQL and one SQL Server
instance. For each instance, the service takes an exclusive lock, keeps the reservations in memory, and replies with
a connection string. Tests connect directly to SQL. Both SQLite providers stay local.

Built on the branch `dbpool-service`: `src/Compze.DbPool.Service` (the service, a .NET tool),
`src/Compze.DbPool.ServiceClient` (how the server providers reach it), `test/Compze.DbPool.Service.Specifications`.

## Decisions taken while building it

- **One path** (Magnus, 2026-12-03, topic `6638fae0c92d4ae3ace52bccd49213d2`): the PostgreSQL, MySQL and SQL Server
  providers always reserve through a service; the machine-wide state serves SQLite alone. Nothing starts a service
  automatically, "no more than we would automagically go starting a sql server". CI and developers start one, as they
  start their SQL servers: `C-Start-DbPoolService`, or the CI step in `.github/actions/build-and-test`.
- **System.Text.Json** on the wire (Magnus, same topic).
- **Where the service is:** `COMPOSABLE_DBPOOL_SERVICE=<machine>:<port>`, or this machine at port 7531 when unset. The
  service runs the across-machines registry server itself, at that port on every address, and its endpoint announces
  itself there; a client finds the endpoint again after a restart.
- **Pool name** (`compze_dbpool` by default): the databases' name prefix, and the lock's name. Specifications run
  services of their own under unique names.
- **Reservations in memory, no table on the server** (Magnus, 2026-12-03, topic `b0b85d390b3b44efa7696f850df98e8d`):
  "I don't think we need to try to guarentee anything across restarts of the service." On taking the lock, at start or
  after losing it, the service retires every database of its pool it finds, and drops each once nothing is connected to
  it: a test holding one keeps it undisturbed. It names the databases it creates with the pool name, a stamp of when it
  took the lock, and an id: `compze_dbpool_261203142005_000001`, so no restart lends a name again. "It is Rare(TM) in
  production. It does not have to be fast". This replaced a reservation table written before each answer.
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

On taking the lock the service records as retired every database named as the pool's that it finds.

## Measured against the in-process pool, 2026-12-03

On threadripper, alone, its own three servers, the combinations `PgSql`, `MySql` and `MsSql` with Microsoft DI,
System.Text.Json and AspNetCore; the service on the Tessaging transport, its pool's databases already created.
`test/Compze.Tests.DbPoolLendingTimes` times the reservations; the same commit on main measures the in-process pool.

- **Full suite** (`C-Test -All`, without the service's own specifications): in-process 537.7 s and 572.9 s; service
  508.5 s. On an empty pool, which creates every database during the run, 629.7 s.
- **Median reservation in ms, in-process → service:**

  | | PostgreSQL | MySQL | SQL Server |
  |---|---|---|---|
  | a new pool's first | 151 → 4.3 | 27 → 13 | 22 → 6.3 |
  | a pool's later ones | 142 → 2.4 | 169 → 5.0 | 63 → 2.5 |
  | 16 pools at once, each writing to its database | 247 → 482 | 90 → 360 | 73 → 156 |
  | the same, reservations a second | 33 → 27 | 79 → 38 | 139 → 94 |

- **The flood was slower** while the service reset at most four databases at once on each instance, with synchronous SQL.
  With asynchronous resets and no limit (Magnus: "Why limit it to that?"), the flood, median ms and reservations a second,
  in-process → service: PostgreSQL 247 · 33 → 2.9 · 64, MySQL 90 · 79 → 109 · 38, SQL Server 73 · 139 → 47 · 168; the full
  suite 569.2 s. On MySQL a return of three databases took 345 ms (median), likely the reservation table's commits waiting
  behind the resets' DDL, which syncs InnoDB to disk hundreds of times; not verified.
- **The in-process pool on threadripper's SQL Server** lists databases the server no longer has: each such reservation
  takes 10 s before it creates the database again.

## Still to do

- **The release waits for Tessaging's synchronous calls to need no thread-pool thread** (topic
  `274330df508746019883f3673acaf4b2`). A reservation is a synchronous Tessaging post, and Compze's synchronous SQL code asks
  for the connection string. On a starved thread pool the post's reply waits for a free thread: in CI the test that starts
  more synchronous units of work than the pool has threads, and the endpoint tests beside it, stall about 100 s. Magnus
  (2026-12-03, topic `0eb97dcc958c45f2b36cfe132ff98b11`) keeps Tessaging: "If tessaging has performance issues we fix them.
  Dogfooding for the win." An asynchronous `ConnectionStringFor`, for asynchronous callers, comes with it.

- The comparison of reservation latency and full-suite time on threadripper, and Magnus's yes for installing the service
  there and switching `C-Set-TestDatabaseServers` to set `COMPOSABLE_DBPOOL_SERVICE`. `test/Compze.Tests.DbPoolLendingTimes`
  measures the lending; the same commit on main measures the in-process pool.
- Reclaiming the legacy `Compze_DbPool_v1`–`v4` databases once nothing uses them.
- Removing what the trial runs left on threadripper's servers: the databases of the pools `compze_dbpool_branch_trial`,
  `compze_dbpool_branch_trial_2` and `compze_dbpool_measure`, and the reservation tables they had before the table went.

**Later work** includes MSI/WinGet, Linux packaging and explicit renewal. Authenticated, encrypted transport
is **required before use outside the trusted LAN** because replies carry SQL credentials. Persistent
named sandboxes and multiple instances per engine are deferred.
