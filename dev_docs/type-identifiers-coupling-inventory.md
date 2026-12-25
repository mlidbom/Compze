# Compze.TypeIdentifiers in an fproj of its own: what couples it to Compze

> **Since the extraction**, the three interning backends use Compze.Internals.Sql directly and register the
> interner on the domain database. The copies of SQL and the database interfaces below belonged to the
> original move. See [the current package split](strategic/library-extraction-plan.md#compzetypeidentifiers).

**The whole family moves: the core, Interning, its SQL backends and its DependencyInjection sproj.** Compze retains none of
its complexity. Compze.DependencyInjection is an fproj of its own, Compze no longer uses any of the core's internals, and
the interning backends run on copies of Compze.Sql of their own, given their database by Compze. No sproj of the family
uses any other sproj of Compze's since `76d42991d`, and the interner's specifications live in the family since
`0bc490135`. **Moved on 2026-12-19:** exported with its history into
[mlidbom/Compze.TypeIdentifiers](https://github.com/mlidbom/Compze.TypeIdentifiers), and deleted from Compze, which takes
the family's packages at 0.70.0-alpha, the last version Compze released of them. The new fproj's head sets up the rest. The
real cost isn't in the code: the core still changes together with Compze's serializer and stores, and each such change
becomes two releases.

Asked on topic
[What would it take to get the type identifiers code into its own fproj?](cloyt:topic?id=16863a3ba4f14064aec104b00d6130ae),
investigated in pow [extracting-type-identifiers](pow:bd1eca5f888d4de4afcebba96264b1db). The move would follow
[the library extraction plan](strategic/library-extraction-plan.md), as DbPool's and the utilities' did.

Magnus's decisions so far, on that topic, 2026-12-19:

- **All of the family moves.** "The whole point is making it an independent fproj": leaving Compze.TypeIdentifiers.DependencyInjection
  and the interning SQL backends in Compze, as this document first proposed, "leaves most of the complexity in compze".
- **Compze.DependencyInjection becomes an fproj of its own before Compze.TypeIdentifiers does.** It has since 2026-12-19:
  mlidbom/Compze.DependencyInjection, whose packages Compze takes at `CompzeDependencyInjectionVersion`, the family
  included.
- **`ITypeMap` itself offers the list of the types it maps,** on topic
  [Make the type map's list of its mapped types public?](cloyt:topic?id=288f1468caeb498191ad413f68b4da14). Done in
  `934126b16`.
- **The backends move on copies of Compze.Sql's four sprojs, prefixed `Compze.TypeIdentifiers.Sql`,** to be made clean
  in the new fproj: Magnus's proposal, on topic
  [Type id interning's SQL: its own code, or Compze.Sql as an fproj?](cloyt:topic?id=f7a333670b44466abce86a88e594b102).
  Of what the copies raise:
  - **They are published as packages of their own,** described as for the type identifiers' own use: topic
    [Type identifiers blocker: publish the SQL copies as packages?](cloyt:topic?id=680fbcb8bb8248578c1127890803d909)
  - **They take copies of the Compze.Internals.SystemBX helpers they use,** in their `_private/SystemBX` folders, as DI
    did: topic
    [Type identifiers blocker: the SystemBX helpers the SQL copies use](cloyt:topic?id=d48eb91ad737409085114c5e2fecb1aa)
  - **They lose their log lines,** as Compze.Internals.Logging stays in Compze. "We can always reconsider later, logging is
    not terribly complex": topic
    [Type identifiers blocker: the log lines in the SQL copies](cloyt:topic?id=792965110527448381142eb6f566d731)
  - **Compze supplies the interner with its database** through one interface of the interner's per engine, such as
    `IMsSqlTypeIdInternerDatabase`, which it implements and registers: topic
    [Type identifiers blocker: how Compze hands the interner its database](cloyt:topic?id=952f722d8f554e40a09cab27915ccf73).
  - Done in `f1a71cfc8`, `815317990` and `648d4ea5e`.

Terms used here:

- **The core:** Compze.TypeIdentifiers, with Compze.TypeIdentifiers.Analyzers and Compze.TypeIdentifiers.CodeFixes, which
  its package carries in `analyzers/dotnet/cs`.
- **The family:** every sproj named `Compze.TypeIdentifiers*`.
- **The backends:** Compze.TypeIdentifiers.Interning.MicrosoftSql, .MySql and .PostgreSql.

Measured at `76f8677d5` (2026-12-19): the uses with `C-Get-AssemblyUses` over a Debug build, in both directions; the
project files; the commits with `git log` since 2026-10-01. No tests were run for this.

## What each sproj of the family uses of Compze

| Sproj | Lines of C# | What it uses of Compze | What its move takes |
|---|---|---|---|
| Compze.TypeIdentifiers | 1,445 | Compze.Internals.SystemBX: `AssemblyBX.SimpleName` and `AssemblyBX.PublicKeyTokenString`, both public, in `TypeNameMapper.cs` and `TypesNoReaderCanBuild.cs` | Copies of the two |
| Compze.TypeIdentifiers.Analyzers | 448 | Nothing | Nothing |
| Compze.TypeIdentifiers.CodeFixes | 338 | Nothing | Nothing |
| Compze.TypeIdentifiers.Interning | 527 | Nothing of Compze's. Of the core: the internal `PersistedTypeSpelling.UsesRetiredTypeMapping`, which stays internal to the new fproj | Nothing |
| Compze.TypeIdentifiers.DependencyInjection | 106 | Compze.DependencyInjection: 10 public members | Nothing: it takes the DI fproj's package already |
| The backends | 211–234 each | Before `648d4ea5e`: 14 internal members each of Compze.Sql.Common and Compze.Sql.MicrosoftSql, .MySql or .PostgreSql, and `TransactionScopeBX.Execute` of Compze.Internals.SystemBX. Now nothing of Compze's | Done: copies of Compze.Sql, below |
| Compze.TypeIdentifiers.InternalSpecifications | 1,158 | Nothing | Nothing |
| Compze.TypeIdentifiers.Specifications | 1,543 | `Compze.Abstractions.EntityId`, as a sample mapped type, in 3 files. Compze.DependencyInjection and Compze.DependencyInjection.Microsoft, in `When_components_declare_the_type_mappings_they_require.cs`. Compze.Tests.Infrastructure.ConsumerProjects, for the analyzer's and the code fix's specifications | A sample type of its own; the DI fproj's packages; a copy of ConsumerProjects |

The core's other dependencies are Compze.Utilities' packages: Compze.Contracts directly, and Compze.SystemBX and
Compze.Threading through Compze.Internals.SystemBX, which it would then reference directly. Utilities is upstream of
both fprojs, so these stay as they are. The core maps one type of Compze.SystemBX, `ImmutableValueEqualityList<T>`, in
`SystemBXAssemblyTypeMapper`, as Compze.SystemBX can't reference the core.

## What Compze uses of the family's internals

**Nothing, since `934126b16`.** Before it, Compze.Serialization.SystemTextJson's `TypesTheTypeMapLists` read the list of
the types a type map maps, for System.Text.Json's polymorphism, through the internal
`Compze.TypeIdentifiers._internal.ITypeMapListingItsMappedTypes` and an InternalsVisibleTo grant. A grant across fprojs
makes every change to those internals a breaking release for Compze. `ITypeMap` offers the list now, and the grant is
gone: any serializer built on System.Text.Json's own polymorphism needs the same list.

## The backends: what they use of Compze.Sql, and the ways out

What the 14 internal members do for them:

- **Connections to the domain database, from a pool of their own:** `IMsSqlConnectionPool.CreateDedicatedPool`, and its
  counterparts. The interner commits on its own, outside the ambient transaction, often inside a unit of work; from the
  units of work's pool, it would wait for a connection that only units of work waiting for its lock can release.
  Compze.Sql's `ConnectionSource` opens the connections either from a configured connection string or through a DbPool
  that lends the database and never exposes its connection string.
- **The write lock:** an application lock held by a database session, through `SessionScopedLock<TConnection>`, about 50
  lines: a session of a pool of its own, released before it goes back, and thrown away when its take, work or release
  failed.
- **Their tables:** `MsSqlSchemaContribution` and its counterparts add them to the database's single schema-creation batch,
  which `MsSqlSqlLayerSchemaManager` runs under an application lock before the database's first use, and which a DbPool
  test database takes to set up.
- **Command helpers:** `UseConnection`, `UseCommand`, `ReadRows`, `SetCommandText` and the typed parameter extensions.

### The way out: copies of Compze.Sql

Compze.Sql.Common, .MicrosoftSql, .MySql and .PostgreSql, copied as `Compze.TypeIdentifiers.Sql.*`, which grant their
internals to the backends only, so the backends' code changed little. Done, as decided above: published as packages, with
copies of the SystemBX helpers they use and without their log lines. The code policies had the copies lose what nothing in
them used: the database process locks, the test pool's schema handover, `SqlCommandBX`, `DriverFailures` and some members.
Much of the rest is unit-of-work machinery the interner never uses, such as the transaction-specific connections and the
asynchronous paths, carried until the cleanup in the new fproj.

**How the interner gets its database.** Compze's container registers Compze.Sql's connection pool for the endpoint's
database, and the copy's pool is another type. So each backend takes its database from its host as an
`IMsSqlTypeIdInternerDatabase`, `IMySqlTypeIdInternerDatabase` or `IPgSqlTypeIdInternerDatabase`, which opens a new
connection with the settings the interner adds, through the copies' `HostOpenedConnectionSource`. Compze implements and
registers it in `MsSqlTypeIdInternerOnTheDomainDatabase()` and its counterparts, which its feature backends call: over its
own connection source, DbPool's included, with the interner's tables in its schema batch, which it creates before the
interner's first connection. A test database pool sets a database up with the schema declared as the first connection
reserves it, and a connection the interner opened first would reserve it without them. The interner's own schema manager
still creates its tables where they don't exist, for a host that doesn't.

### Why the interner's connections stay apart from the transaction's

Compze.Sql's `DbConnectionPool` runs everything one transaction does on one connection: a second would make the transaction
distributed, which .NET rejects without MSDTC, Windows' alone. The interner is the deliberate exception, asked about on topic
[On separate sql connections for typeid interning](cloyt:topic?id=9d1f3f3e3edf4b21b3e51ce8a581cb1c):

- **It never takes part in the transaction.** Every read and write of its runs with the ambient transaction suppressed, so
  what it interns commits on its own, also when the unit of work that needed it rolls back: `TypeIdInterner` relies on it,
  and `The_interner.cs` specifies it.
- **Its connections come from a pool of its own,** since `1a3297245` (2026-11-27): from the units of work's pool, MySQL's
  tevent store deadlocked, a unit of work holding a taggregate's lock waiting for a connection only the units of work
  waiting for that lock could release.
- **Its session never waits for a business transaction's locks:** no SQL outside the interner names its tables, and no
  table has a foreign key to them.

The extracted backends preserve both: they suppress the transaction, and open their connections with settings of their own,
which gives them a driver pool of their own. So the seam is "open a new connection with these settings", never "give me a
connection": a host's connection could be its transaction's, and the interner's writes would then roll back with the unit
of work.

### Ways not taken

- **The backends own their SQL:** copies of the lock and the command helpers alone, with a connection opener from the host.
  Less code carried, but the backends rewritten now rather than in the new fproj.
- **Compze's SQL plumbing as an fproj of its own,** with a public API that the backends and Compze's stores build on. Much
  bigger: Compze's 12 other SQL backends use 13 to 36 of its internal members each, and it depends on
  Compze.Internals.Logging, Compze.Internals.SystemBX and Compze.Abstractions. It would have to move first.

## The specifications of interning

Since `0bc490135`, Compze.TypeIdentifiers.Interning.Specifications specifies the interner's own behavior, on databases from
DbPool's packages, an upstream fproj, passed to the interner as `I…TypeIdInternerDatabase`: `TypeId_interning_specification.cs`,
`When_a_type_is_first_seen.cs`, `When_the_work_under_the_interner_write_lock_throws.cs` and
`When_the_interner_cannot_read_its_spelling_table.cs`. In the new fproj, its CI gets the three database servers, as DbPool's
has, and its `EachDatabaseTheory` a combinations file of its own.

What Compze's own wiring does with the interner stays specified in Compze: the two `The_interner.cs`, interning inside a unit of
work that holds the database's only connection and with every thread-pool thread held, and the document db's behavior when the
interner can't read its spelling table, `Sql/DocumentDb/When_the_interner_cannot_read_its_spelling_table.cs`.

## Outside the code

- **The analyzer in Compze's own code:** `Directory.Build.targets` gives every Compze sproj the analyzer and the code fix
  as project references. After the move, they come with the package.
- **Code policies:** Compze.Tests.CodePolicies references the analyzer, the code fix and both specification sprojs, and
  `AwaitThroughCafPolicy` names Compze.TypeIdentifiers.CodeFixes. The new fproj needs code policies of its own, as
  Compze.Utilities has Compze.Utilities.Tests.CodePolicies.
- **Compze.Tests.Infrastructure.ConsumerProjects,** 333 lines, which compiles consumer code for the analyzer's
  specifications, is shared with Compze.Teventive.Specifications. The new fproj takes a copy.
- **The website's "Type ids" page** was `src/Compze.TypeIdentifiers/_docs/`: `type-ids.md`, `type-ids.cs` and `toc.yml`.
  It is written as Compze's documentation ("Compze stores and sends the type of a value by the type's type id"), and the
  website builds from Compze's checkout. It moved to the website's own folder, and is in `_docs/` since 2026-12-25, so its address is
  now `https://compze.net/docs/type-ids.html`. The analyzer of 0.70.0-alpha links to the old address,
  `TypeIdAnalyzer.ThePageOnTypeIds`, which compze.net serves until Compze's next release publishes the website.
  mlidbom/Compze.TypeIdentifiers points it at the new one in `f036d03`, for its first release, and its copy of the page
  went.
- **Releases:** the packages are released with all of Compze's at one version, and the release scripts count a change to
  the analyzer or the code fix as a change to Compze.TypeIdentifiers' package. The new fproj gets its own version, build,
  CI and publishing: the shared feed through its own deploy key, nuget.org through a Trusted Publishing policy. Compze
  takes it at an explicit version in `CompzePackagesFromOtherRepositories.props`.
- **Words:** the core's doc comments, its docs page and the analyzer describe it in terms of Compze's serializer, such as
  "as Compze writes the type id of an array's or a generic type's items too". Reworded as it moves.

## What it costs: changes that span both

Since 2026-10-01, 41 commits changed the C# code of the core or of Compze.TypeIdentifiers.Interning. 23 changed other
Compze code too:

- **10 were repository-wide sweeps,** which each fproj would make by itself: the SystemCE and BX renames, ordinal
  comparisons, tagged comments out of doc comments, wording.
- **9 changed the core together with Compze's serializer or stores:** the System.Text.Json serializer's spike, which
  added `ITypeMapListingItsMappedTypes` (`17375cde1`, `e48344824`, `93810d336`); types no reader can build
  (`ff58c0b26`); sharing the serializer's options among containers (`88ac4e14a`); the serialization samples
  (`11b9d0501`, `feefe84b7`); merged and retired type ids with DocumentDb (`6e418dd05`, `d7898808b`).
- **4 changed Interning together with DocumentDb, the inbox or the memory image** (`ca7868d4c`, `dc9077dd2`,
  `6eb0b62f3`, `ab3bcffd5`).

In an fproj of its own, each of these would have been a release of the family before Compze could take it.

## The steps

As in [the library extraction plan](strategic/library-extraction-plan.md)'s "How a move is made":

1. **In Compze, a Compze release:**
   - Done: the type map's list of its types public (`934126b16`); the copies of Compze.Sql as `Compze.TypeIdentifiers.Sql.*`,
     with their SystemBX helpers and without their log lines, and the backends on them, with Compze supplying them with the
     database (`f1a71cfc8`, `815317990`, `648d4ea5e`).
   - Done: copies of the two `Assembly` helpers in the core, which references Compze.SystemBX and Compze.Threading directly
     (`d894c3c0e`); a sample type of the specifications' own in place of `Compze.Abstractions.EntityId` (`76d42991d`).
   - Done: the interning specifications on DbPool directly, in Compze.TypeIdentifiers.Interning.Specifications
     (`0bc490135`), on topic
     [Type identifiers blocker: the interning specs without Compze's test infrastructure](cloyt:topic?id=5bc03ad017cd42ebba33b71f3b569eec).
     Its `EachDatabaseTheory` reads Compze's combinations file while it lives in Compze's repository.
2. **`C-Export-ProjectsWithHistory`:** every sproj of the family, with its specifications, and a copy of
   Compze.Tests.Infrastructure.ConsumerProjects. Done on 2026-12-19: 336 commits and 244 release tags.
3. **The new repository,** [mlidbom/Compze.TypeIdentifiers](https://github.com/mlidbom/Compze.TypeIdentifiers), created on
   2026-12-19 with only GitHub's README, checked out at `C:\Dev\Compze.TypeIdentifiers`: build, CI with the three database
   servers, publishing, the shared catalog, code policies and the ConsumerProjects copy; then its first release. Magnus:
   "All the latter setup will be handled by the head of the new fproj", on topic
   [Type identifiers blocker: the new repository and its publishing](cloyt:topic?id=e250c93c5de74ad2997e84e704075a58).
   Exported into that checkout, the history retains the README commit and a merge commit; exported into a new folder and
   force-pushed over the README commit, it starts as DI's and DbPool's do.
4. **`C-Replace-ProjectsWithPackages` in Compze:** the docs page to its new folder, and the analyzer's project references
   out of `Directory.Build.targets`. Done on 2026-12-19, with the packages at `CompzeTypeIdentifiersVersion`, 0.70.0-alpha.
