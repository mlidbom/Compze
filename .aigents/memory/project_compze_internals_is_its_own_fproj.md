---
name: compze-internals-is-its-own-fproj
description: "Since 2026-12-19 the SQL plumbing (Compze.Internals.Sql.*), the domain database declarations (thin Compze.Sql.* and their testing packages) and Compze.Internals.Logging are the fproj Compze.Internals at mlidbom/Compze.Internals, owned by internals-head; Compze takes their packages at CompzeInternalsVersion (0.75.0-alpha)"
metadata:
  type: project
---

Moved out of Compze on 2026-12-19, on Magnus's go on topic 1a8ad0033d2a4a56b3c3a93d1d9f668d: 15 projects, with their
history and release tags, into mlidbom/Compze.Internals, checked out at `C:\Dev\Compze.Internals`. Its head is the raigent
**internals-head** (aigent:160098c1de988247823d75655d00a109), who owns its build, CI, publishing and releases. Compze removed the
projects on main `cfad8a6f1`.

- **What it holds:** Compze.Internals.Sql.Common, .MicrosoftSql, .MySql and .PostgreSql (the building blocks Compze's SQL
  backends use: pools, connections, commands, schema contributions, process locks); thin Compze.Sql.MicrosoftSql, .MySql and
  .PostgreSql, with only the domain database declarations such as `PgSqlDomainDatabase(...)`, which applications call;
  Compze.Sql.Testing and its engine packages; Compze.Internals.Logging and its Serilog backend; their specifications.
  Compze.Sql.Common is retired, renamed back to Compze.Internals.Sql.Common.

**Why:** Magnus wants Compze's repository for Teventive and Tessaging, and "Getting Sql out is also required for any
significant further splitting": the tevent store, the memory image state store and the document db can move out now.
Internals means "intended for building Compze components", "a disclaimer, not a prohibition" (topic
8271c264b5fc4a2c81b6fd0a7743e072). He chose not to reword the rule that defines Internals, and called Compze.Internals.SystemBX
and Compze.Internals.Testing "different beasts" he wants to think about (topic d9b417ccb5d34cc8a47eafbe9e75d84f).

**How to apply, from Compze's side:**
- **Compze takes their packages at one explicit version,** `CompzeInternalsVersion` in `CompzePackagesFromOtherRepositories.props`:
  0.75.0-alpha, the last release Compze made of them. The new fproj's first release is above it. Adopting a newer one is a
  Compze change.
- **Work on those packages belongs to internals-head.** A bug or a wish found from Compze goes to it; never change them from
  Compze.
- **Compze's specifications follow their commands** through the `DiagnosticListener` `Compze.Sql.Specifications`, event
  `CommandTextAssigned`: Compze.Tests.Infrastructure's `ServerDatabaseCommandBlocker` and its siblings depend on it.
- `dev_docs/sql-coupling-inventory.md` is the record of how the move was made.

Related: [[type-identifiers-are-their-own-fproj]], [[di-is-its-own-fproj]], [[feedback-co-change-counts-dont-argue-against-extraction]].
