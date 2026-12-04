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
- **Not measured:** MySQL, where every table is a file of its own as well, and SQL Server. Nor what share of a full run's
  PostgreSQL time the schemas take: counting the tables the service drops in one run would tell.

[Two full suites sharing the MySQL DbPool service](../../../Compze.DbPool.MySql/dev_docs/two-full-suites-sharing-the-mysql-dbpool-service.md)
measured the cost of repeatedly rebuilding schemas on 2026-12-04. Limiting preparations to four eliminated 456 broken-connection
failures from the unlimited run, but 50 cases then exceeded the wait for a ready database. Magnus kept resets unlimited and
reserved the next concurrency decision for the workload that lends databases with their schemas.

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

## Required with it

- **Specifications of production's schema creation, on their own** (Magnus: "If we do this we need separate tests that
  test the real schema setup"). With the pool setting up every schema, nothing else runs `PgSqlSqlLayerSchemaManager` and
  its counterparts, nor several endpoints creating their schemas at once.
- **Specifications that keep production's table names:** with numbers in the tests, only they cover the endpoint name in
  identifiers, such as the length cap.

## Open

- **Numbering in production too:** an endpoint can't be renamed today, since its name keys its tables, and the endpoint
  catalog stops a renamed endpoint at startup. Numbering by the endpoint's id would allow renames, and tests and production
  would name tables alike; someone reading the database would need the endpoint catalog to tell which endpoint `E1` is.
  It changes what Compze does, so it is Magnus's to decide.
