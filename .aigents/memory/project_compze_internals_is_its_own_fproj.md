---
name: compze-internals-is-its-own-fproj
description: "Since 2026-12-19 the SQL plumbing (Compze.Internals.Sql.*), the domain database declarations (thin Compze.Sql.* and their testing packages), Compze.Internals.Logging and Compze's serializer, Compze.Internals.Serialization, are the fproj Compze.Infrastructure (named Compze.Internals until that evening) at mlidbom/Compze.Infrastructure, owned by infra-head; since 2026-12-24 Compze.Abstractions, Compze.Internals.SystemBX and Compze.Internals.Testing too; Compze takes them at one version property per line"
metadata:
  type: project
---

Moved out of Compze on 2026-12-19, on Magnus's go on topic 1a8ad0033d2a4a56b3c3a93d1d9f668d: 15 projects, with their
history and release tags, into mlidbom/Compze.Internals. Its head is the raigent
**infra-head** (aigent:160098c1de988247823d75655d00a109; internals-head until the rename), who owns its build, CI, publishing
and releases. Compze removed the projects on main `cfad8a6f1`. The same evening Magnus had the fproj renamed
**Compze.Infrastructure**, mlidbom/Compze.Infrastructure (the old URL redirects), because applications call some of its
packages; it is checked out at `C:\Dev\Compze.Infrastructure` (topic e35395710cc142d7920dce4ad7d15aa8). Every package id,
tag and `CompzeInternals*Version` property kept its name, and the Compze.Internals.* packages their label. Compze.UnitOfWork
followed that night (topic 89a776fd48414a738888d87c15aa89e8), with Compze.Internals.UnitOfWork, its hooks for Compze's
frameworks, required exactly, and Compze.Internals.TransactionsBX, Compze's transaction helpers, which Sql.Common builds on
too: released at 0.78.0-alpha and taken by Compze 0.78.0-alpha (main e600bec1b).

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

**The serializer followed the same day:** Compze.Internals.Serialization and its specifications, on topic
bf9f7a24874f42aaa8792a01640df4b9. Compze's components each build their own serializer on its public `ICompzeSerializer`, and
no application declares a serializer any more. Compze published it last at 0.77.0-alpha; there it has a version line of its
own, Serialization, whose next release is 0.78.0-alpha.

**Compze.Abstractions, Compze.Internals.SystemBX and Compze.Internals.Testing followed on 2026-12-24,** on
[Extract Tessaging 3: move the four packages beneath to Compze.Infrastructure](cloyt:topic?id=ae058db0c26246ea8ac7876e5e035221),
since Tessaging and Teventive both build on them and Tessaging is to become its own fproj. Compze released them last at
0.109.0-alpha; there each has a line of its own from 0.110.0-alpha. Compze.Serialization.Testing stayed, waiting for the
user's decision on [explain-and-evaluate-samples](cloyt:topic?id=0d788e6964e54ec1897458cb3e857770).

**How to apply, from Compze's side:**
- **Compze takes their packages at one explicit version per line,** in `CompzePackagesFromOtherRepositories.props`:
  `CompzeInternalsSqlVersion`, `CompzeInternalsLoggingVersion`, `CompzeInternalsSerializationVersion`,
  `CompzeInternalsUnitOfWorkVersion`, `CompzeInternalsTransactionsBXVersion`, `CompzeAbstractionsVersion`,
  `CompzeInternalsSystemBXVersion` and `CompzeInternalsTestingVersion`. Adopting a newer one is a Compze change.
- **Work on those packages belongs to infra-head.** A bug or a wish found from Compze goes to it; never change them from
  Compze.
- **Compze's specifications follow their commands** through the `DiagnosticListener` `Compze.Sql.Specifications`, event
  `CommandTextAssigned`: Compze.Tests.Infrastructure's `ServerDatabaseCommandBlocker` and its siblings depend on it.
- `dev_docs/sql-coupling-inventory.md` is the record of how the move was made.

Related: [[type-identifiers-are-their-own-fproj]], [[di-is-its-own-fproj]], [[feedback-co-change-counts-dont-argue-against-extraction]].
