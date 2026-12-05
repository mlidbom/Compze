# Lending databases with their schemas already set up

Magnus's idea, discussed on topics 390f32052a9b456fbe1ce118d9cb554d and 94cb476c8c564977b7731e33d2280eae, 2026-12-03.
Not yet decided: this records the design as it stood when the discussion ended. Its measurements are the evidence for
whether to build it.

## Why

Creating tables is slow on PostgreSQL, and the tests create every schema anew. Each SQL layer an endpoint registers adds
its CREATE statements to the endpoint's schema list (`PgSqlSchemaContribution`), and `PgSqlSqlLayerSchemaManager` runs the
whole list at the database's first use, while the test waits. When the test returns the database, the DbPool service
drops everything in it.

Measured on threadripper's PostgreSQL, 2026-12-03, from this machine with psql. Ten tables shaped like Tessaging's inbox
(an identity key, two unique constraints, an index, a text column), 20 rounds each, medians:

| step | run 1, ms | run 2, ms |
|---|---|---|
| create the tables | 81 | 165 |
| drop them (`DROP SCHEMA public CASCADE`, the service's reset) | 43 | 78 |
| `TRUNCATE … RESTART IDENTITY` | 99 | 189 |
| `DELETE` from each table, and `setval` of each identity | 2.5 | 4.5 |
| the `CREATE … IF NOT EXISTS` statements again, on the existing tables | – | 8 |

Run 2 was twice as slow throughout, with the same ratios, and threadripper was nearly idle for both; why isn't known.

- **Keeping the tables and emptying them costs about a 35th of creating them.** A test with two endpoints and a tevent
  store creates about 20 tables, an estimate: about 160 ms on its own path, and about 80 ms more for the service.
- **Emptying must use `DELETE`, never `TRUNCATE`.** PostgreSQL gives every truncated table and index new files, which
  makes it slower than creating the tables anew. `ALTER SEQUENCE RESTART` does the same; `setval` doesn't.
- **A database is small:** the pool's PostgreSQL databases on threadripper were 8–15 MB each, its SQL Server databases 16
  MB, a few grown to 208 MB by their logs.
- **Not measured:** what share of a full run's PostgreSQL time the schemas take: counting the tables the service drops
  in one run would tell.

### MySQL and SQL Server, measured 2026-12-04

On threadripper, alone, 16 workers for 30 s, each looping over a database of its own: the reset, a test's schema creation
(15 tables, each behind its `IF NOT EXISTS`), and 5 commits. MySQL with
[ddl_capacity.py](../../../Compze.DbPool.MySql/dev_docs/measuring-a-mysql-test-server/ddl_capacity.py), SQL Server with
[sql-server-ddl-capacity.cs](../../../../dev_docs/Misc-Exploration/sql-server-ddl-capacity.cs); two runs of each:

| Reset | Database uses/s | Disk syncs (MySQL) or log flushes (SQL Server) a use | Server processor time a use | Reset median | Schema creation median |
|---|---|---|---|---|---|
| MySQL: `DROP DATABASE`, `CREATE DATABASE` (the service's) | 5.3, 1.9 | 285, 304 | | 1.22 s, 3.06 s | 1.57 s, 4.50 s |
| MySQL: `DELETE` from every table | 54.7, 37.5 | 11, 12 | | 0.02 s | 0.20 s, 0.22 s |
| MySQL: `DELETE`, then `AUTO_INCREMENT = 1` of each counter | 15.6, 15.2 | 28, 29 | | 0.30 s, 0.27 s | 0.32 s, 0.35 s |
| SQL Server: drop every object (the service's) | 72.8, 67.6 | 52, 53 | 167 ms, 177 ms | 0.086 s, 0.090 s | 0.042 s, 0.044 s |
| SQL Server: `DELETE` from every table | 1,517, 1,433 | 6 | 8 ms, 7 ms | 0.003 s | 0.001 s |
| SQL Server: `DELETE`, then `RESEED` of each identity | 1,535, 1,473 | 7 | 7 ms | 0.003 s | 0.001 s |

- **The premise holds on both.** Emptying does 20 times the database uses a second on SQL Server, at a 24th of the
  processor time, and 7 to 20 times on MySQL, at a 25th of the disk syncs. MySQL's drops vary from run to run with its
  drive; its emptying doesn't.
- **On MySQL, restarting the row counters costs most of the gain:** `ALTER TABLE … AUTO_INCREMENT` is DDL, at 17 more
  syncs a use for the 4 counters, and leaves 3 to 8 times the service's throughput rather than 7 to 20. On SQL Server
  `DBCC CHECKIDENT … RESEED` costs nothing measurable. So on MySQL, leave the counters running unless a specification
  depends on a use numbering its rows from 1: to be found out when the service empties databases (increment 6).
- **Not measured:** the service's emptying from the catalog, which the measurements did from a list of the tables.

### Full test runs before schema lending, measured 2026-12-04

On threadripper, alone, with the DbPool service 0.3.0-alpha, at dbpool-service's 04b283908 (main's ca8395aa4 and the
`TestDatabases` overloads that name a service): `C-Test -All -NoBuild` on `PgSql`, `MySql` and `MsSql` with
`Microsoft:SystemTextJson:AspNetCore`, under `C-Measure-DatabaseServerConnections -CountServerWork`, three times. Then two
`MySql` suites at once, from two checkouts, as two aigents' runs would be, twice. Its durable-writes column came after the
first two runs. Summaries: [schema-lending-measurements-2026-12-04](../schema-lending-measurements-2026-12-04).

| Run | Clock | PostgreSQL processes started | PostgreSQL processor-s | MySQL connections | MySQL processor-s | MySQL fsyncs | SQL Server logins | SQL Server processor-s | SQL Server log flushes | Machine processor-s | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 1 | 723 s | 4,703 | 637 | 3,603 | 378 | | 3,349 | 1,095 | | 5,948 | 1, of the stop class |
| 2 | 751 s | 4,625 | 636 | 3,613 | 373 | | 3,362 | 1,090 | | 5,968 | 1, of the stop class |
| 3 | 708 s | 4,669 | 623 | 3,615 | 385 | 274,161 | 3,366 | 1,092 | 52,142 | 5,602 | none |

PostgreSQL wrote 863 MB of WAL in run 3.

| Two MySQL suites at once | Clock | MySQL connections | Most MySQL clients | MySQL processor-s | MySQL fsyncs | Machine processor-s | Failed |
|---|---:|---:|---:|---:|---:|---:|---|
| 1 | 970 s | 8,537 | 175 | 844 | | 4,849 | 13 in one suite |
| 2 | 950 s | 8,455 | 187 | 874 | 507,603 | 4,808 | 27 in one suite |

- **MySQL is bound by its disk syncs.** One suite, beside the other two servers' suites, made 274,161, about 390 a second.
  Two suites at once made 507,603 in 950 s, about 530 a second: each ran at about half its rate alone, and specifications
  that wait on time failed, all Tessaging's and AccountManagement's, where the runs alone failed one or none.
- **The runs alone agree:** each server's processor time within 3%, the clock within 6%.
- **Not seen:** the second suite's failures in each pair. The script stopped at the first suite's failure before reading
  the second's, so a pair failed more than the table says.
- **The stop class:** `When_stopping_with_an_inbox_command_blocked_on_the_database_server`, fixed on endpoint-stop-latency's
  branch.
- **PostgreSQL's connections:** `pg_stat_database` forgets the sessions of a database dropped during the run, so its count
  went below zero in run 2; the server processes started count each connection, since PostgreSQL serves each in a process
  of its own on Windows.

[Two full suites sharing the MySQL DbPool service](../../../Compze.DbPool.MySql/dev_docs/two-full-suites-sharing-the-mysql-dbpool-service.md)
measured the cost of repeatedly rebuilding schemas on 2026-12-04. Limiting preparations to four eliminated 456 broken-connection
failures from the unlimited run, but 50 cases then exceeded the wait for a ready database. Magnus kept resets unlimited and
reserved the next concurrency decision for the workload that lends databases with their schemas.

### Full test runs with schema lending, measured 2026-12-05

**The suite takes half the time: 390–426 s against 800–814 s.** On threadripper, alone, at schema-lending's 635269ac8,
`C-Test -All -NoBuild` on `PgSql`, `MySql` and `MsSql` with `Microsoft:SystemTextJson:AspNetCore`, under
`C-Measure-DatabaseServerConnections -CountServerWork`, four times, alternating:

- **a1, a2:** the installed service 0.3.4, which predates `ReserveDatabaseWithSchema`: the client creates the tables in
  each database it reserves, and the service drops them on return, as before schema lending.
- **b1, b2:** the branch's service, beside it (`C-Start-DbPoolService -Port 7541 -PoolName schema_lending`): it lends each
  database with its tables, and empties it on return.

Same commit, same 8,854 tests. Summaries: [schema-lending-measurements-2026-12-05](../schema-lending-measurements-2026-12-05).

| Run | Clock | PostgreSQL processes started | PostgreSQL processor-s | PostgreSQL WAL | MySQL connections | MySQL processor-s | MySQL fsyncs | SQL Server logins | SQL Server processor-s | SQL Server log flushes | Machine processor-s | Failed |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| a1 | 814 s | 5,007 | 667 | 943 MB | 3,890 | 429 | 306,523 | 3,592 | 1,071 | 59,739 | 5,993 | 3 |
| b1 | 426 s | 5,938 | 702 | 408 MB | 5,709 | 149 | 79,151 | 3,522 | 219 | 31,005 | 4,421 | none |
| a2 | 800 s | 4,978 | 676 | 883 MB | 4,279 | 465 | 301,598 | 3,611 | 1,098 | 58,062 | 6,091 | none |
| b2 | 390 s | 5,868 | 686 | 297 MB | 5,729 | 153 | 79,018 | 3,520 | 176 | 26,666 | 4,284 | none |

- **SQL Server does a fifth of the work:** 176–219 processor-s against about 1,080, and half the log flushes.
- **MySQL a third:** about 150 processor-s against 430–465, and a quarter of the fsyncs, which bound it before.
- **PostgreSQL about the same processor time,** 686–702 against 667–676, with less than half the WAL: its time goes to
  the process each connection starts, about 5,000–5,900 of them, not to the tables. Lending with schemas starts about 900
  more a run, and MySQL counts about 1,400 more connections: probably the service's own, which read each database's catalog
  after its set-up and at its return, and empty it. Not verified.
- **The whole machine:** about 4,350 processor-s against 6,040, the tests' own included.
- **a1's failures:** three specifications of process locks and endpoint stops, among them
  `an_interrupted_outside_step_recovers_on_its_original_lock_domain_and_a_clean_stop_allows_a_different_domain`, which
  long-operations' 9b5ff8fc0 fixes. None failed in a2, b1 or b2.
- **Not comparable:** the "On DbPool databases" columns of the summaries, which count the databases of the installed
  service's pool alone, so none of the b runs'.
- **Against the runs before schema lending** (708–751 s, at 04b283908): the a runs are about 10% slower, at a later commit
  with more specifications, whose client creates the tables at reservation rather than at each SQL layer's first use.

**Two MySQL suites at once, sharing the branch's service,** as two aigents' runs would, twice, at schema-lending's
925a2068f (main merged in), from two copies of the checkout:

| Two MySQL suites at once | Clock | MySQL connections | Most MySQL clients | MySQL processor-s | MySQL fsyncs | Failed |
|---|---:|---:|---:|---:|---:|---|
| 1, with schema lending | 318 s | 11,875 | 234 | 308 | 135,012 | 2 in one suite |
| 2, with schema lending | 273 s | 11,393 | 177 | 284 | 115,354 | none |
| before schema lending, 1 | 970 s | 8,537 | 175 | 844 | | 13 in one suite |
| before schema lending, 2 | 950 s | 8,455 | 187 | 874 | 507,603 | 27 in one suite |

- **A third of the time, a third of the processor and a quarter of the fsyncs:** the pair now runs faster than one suite
  did alone before.
- **Round 1's failures:** AccountManagement's `PerformanceTest.SingleThreaded_creates_XX_accounts_in_100_milliseconds` and
  one user story, both waiting on time, in the second suite.
- **Summaries:** `after-two-mysql-1` and `-2` in the same folder.

**Setting databases up ahead of demand (increment 6c) is not worth it for now:** the runs that measure the lending as it
is take half the time, and what 6c would save, a set-up on the path of a reservation that finds no database ready with its
schema, is a fraction of that half. A measurement of how long reservations wait would say whether it is worth its
complexity.

## The design

- **The pool hands out finished databases.** In tests, the domain database's registration has a branch of its own when
  the container has a pool (`PooledDatabaseConnectionStrings.RegisterNamedDatabase`). On it, the schema list goes with the
  reservation, and the schema manager does nothing. The service lends a database set up for the hash of the list, and
  keeps databases set up ahead of demand: whenever it lends one, it sets up the next in the background. A miss is then
  only the first sight of a setup, such as after someone changes a schema.
- **The whole schema of a database is known before it is reserved.** Endpoints that share a database each bring their
  own list, from containers of their own, so `EndpointHost.StartAsync` gets a first step: every endpoint hands its
  database's name and schema list to the pool, and only then are the endpoints started. Nothing touches a database
  before `StartAsync`: `RegisterEndpoint` builds each endpoint's container, and getting its list touches no database. The
  pool reserves at the first connection-string request, after that step. Production has no pool, and nothing changes there.
- **The pool never changes a database it has lent.** An endpoint that joins a database reserved earlier, from a host
  started later, brings a schema the reservation didn't declare, so its specification opts out (below). The one such
  specification class now is `Given_two_exactly_once_endpoints_joined_to_one_domain_database`: another host's endpoint
  claims the first neighbor's name, or its id under a new name.
- **On return, a database must have exactly its setup's schema, or the test fails** (Magnus): a test that changed it
  broke the contract of a declared schema. A silent reset instead would leave a test project slower than it could be,
  with no one knowing why. The service refuses the return (`ReturnPool`), naming the tables added, missing or changed,
  and the client's `DbPoolServiceLender.TakeBackEverythingLent`, at the pool's dispose, throws the refusal, as it does
  any refusal today. The service still resets that database to blank, so the pool stays deterministic. The check costs
  nothing extra: filing a database under its setup compares the catalog with the setup anyway.
- **Opting out is reserving without a schema:** the schema manager creates the tables, as in production, and the
  service drops everything on return, as today. The specifications of production's schema creation do that, and so
  does `Given_two_exactly_once_endpoints_joined_to_one_domain_database`.
- **Emptying** is the service's own work, from the catalog: `DELETE` from every table, `setval` for every identity. A
  marker table in the database keeps the hash it is filed under across a restart of the service.
- **Tessaging's tables are named after the endpoint,** such as `Backend_InboxTessages`, and the code declares about 122
  endpoint names, so with the names in them there would be about as many setups. In tests, the table names use a number
  instead: each database's endpoints are numbered in the order they join it, remembered by endpoint id, so an endpoint
  restarted on its database gets its number back. Nearly every endpoint in the tests has a database of its own, so
  nearly all of them share one setup; with the storage-only setup, the shared-database one and a few variants of the
  SQL layers registered, a handful in all. Four specification files name the tables directly and would work their
  names out from the number.
- **SQLite goes without** (Magnus): in memory, creating a table costs microseconds.

## How it is built

- **The pool's root object knows each reservation's members.** `PooledDatabaseConnectionStrings`, the one object in the
  root container that every clone container delegates to, numbers the endpoints of each reservation name as they ask,
  from 1, remembering each by its endpoint id. Its scope is exactly the reservations' scope: hosts that share a root share
  databases and numbers.
- **A domain database drawn from the pool says so in its container.** The pool branch of `RegisterNamedDatabase` registers
  the reservation's name with it. Each Tessaging provider's SQL layer registration, which sees both Compze.Sql.Common and
  Compze.Tessaging, then tells the endpoint builder to number its tables. Compze.Tessaging itself references no SQL.
- **The number is taken as the endpoint is built,** in the order the test registers its endpoints, not as they start, so
  that a composition always yields the same table names, and so the same setups. The endpoint's name is still checked as
  production checks it.
- **Opting out is the root's:** a pool registered to leave schemas to their users neither numbers tables nor, from
  increment 5, takes schemas with reservations. Every specification that opts out builds a root of its own already.
- **A container declares its tables to the pool as its schema manager is created** (increment 5). The schema manager of
  each server engine, registered where the domain database is a `PooledDomainDatabase`, hands the contributed statements
  to the pool, and has none left to run; with the opt-out, the pool hands them all back. An exactly-once endpoint creates
  its schema manager as it is built, right after taking its number (`ExactlyOnceEndpointBuilder`'s
  `TakeItsPlaceInItsDomainDatabaseNow`, through Compze.Tessaging's `EndpointSchemaManager`), rather than in a first step
  of `EndpointHost.StartAsync`: a test builds all its endpoints before it starts any, so every declaration comes before
  the reservation, and the host needs no change. A container that is no endpoint declares before its first connection,
  since its SQL layers take the schema manager before they connect.
- **The pool keeps each reservation's schema** (`DbPool.Reservation.Schema`, a `DatabaseSchema`): each statement once, in
  the order first declared, so the tables that every endpoint's SQL layers share are created once. A declaration that
  adds statements once a call prepares the database fails loud, naming the opt-out; one that adds none, such as an
  endpoint built again with its number, passes.
- **The DbPool service sets the database up** (increment 6a). A reservation with a schema is a tommand of its own,
  `ReserveDatabaseWithSchema`, which carries the schema; the service knows it by its hash (`Schema`), and each database
  it lends keeps the schema it was set up with (`PoolDatabase.SetUpWith`). It lends a ready database set up with the same
  schema, else sets an empty one up, else creates one, while it may, else empties one set up otherwise and sets it up.
- **Clients and services of different versions work together.** Each end refuses a tommand or an answer with a member it
  doesn't know (Compze's serializer keeps no value it would lose), so the schema can't ride on `ReserveDatabase`: a
  service of 0.3.3 refused every reservation of a client that added it, and a client of 0.5.0 would refuse an answer
  with a member added. A service of 0.3.5 or older doesn't advertise `ReserveDatabaseWithSchema`, so the client's router
  throws `NoHandlerForTypermediaTypeException` at once, and the client reserves with `ReserveDatabase` and sets the
  database up itself, through the engine's own schema manager. A client of 0.5.0 or older reserves with `ReserveDatabase`
  from any service, as before.
- **A returned database keeps its tables** (increment 6b). Right after a set-up, the service reads the database's catalog
  (`DatabaseCatalog`: its objects, columns, indexes and constraints), and keeps it with the database (`DatabaseSetUp`):
  SQL Server names an unnamed constraint differently in each database. When the database is returned, the service reads
  the catalog again. If it is the same, it deletes every row, in the order the foreign keys need, and restarts the
  sequences and identities on PostgreSQL and SQL Server (`ServedSqlInstance.EmptyAsync`). If not, it logs the changes and
  resets the database to no tables, as before. MySQL's counters go on from where they were: restarting them is DDL,
  which costs most of what emptying saves.
- **A return with changed tables is refused** (increment 6d). The return's answer waits for the check of each database set
  up with tables (`PoolDatabaseState.BeingChecked`): the service compares its catalog with the one after its set-up, then
  empties it, or resets it and refuses the return, naming the reservation, the database and the changes. The check costs
  the pool's disposal one read of each such database's catalog; the emptying stays in the background.

## Required with it

- **Specifications of production's schema creation, on their own** (Magnus: "If we do this we need separate tests that
  test the real schema setup"). With the pool setting up every schema, nothing else runs `PgSqlSqlLayerSchemaManager` and
  its counterparts, nor several endpoints creating their schemas at once.
- **Specifications that keep production's table names:** with numbers in the tests, only they cover the endpoint name in
  identifiers, such as the length cap.

Both are written, in [ProductionSchemaCreation](../../../../test/Compze.Tests.Integration/ProductionSchemaCreation/README.md),
which also names those elsewhere that are to opt out.

## Open

- **Numbering in production too:** an endpoint can't be renamed today, since its name keys its tables, and the endpoint
  catalog stops a renamed endpoint at startup. Numbering by the endpoint's id would allow renames, and tests and production
  would name tables alike; someone reading the database would need the endpoint catalog to tell which endpoint `E1` is.
  It changes what Compze does, so it is Magnus's to decide.
