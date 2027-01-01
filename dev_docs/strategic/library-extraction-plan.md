# Library extraction: which of Compze's libraries live in fprojs of their own

**Compze's libraries that are useful without its frameworks move to repositories of their own, each releasing on its own
cadence, verified by its own specifications.** Compze takes them as packages, at versions it chooses. Decided by Magnus in
December 2026: DbPool on topic `5b3e4b0e1b0141da9a334a585cad5dc8`, the utilities on topic `5fcc183f7e254f758985e508e6e7a36a`.

## Why

- **Releases:** a library inside Compze is released through Compze's whole verification, some 10,000 tests on threadripper
  and full CI, and, through exact-version pins, drags along every package that uses its internals. In a repository of its
  own, a release is the library's own specifications and a small release.
- **Focus:** an aigent working on a library works in a small repository with its own suite.
- **Users:** small focused libraries with clear value are how people discover the Compze family.

**What it costs:** a change that spans both sides becomes two releases: the library first, then Compze adapting. A
breaking change to an API Compze's or DbPool's released packages use retains the old API through one release, until they
have released against the new one.

## Where each library lives

| Fproj | Repository | Packages | Released |
|---|---|---|---|
| Compze.DbPool | mlidbom/Compze.DbPool | Compze.DbPool, its SQL layers Compze.DbPool.MicrosoftSql, .MySql and .PostgreSql, Compze.DbPool.Service and Compze.DbPool.ServiceClient. Compze.DbPool.Sqlite is discontinued, and its last version is 0.18.1-alpha | together, at one version, tag `v<version>` |
| Compze.Utilities | mlidbom/Compze.Utilities | release families, each at a version of its own, tag `<family>/v<version>` | per family |
| Compze.Threading | mlidbom/Compze.Threading | Compze.Threading, Compze.Threading.Interprocess, Compze.Threading.Testing | each package at a version of its own, tag `<package id>/v<version>` |
| Compze.Build.InternalizedSourceReferences | mlidbom/Compze.Build.InternalizedSourceReferences | Compze.Build.InternalizedSourceReferences | |
| Compze.DependencyInjection | mlidbom/Compze.DependencyInjection | Compze.DependencyInjection, its adapters Compze.DependencyInjection.Autofac and .Microsoft, and for hosting Compze.DependencyInjection.Extensions.Hosting, Compze.DependencyInjection.Autofac.Extensions.Hosting and Compze.DependencyInjection.Microsoft.Extensions.Hosting | as its own fproj decides |
| Compze.TypeIdentifiers | mlidbom/Compze.TypeIdentifiers | Compze.TypeIdentifiers with its analyzer and code fix, its DI registration Compze.TypeIdentifiers.DependencyInjection, and the type-id interner Compze.Internals.TypeIdentifiers.Interning with its SQL layers Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql, .MySql and .PostgreSql | as its own fproj decides |
| Compze.Infrastructure | mlidbom/Compze.Infrastructure | **SQL:** Compze.Internals.Sql.Common, .MicrosoftSql, .MySql, .PostgreSql and .SerializedData, Compze.Sql.MicrosoftSql, .MySql, .PostgreSql and .Testing, and Compze.Sql.MicrosoftSql.Testing, Compze.Sql.MySql.Testing and Compze.Sql.PostgreSql.Testing. **Logging:** Compze.Internals.Logging, Compze.Internals.Logging.Serilog and .Testing. **Serialization:** Compze.Internals.Serialization, Compze.Serialization.Testing and Compze.SerializedData. **The unit of work:** Compze.UnitOfWork, Compze.Internals.UnitOfWork and Compze.Internals.TransactionsBX. **What Tessaging and Teventive both build on:** Compze.Abstractions, Compze.Internals.SystemBX and Compze.Internals.Testing | as its own fproj decides |
| Compze.Tessaging | mlidbom/Compze.Tessaging | Compze.Tessaging, Compze.Tessaging.Abstractions with its analyzers, the SQL layers Compze.Tessaging.MicrosoftSql, .MySql and .PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and Compze.Hosting.Testing | together, at one version, tag `<package id>/v<version>` |

