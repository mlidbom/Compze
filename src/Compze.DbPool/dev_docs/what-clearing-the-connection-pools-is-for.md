# What DbPool's clearing of connection pools is for, and what it costs

Measured 2026-12-03 on threadripper, on the in-process DbPool of main `01a7b4784`, before the DbPool service. Branch
`dbpool-without-clearing-pools`; topic b3e212d79d1f48058cd44c9623f85b58.

**Done on main on 2026-12-04, branch `dbpool-service`:** (d), as the DbPool service's clients have it. A pool returning its
databases clears nothing, a container's disposal clears only an application's own database (`ServerDatabaseOrigin`), and the
connection strings the service lends prune idle connections after 10 s on PostgreSQL and MySQL. The resets, and the clearings
before and after one, are the service's now, on its own connections.

**Of the four clearings, one is needed as it is, one is needed only for an application's own databases, and two can go.**
Without the two, and with idle connections pruned after 10 s instead of one kept in every pool for good, a full Compze run
on the three servers started 28% fewer PostgreSQL sessions, 38% fewer MySQL connections and 61% fewer SQL Server logins,
broke nothing but the specification that pins the clearing on return, and had more connections open at its peak: 99
instead of 55 on PostgreSQL, 101 instead of 61 on MySQL, 216 instead of 51 on SQL Server.

| Clearing | Verdict | Why |
|---|---|---|
| Before a reset (`ResetDatabase` begins by clearing the reserving process's pools) | Remove | Its reason went when the resets stopped dropping databases a server won't drop with sessions in them. Today it changes nothing: the clearing on return has already emptied the pools. |
| After a failed reset (the `catch` in `ResetDatabase`) | Keep, on SQL Server | SqlClient replays a failed login for 5 s to a minute: without the clearing, every SQL Server test failed in CI on 2026-02-28. |
| On return (`IDbPoolSqlLayer.Dispose`; on main, `DbPoolServiceLender.TakeBackEverythingLent`) | Remove, with idle connections pruned instead | It is the clearing that throws away the connections a process would reuse. Its leak is better bounded by pruning: `MinPoolSize = 1` was the leak. |
| On a container's disposal (`DatabaseServerConnectionPool.Dispose`) | Keep for an application's own databases, not for lent ones | It lets an application drop its own database once it has disposed what used it: removing it breaks `When_an_endpoint_releases_its_server_database` on all three servers. For a database the DbPool lent, the pool decides. |

## Why each clearing is there

From git history, commit messages and the code. Nothing written gives a reason that still holds for the clearing before a
reset.

- **Before a reset.** In 2016–2020 the pools reset a database by dropping and recreating it, and SQL Server and
  PostgreSQL refuse to drop a database with sessions in it, so the pool was cleared first (`f187a88d7`, `574a42548`,
  `47c1d5eba`). PostgreSQL's reset stopped dropping its database on 2020-07-08, dropping its schemas instead
  (`b63ceeda5`); SQL Server's had dropped objects since 2017 (`8db61fcc0`); MySQL still drops the database, which MySQL
  allows with idle sessions in it. The clearing stayed. On 2026-02-28, chasing SQL Server failures in CI, Magnus took it
  out of SQL Server's reset and put it back "as a test" ("Does this makes things more or less stable. Added as a test.",
  `e9b7ac9f3`), kept it as "Clear stale connections before DDL" (`f5c999a5f`), and copied it to PostgreSQL
  (`4936d7087`). No failure or measurement is recorded for it.
- **After a failed reset.** The same morning's verified cause (`af4d06837`: without it, "all MsSql CI build tests on
  github fail"): "The connection pool has cached the belief that this database does not exist." That is SqlClient's pool
  blocking period, documented by Microsoft: after a failed login, a pool fails every open for 5 s, then up to a minute,
  with the same exception. On a fresh server the reset fails because the database doesn't exist yet,
  `EnsureDatabaseExistsAndIsEmpty` creates it, and the test's first open then fails with the cached error unless the pool
  is cleared. PostgreSQL got the same code by analogy; Npgsql has no such blocking period, as far as I know.
- **On return.** 2026-12-02 (`406cf1ad7`, topic 899cd7d73aa24d15b137d04a10a60528): with `MinPoolSize = 1` each process kept
  a connection to every database it had borrowed, and two overlapping Cloyd runs reached PostgreSQL's 400.
- **On a container's disposal.** 2026-12-02 (`e5ebe14dd`), with its specification `When_an_endpoint_releases_its_server_database`
  (`2423f2e77`): an application that disposes an endpoint can drop and recreate its database. Its commit message says
  what, not why; experiment (b) below shows why.
