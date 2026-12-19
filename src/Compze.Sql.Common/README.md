# Compze.Sql.Common

**For implementing storage for Compze components.** Compze.Sql is the SQL plumbing that Compze's stores are built on: the
tevent store, the memory image state store, the document db, and Tessaging's inbox and outbox. It is public so that such
components can live outside Compze's repository, but it is not a general-purpose SQL library, and its API changes with
what those components need.

## What's in this package

What the SQL Server, MySQL and PostgreSQL packages share:

- **Connections joined to the ambient transaction:** one connection per transaction, whose commit is the transaction's
  decision, in `Compze.Sql.Common.Connections`.
- **Command helpers** in `Compze.Sql.Common.Commands`.
- **Database process locks:** locks a process holds in the domain database, with their holders, in
  `Compze.Sql.Common.ProcessLocks`.
- **Test database pools:** what a component needs to know of a domain database a test pool lends, in
  `Compze.Sql.Common.TestPools`.
- **`SqlWarnings`:** where Compze.Sql writes its warnings, such as of a database call that took two seconds or more.

Use it through the package of your database: Compze.Sql.MicrosoftSql, Compze.Sql.MySql or Compze.Sql.PostgreSql.