DevScripts' `Get-PackageIdsPublishedFromOtherRepositories` lists their packages, for the commands that reason about
Compze's packages from nuget.org's side.

### Compze.Utilities' release families

| Family | Packages | Moved |
|---|---|---|
| Compze.Internals.Contracts | Compze.Internals.Contracts, named Compze.Contracts up to 0.8.0 | 2026-12-05 |
| Compze.Unit | Compze.Unit | 2026-12-05 |
| Compze.Underscore | Compze.Underscore | 2026-12-05 |
| Compze.xUnit | Compze.xUnit, Compze.xUnitBDD, Compze.xUnitMatrix | 2026-12-05 |
| Compze.Must | Compze.Must | 2026-12-05 |
| Compze.SystemBX | Compze.SystemBX, named Compze.SystemCE up to 0.4.0-beta | 2026-12-10, out of Compze.Internals.SystemCE |
| Compze.CodePolicies.Analyzers | Compze.CodePolicies.Analyzers | never in Compze: first released on 2026-12-31 |

`dev_docs/utilities-coupling-inventory.md` is the mapping that the move of 2026-12-05 followed: what coupled each utility to
Compze, and the steps. Compze.Utilities records the migration and first release of each family.

A release of the utilities releases nothing of Compze's. Compze takes each family's packages at the version that
`CompzePackagesFromOtherRepositories.props` sets, and a version raised there reaches Compze's consumers only with
Compze's next release.

### Compze.Threading

