# Compze.Internals.Sql.Common

**For implementing storage for Compze components.** Compze.Internals.Sql is the SQL plumbing that Compze's stores are built
on: the tevent store, the memory image state store, the document db, and Tessaging's inbox and outbox. Internals says what
it is for: building Compze components. It is public so that such components can live outside Compze's repository, but it
is not a general-purpose SQL library, and its API changes with what those components need.

## What's in this package

What the SQL Server, MySQL and PostgreSQL packages share:

- **Connections joined to the ambient transaction:** one connection per transaction, whose commit is the transaction's
  decision, in `Compze.Internals.Sql.Common.Connections`.
- **Command helpers** in `Compze.Internals.Sql.Common.Commands`.
- **Database process locks:** locks a process holds in the domain database, with their holders, in
  `Compze.Internals.Sql.Common.ProcessLocks`.
- **Test database pools:** what a component needs to know of a domain database a test pool lends, in
  `Compze.Internals.Sql.Common.TestPools`.
- **Its warnings,** such as of a database call that took two seconds or more, go to Compze.Internals.Logging's `CompzeLogger`.

Use it through the package of your database: Compze.Internals.Sql.MicrosoftSql, .MySql or .PostgreSql. Applications declare
the domain database with Compze.Sql.MicrosoftSql, .MySql or .PostgreSql.
