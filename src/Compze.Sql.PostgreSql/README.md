# Compze.Sql.PostgreSql

**For implementing storage for Compze components, on PostgreSQL.** Compze.Sql is the SQL plumbing that Compze's stores are
built on: the tevent store, the memory image state store, the document db, and Tessaging's inbox and outbox. It is public
so that such components can live outside Compze's repository, but it is not a general-purpose SQL library, and its API
changes with what those components need.

## What's in this package

- **The domain database:** `PgSqlDomainDatabase(...)` declares the PostgreSQL database that a container's components store
  their data in, in `Compze.Sql.PostgreSql.Wiring`.
- **Its connection pool and connections,** in `Compze.Sql.PostgreSql.Connections`.
- **Command helpers and typed parameters,** and which driver failures are deadlocks and key violations, in
  `Compze.Sql.PostgreSql.Commands`.
- **The schema:** each component contributes its tables to the database's one schema-creation batch, with
  `PgSqlSchemaContribution(...)`, and `PgSqlSqlLayerSchemaManager` creates them before the database's first use.
- **Database process locks** in the domain database, with `PgSqlDatabaseProcessLocks()`.

Test databases from a DbPool come with Compze.Sql.PostgreSql.Testing.