- **The settings behind the leak.** `MinPoolSize = 1` (PostgreSQL) and `MinimumPoolSize = 1` (MySQL) date from
  2024-11-19 12:05 (`acba2802e`, "Improve connection string typing a bit"). Forty minutes earlier `e0ec4a9ec` ("Hopefully
  improve the situation with the number of connections in the pools") had set a minimum of 0; the typed rewrite made it 1
  with no word why, perhaps from Oracle's pool, then still in the code. MySQL's `ConnectionLifeTime = 10` is from the same
  two commits: it is a connection's whole age, not its idle time, so MySqlConnector closes any connection older than
  10 s as it is returned, however busy.
- **The DbPool lends the most recently used free database** (`DbPoolState.UnReserved`, `abab0bea6`, 2020-07-19) "by using
  data in the servers cache, the disk cache etc and by minimizing the number of connection pools". The clearings take
  the connection pool out of that.

## What a reset does to a warm connection

Probed directly against threadripper's three servers, each on a database of its own,
[what-a-dbpool-reset-does-to-a-warm-connection.cs](../../../dev_docs/Misc-Exploration/what-a-dbpool-reset-does-to-a-warm-connection.cs):

- **SQL Server:** the reset's `ALTER DATABASE … SET READ_COMMITTED_SNAPSHOT ON` doesn't wait for an idle session in the
  database when the option is already on, as it is for every pool database (created so). Setting it to the other value
  would wait until the session is gone. The warm session works after the reset.
- **PostgreSQL:** the reset drops every schema on a warm connection, and the warm connection works after it. A statement
  Npgsql prepared before the reset survives it; if the table it reads is recreated with other columns, its first
  execution fails with `0A000: cached plan must not change result type`, and Npgsql prepares it again for the next.
  Nothing in Compze's suite hit that.
- **MySQL:** the reset's `DROP DATABASE` and `CREATE DATABASE` on the master connection don't wait for an idle session in
  the database, and the session works in the new database afterwards.
- **The drivers reset a pooled session's state** as they hand it out again: Npgsql, MySqlConnector's
  `COM_RESET_CONNECTION`, SqlClient's `sp_reset_connection`.

## The experiments

Each a commit of its own, cumulative:

- **(a)** `cb95d607a`: no clearing before a reset. The clearing after a failed reset stays.
- **(b)** `01f2479c5`, `3cc154942`: (a), and no clearing on return, by DbPool or by a container's disposal.
- **(c)** `dbba49e64`: (b), with idle connections pruned instead of one kept for good: PostgreSQL `MinPoolSize = 0`,
  keeping its `ConnectionIdleLifetime = 10`; MySQL `MinimumPoolSize = 0` and `ConnectionIdleTimeout = 10` in place of
  `ConnectionLifeTime = 10`. SqlClient 6.1 prunes idle connections after 4 to 8 minutes and offers no setting for it.
- **(d)** `74d09dfcb`: (c), with the clearing on a container's disposal back for an application's own database, and not
  for a database a test database pool lends: `ServerDatabaseOrigin`.

Each ran `C-Test -All` on `PgSql`, `MySql` and `MsSql` with `Microsoft:SystemTextJson:AspNetCore`, built beforehand, on
threadripper with the machine to itself, under `C-Measure-DatabaseServerConnections -CountServerWork`. The baseline ran
twice, as a control. Its servers were local, and SQL Server's logins were Windows logins, threadripper setting no
connection string. Summaries: [pool-clearing-measurements-2026-12-03](pool-clearing-measurements-2026-12-03).

| Run | Breaks | PostgreSQL sessions | MySQL connections | SQL Server logins | Peak PostgreSQL / MySQL / SQL Server | PostgreSQL processor-s | MySQL processor-s | SQL Server processor-s |
|---|---|---:|---:|---:|---|---:|---:|---:|
| Baseline | nothing | 2,832 | 2,930 | 2,879 | 44 / 56 / 55 | 556, with 3,175 processes of the server's own | 310 | 297 |
| Baseline, again | the two unsteady ones below | 2,803 | 2,960 | 2,883 | 55 / 61 / 51 | 316 in client backends | 312 | 294 |
| (a) | an unsteady one below | 2,805 | 2,974 | 2,883 | 39 / 53 / 41 | 545, with 2,039 processes of the server's own | 296 | 278 |
| (b) | the pinning spec; the drop of an application's database, all three servers | 1,474 | 2,139 | 1,072 | 123 / 195 / 203 | 283, all processes | 310 | 288 |
| (c) | as (b) | 1,929 | 1,793 | 1,077 | 78 / 82 / 209 | 318, all processes | 297 | 281 |
| (d) | the pinning spec | 2,010 | 1,826 | 1,112 | 99 / 101 / 216 | 272 in client backends | 296 | 287 |

- **What breaks:**
  - **The pinning spec,** `After_a_pool_returns_a_server_database`, on all three servers in (b), (c) and (d): it
    specifies the clearing on return, and would be replaced by a specification of pruning.
  - **The drop of an application's own database,** `When_an_endpoint_releases_its_server_database`, on all three in (b)
    and (c): "database … is being accessed by other users" on PostgreSQL, "Cannot drop database … because it is currently
    in use" on SQL Server, and MySQL still listing the connections after 5 s. (d) fixes it.
  - **Unsteady on threadripper whatever the code,** and not counted against a variant: the same specification on
    PostgreSQL timed out in baseline-again, (a) and (d), as in both runs of 2026-12-02: its `DROP DATABASE` waits for a
    checkpoint of the whole cluster, and PostgreSQL's log shows checkpoints syncing 52,000 to 156,000 files and taking up
    to 9.5 minutes, past its 180 s. And `When_a_best_effort_handler_is_waiting_for_its_token` failed once on PostgreSQL
    in baseline-again: "Endpoint 'Receiver' is still retracting its address, 00:00:05 after forced stop".
- **Connections:** the counts are the servers' own counters, `pg_stat_database.sessions`, MySQL's `Connections` and SQL
  Server's logins, which miss none however short. The two baselines differ by 1%: a single run of a variant tells.
- **Peaks** are sampled every second; their medians in the samples tell more than their maxima: PostgreSQL 9 → 20, MySQL
  26 → 44, SQL Server 9 → 126 from the baseline to (d).
- **PostgreSQL's processor time:** on Windows every session is a process, and in (d) its client backends used 43 s less
  than the second baseline's, 14%, for 794 fewer sessions: about 55 ms each, near the 42 to 52 ms tooling measured a
  bare backend's own process to cost on threadripper with `lc_messages = 'C'`. The first two runs also counted 3,175 and 2,039 processes of the server's own
  that ended by 10:25 UTC and didn't recur in any later run, the baseline's second included: probably autovacuum workers
  going through the server's 407 databases, but not classified then. Only the later runs split PostgreSQL's
  time by kind of process, so the comparison is between the second baseline and (d).
- **MySQL and SQL Server's processor time doesn't move:** they serve a connection on a thread, and 1,100 to 1,800
  fewer connections cost them nothing measurable. On SQL Server that holds for Windows logins; on SQL Server 2025, which
  threadripper runs, a SQL password login hashes the password with PBKDF2, 100,000 iterations of SHA-512, and Microsoft
  documents its processor cost as most noticeable without connection pooling. Not measured here.
- **The whole machine's processor time** varied from 3,724 to 4,579 processor-s between runs, with no order by variant:
  the test processes' work drowns the servers' differences in a Compze run.

## What DbPool should do, and what it costs

- **Remove the clearing before a reset,** on all three servers. Costs nothing.
- **Keep the clearing after a failed reset on SQL Server.** On PostgreSQL and MySQL it runs only on that path and costs
  nothing either; removing it there is tidiness, not a saving.
- **Stop clearing on return, and on a container's disposal for a database a test database pool lent; prune idle
  connections instead:** (d). On main that means `DbPoolServiceLender.TakeBackEverythingLent`, the
  `DatabaseServerConnectionPool` of a lent database, and the connection strings the DbPool service lends, which still
  carry `MinPoolSize = 1`, and MySQL's `ConnectionLifeTime = 10`.
  - **Saves:** about a third of PostgreSQL's sessions, more where processes reuse a database more often: in the tooling's hub suite, tooling's
    stand-in of the same, which also took process locks' sessions from a pool, cut the sessions by 71%; MySQL's and SQL Server's connections; and on SQL
    Server 2025, a SQL password login for each.
  - **Costs:** nearly twice the connections open at a run's peak on PostgreSQL and MySQL, and four times on SQL Server,
    whose driver keeps idle connections for minutes. One Compze run stays far under 400, but two Cloyd runs at once,
    238 each with tooling's stand-in, would not fit PostgreSQL's 400; the tooling's full runs now take turns. A test may
    get a session an earlier test of the same process used on the same database, after the driver reset its state.
    `After_a_pool_returns_a_server_database` gives way to a specification that idle connections close within the pruning
    time.
  - **Work:** about ten files in Compze.Sql.Common, the three Compze.Sql packages and the DbPool server packages or the
    service, with their documentation, which says the DbPool clears pools before a reset (`CompzePgSqlConnectionString`,
    `CompzeMySqlConnectionString`).
- **Not done here:** keeping a process on the database it last used, which would raise the reuse further; taking process
  locks' sessions from a pool, which tooling's stand-in did and which is the largest share of PostgreSQL's sessions in the
  tooling's suites; and the DbPool service's own resets, which open an unpooled connection each
  (`ServedSqlInstance.NewUnpooledConnection`), so a login each.

## Repeating it

`C-Measure-DatabaseServerConnections -CountServerWork -Command "C-Test -All -NoBuild -Combinations 'PgSql:…','MySql:…','MsSql:…'"`
on threadripper, through `~/.claude/src/run-on-threadripper.ps1 -Alone`, with each variant checked out and built first.
`-CountServerWork` adds what the summaries above hold: the servers' counters of connections started, the peaks, the
processor time of the servers' processes read every few milliseconds from Windows' list of session 0's processes, and,
for PostgreSQL, each process's kind from `pg_stat_activity`.