Threading's three packages moved to Compze.Utilities on 2026-12-05, as a release family, and from there to a repository of
their own, [mlidbom/Compze.Threading](https://github.com/mlidbom/Compze.Threading), on 2026-12-19. Magnus decided the second
move on topic [Threading moves out of utilities](cloyt:topic?id=be020f14dd0845a8ba1dab6e058cd8cc).

| Package | Last released from Compze.Utilities | First released from Compze.Threading | Compze takes it at |
|---|---|---|---|
| Compze.Threading | 0.31.0 | 0.32.0 | `CompzeThreadingVersion` |
| Compze.Threading.Interprocess | 0.32.0-alpha | 0.33.0-alpha | `CompzeThreadingInterprocessVersion` |
| Compze.Threading.Testing | 0.29.0-alpha | 0.30.0-alpha | `CompzeThreadingTestingVersion` |

Compze.Threading.Interprocess requires the exact version of Compze.Threading that it was built against, so Compze raises
Compze.Threading only together with it.

### Compze.DependencyInjection

DI's six packages, Compze.DependencyInjection with its Autofac and Microsoft adapters and their hosting adapters, moved to
a repository of their own on 2026-12-19: Magnus decided on topic
[DI blocker: where DI goes](cloyt:topic?id=722e999019d54eb2a682b7298b19924b), after a release family in Compze.Utilities
was weighed. The unit of work, which isn't DI, left it for Compze.UnitOfWork first, which moved on to Compze.Infrastructure that night.
`dev_docs/dependency-injection-coupling-inventory.md` is the mapping the move followed, with a topic per blocker.

Compze last released DI's packages at 0.69.0-alpha and now takes them at `CompzeDependencyInjectionVersion`.
`C-Export-ProjectsWithHistory` copied the sprojs with their history and release tags into
`C:\Dev\Compze.DependencyInjection`, and DI's own fproj does the rest: its GitHub repository, build, CI and publishing.

### Compze.TypeIdentifiers

The type identifiers' ten packages moved to a repository of their own on 2026-12-19: Compze.TypeIdentifiers, with its analyzer
and code fix, Compze.TypeIdentifiers.DependencyInjection, the type-id interner, Compze.TypeIdentifiers.Interning, with its SQL
layers for SQL Server, MySQL and PostgreSQL, and Compze.TypeIdentifiers.Sql.*, the interner's own copies of Compze.Sql. Magnus
decided on topic [What would it take to get the type identifiers code into its own fproj?](cloyt:topic?id=16863a3ba4f14064aec104b00d6130ae)
that the whole family moves, the interner and its SQL layers included. `dev_docs/type-identifiers-coupling-inventory.md` is the
mapping the move followed, with a topic per blocker.

Compze last released the family at 0.70.0-alpha. It now takes the core at `CompzeTypeIdentifiersVersion`, DI at
`CompzeTypeIdentifiersDependencyInjectionVersion` and Compze.Internals.TypeIdentifiers.Interning with its three
backends at `CompzeTypeIdentifiersInterningVersion`. The interner needs the exact core version that grants it internal access.
The backends use Compze.Internals.Sql directly. The four copies of the SQL packages have been retired.
`C-Export-ProjectsWithHistory` copied the sprojs with their
history and release tags into [mlidbom/Compze.TypeIdentifiers](https://github.com/mlidbom/Compze.TypeIdentifiers), and its own
fproj does the rest: build, CI and publishing. Compze's "Type ids" page stays on compze.net, in the website's own `docs/`.

### Compze.Infrastructure

A new fproj for building Compze components, created as Compze.Internals and renamed Compze.Infrastructure the same
evening, because applications call some of its packages: topic
[Internals renamed to Infrastructure?](cloyt:topic?id=e35395710cc142d7920dce4ad7d15aa8). Its Compze.Internals.* packages retain
the label, which Magnus defined on 2026-12-19, on topic
[The meaning of Compze.Internals](cloyt:topic?id=8271c264b5fc4a2c81b6fd0a7743e072): "It is not that it is unstable, or that it
has only internal types. It means that the libraries are intented for building compze components", a disclaimer rather than
a prohibition. The fproj takes, in this order:

1. **Compze's SQL plumbing:** Compze.Internals.Sql.Common and its SQL layers for SQL Server, MySQL and PostgreSQL, with the thin
   Compze.Sql.MicrosoftSql, .MySql and .PostgreSql, the domain database declarations applications call, and the testing
   packages. Decided on topic [Move Compze.Sql out now, or keep it in Compze?](cloyt:topic?id=a1f64d4566d448f6b6b91e16204b414f):
   "Getting Sql out is also required for any significant further splitting". It lets the tevent store, the memory image
   state store and the document db move out too. `dev_docs/sql-coupling-inventory.md` is the mapping, with what is done.
2. **Compze.Internals.Logging,** with its Serilog backend: topic
   [Compze.Internals is the new fproj](cloyt:topic?id=031beb28ecbd44209e430d48c849868e).
3. **Compze.Internals.Serialization,** Compze's serializer, which each component that stores or sends a consumer's types
   builds its own serializer on: topic [Serialization goes to internals](cloyt:topic?id=bf9f7a24874f42aaa8792a01640df4b9).
   Of the Compze.* components to be built outside Compze's fproj, Magnus: "for most that will not be possible without a
   Compze.Internals.Serialization project". It needed steps of its own first: each component's serializer of its own, the
   serializer declarations gone, a public `ICompzeSerializer`, and specifications on that alone. Compze released it a last
   time at 0.77.0-alpha. Compze.Infrastructure releases it from 0.78.0-alpha, in a version line of its own, Serialization,
   which Compze takes at `CompzeInternalsSerializationVersion`. It requires Compze.SerializedData, what an application
   declares about its serialized data, a line of its own too, which Compze takes at `CompzeSerializedDataVersion`.
4. **Compze.UnitOfWork,** after the rename, with Compze.Internals.UnitOfWork, its hooks for Compze's frameworks, and
   Compze.Internals.TransactionsBX, Compze's helpers for `System.Transactions`, which the SQL plumbing builds on too: topic
   [Compze.UnitOfWork and the transaction helpers move into Compze.Infrastructure](cloyt:topic?id=89a776fd48414a738888d87c15aa89e8).
   A unit of work is a DI scope paired with a transaction, which Tessaging and Teventive both run on. Compze takes them
   since 0.78.0-alpha at `CompzeInternalsUnitOfWorkVersion` and `CompzeInternalsTransactionsBXVersion`.
5. **Compze.Abstractions, Compze.Internals.SystemBX and Compze.Internals.Testing,** which Tessaging and Teventive both build
   on, so that Tessaging can become an fproj of its own without needing packages from Compze: topic
   [Extract Tessaging 3: move the four packages beneath to Compze.Infrastructure](cloyt:topic?id=ae058db0c26246ea8ac7876e5e035221).
   Magnus decided it on topic [Extracting tessaging](cloyt:topic?id=7460b0b312ad4fef88b19041e0c8307b). Compze released them
   last at 0.109.0-alpha, and takes them since 0.110.0-alpha at `CompzeAbstractionsVersion`,
   `CompzeInternalsSystemBXVersion` and `CompzeInternalsTestingVersion`.

Compze last released the SQL plumbing and Logging at 0.75.0-alpha. It takes the eleven SQL packages at `CompzeInternalsSqlVersion`
and the two Logging packages at `CompzeInternalsLoggingVersion`. `C-Export-ProjectsWithHistory` copied the
15 sprojs, with their history and release tags, into mlidbom/Compze.Internals, now
[mlidbom/Compze.Infrastructure](https://github.com/mlidbom/Compze.Infrastructure),
on Magnus's go on topic [Go to create mlidbom/Compze.Internals and move Compze's SQL code into it?](cloyt:topic?id=1a8ad0033d2a4a56b3c3a93d1d9f668d),
and its own fproj does the rest: build, CI and publishing.

## Compze.Tessaging

Tessaging left Compze on 2026-12-24, into [mlidbom/Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging), as Magnus decided on topic
[Extracting tessaging](cloyt:topic?id=7460b0b312ad4fef88b19041e0c8307b): Compze.Tessaging, Compze.Tessaging.Abstractions with its analyzers, the
three SQL layers, Compze.Tessaging.Hosting.Testing, Compze.Hosting and Compze.Hosting.Testing. Compze released them last at 0.116.0-alpha, and takes
them at `CompzeTessagingVersion`. First every coupling to the stores was cut, so that Tessaging knows no taggregate and no store.

Compze is left with Teventive, its two taggregate stores and the document db, and the AccountManagement sample. The website, compze.net, left on 2026-12-25,
into [mlidbom/Compze.Website](https://github.com/mlidbom/Compze.Website), which builds it from the pages that each fproj publishes: Tessaging's
are in Compze.Tessaging, and those on Teventive, type ids and serialized data in Compze. The stores' specifications that need an endpoint
compose it with Compze.Tests.Infrastructure.Endpoints.

## What stayed in Compze for a while

Compze's SQL plumbing, Compze.Internals.Logging, serialization, Compze.UnitOfWork and Compze.Internals.SystemBX were to stay
in Compze until they were decided to move: see "Compze.Infrastructure". While Compze.Internals.SystemBX was Compze's, a
library that moved out took copies of the few helpers it used.

## How a move is made

1. **Cut the couplings in Compze first,** where they cost a release of Compze: internals a library grants to Compze, and
   Compze code a library uses. The library's own couplings can go in its new repository.
2. **`C-Export-ProjectsWithHistory`** copies the projects into the new repository, or one that already holds others,
   with their history and their packages' release tags, and rewrites their references. Each package gets a tag of its own,
   `<package id>/v<version>`, at each release since 0.101.0-alpha, which Compze tags once for all of its packages.
3. **The new repository** gets its build, CI, publishing (the shared feed through its own deploy key, nuget.org through a
   Trusted Publishing policy), the shared Claude catalog and its rules, and releases the packages.
4. **`C-Replace-ProjectsWithPackages`** deletes the projects from Compze and has every project that referenced them take
   the released packages, at versions set in one place.
