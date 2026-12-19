# Compze.TypeIdentifiers in an fproj of its own: what couples it to Compze

**The whole family moves: the core, Interning, its SQL backends and its DependencyInjection sproj.** Compze keeps none of
its complexity. With Compze.DependencyInjection in an fproj of its own, two couplings are left that take work:
Compze uses one internal interface of the core, and the three interning SQL backends use Compze.Sql's internals. The rest
is small copies and the new repository's setup. The real cost isn't in the code: the core still changes together with
Compze's serializer and stores, and each such change would become two releases.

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
| The backends | 211–234 each | 14 internal members each of Compze.Sql.Common and Compze.Sql.MicrosoftSql, .MySql or .PostgreSql; Compze.DependencyInjection's registration API; `TransactionScopeBX.Execute` of Compze.Internals.SystemBX | SQL of their own: below |
| Compze.TypeIdentifiers.InternalSpecifications | 1,158 | Nothing | Nothing |
| Compze.TypeIdentifiers.Specifications | 1,543 | `Compze.Abstractions.EntityId`, as a sample mapped type, in 3 files. Compze.DependencyInjection and Compze.DependencyInjection.Microsoft, in `When_components_declare_the_type_mappings_they_require.cs`. Compze.Tests.Infrastructure.ConsumerProjects, for the analyzer's and the code fix's specifications | A sample type of its own; the DI fproj's packages; a copy of ConsumerProjects |

The core's other dependencies are Compze.Utilities' packages: Compze.Contracts directly, and Compze.SystemBX and
Compze.Threading through Compze.Internals.SystemBX, which it would then reference directly. Utilities is upstream of
both fprojs, so these stay as they are. The core maps one type of Compze.SystemBX, `ImmutableValueEqualityList<T>`, in
`SystemBXAssemblyTypeMapper`, as Compze.SystemBX can't reference the core.

## What Compze uses of the family's internals

**One interface:** `Compze.TypeIdentifiers._internal.ITypeMapListingItsMappedTypes`, its four members, which
Compze.Serialization.SystemTextJson's `TypesTheTypeMapLists` reads for System.Text.Json's polymorphism, through the
InternalsVisibleTo grant in `Compze.TypeIdentifiers.csproj`. A grant across fprojs makes every change to those
internals a breaking release for Compze, so it goes: the interface becomes public, or `ITypeMap` gets its members. Any
serializer that uses System.Text.Json's own polymorphism needs the same list, so it is a capability for every consumer,
not one for Compze alone.

Open for Magnus on topic
[Make the type map's list of its mapped types public?](cloyt:topic?id=288f1468caeb498191ad413f68b4da14), which
recommends `ITypeMap` itself offering the list, so that the serializer needs no cast to a second interface.

## The backends: what they use of Compze.Sql, and the ways out

What the 14 internal members do for them:

- **Connections to the domain database, from a pool of their own:** `IMsSqlConnectionPool.APoolOfItsOwn`, and its
  counterparts. The interner commits on its own, outside the ambient transaction, often inside a unit of work; from the
  units of work's pool, it would wait for a connection that only units of work waiting for its lock can give back.
  Compze.Sql's `ConnectionSource` opens the connections either from a configured connection string or through a DbPool
  that lends the database and never tells its connection string.
- **The write lock:** an application lock held by a database session, through `SessionScopedLock<TConnection>`, about 50
  lines: a session of a pool of its own, released before it goes back, and thrown away when its take, work or release
  failed.
- **Their tables:** `MsSqlSchemaContribution` and its counterparts add them to the database's single schema-creation batch,
  which `MsSqlSqlLayerSchemaManager` runs under an application lock before the database's first use, and which a DbPool
  test database takes to set up.
- **Command helpers:** `UseConnection`, `UseCommand`, `ReadRows`, `SetCommandText` and the typed parameter extensions.

Open for Magnus on topic
[Type id interning's SQL: its own code, or Compze.Sql as an fproj?](cloyt:topic?id=f7a333670b44466abce86a88e594b102).

### Recommended: the backends own their SQL

- **From the host they take one thing:** a way to open a connection to the database with settings they add, such as
  Application Name and Max Pool Size, in the driver's own types: `SqlConnection` and `SqlConnectionStringBuilder` for SQL
  Server. A connection string makes one, and so does a DbPool database, whose `IReservedDatabase<TConnection>` opens
  connections with settings already.
- **They publish their schema SQL,** for a host that creates its database's schema in one batch, as Compze does.
- **They hold their own lock and helpers:** a copy of `SessionScopedLock<TConnection>`'s logic, with the driver's
  `ClearPool` to throw a session away, and the few command helpers.
- **Compze keeps a few lines per engine:** its connection source as the opener, and their SQL in its schema batch.

### Why the interner's connections stay apart from the transaction's

Compze.Sql's `DbConnectionPool` runs everything one transaction does on one connection: a second would make the transaction
distributed, which .NET refuses without MSDTC, Windows' alone. The interner is the deliberate exception, asked about on topic
[On separate sql connections for typeid interning](cloyt:topic?id=9d1f3f3e3edf4b21b3e51ce8a581cb1c):

- **It never takes part in the transaction.** Every read and write of its runs with the ambient transaction suppressed, so
  what it interns commits on its own, also when the unit of work that needed it rolls back: `TypeIdInterner` relies on it,
  and `The_interner.cs` specifies it.
- **Its connections come from a pool of its own,** since `1a3297245` (2026-11-27): from the units of work's pool, MySQL's
  tevent store deadlocked, a unit of work holding a taggregate's lock waiting for a connection only the units of work
  waiting for that lock could give back.
- **Its session never waits for a business transaction's locks:** no SQL outside the interner names its tables, and no
  table has a foreign key to them.

The extracted backends keep both: they suppress the transaction, and open their connections with settings of their own,
which gives them a driver pool of their own. So the seam is "open a new connection with these settings", never "give me a
connection": a host's connection could be its transaction's, and the interner's writes would then roll back with the unit
of work.

### The other way: Compze's SQL plumbing as an fproj of its own

Compze.Sql.Common and its three engine sprojs, about 4,000 lines, with a public API for what a feature backend needs, which
the backends would build on as Compze's stores do. Much bigger: Compze's 12 other SQL backends use 13 to 36 of its internal
members each, and the plumbing depends on Compze.Internals.Logging (13 public members), Compze.Internals.SystemBX (13) and
Compze.Abstractions (`IConfigurationParameterProvider.GetString`). It would have to move before Compze.TypeIdentifiers could.
Its case: one SQL plumbing, instead of a copied lock and helpers in the interner.

## The specifications of interning

They run on Compze's database matrix: `test/Compze.Tests.Integration/Sql/TypeIdInterning/` and the two `The_interner.cs`,
the second through Compze's DocumentDb and units of work. In the new fproj they run on DbPool's packages directly, an
upstream fproj, on the three database servers, which its CI gets as DbPool's has. What Compze's own wiring does with the
interner, such as interning inside a unit of work that holds the database's only connection, stays specified in Compze.

## Outside the code

- **The analyzer in Compze's own code:** `Directory.Build.targets` gives every Compze sproj the analyzer and the code fix
  as project references. After the move, they come with the package.
- **Code policies:** Compze.Tests.CodePolicies references the analyzer, the code fix and both specification sprojs, and
  `AwaitThroughCafPolicy` names Compze.TypeIdentifiers.CodeFixes. The new fproj needs code policies of its own, as
  Compze.Utilities has Compze.Utilities.Tests.CodePolicies.
- **Compze.Tests.Infrastructure.ConsumerProjects,** 333 lines, which compiles consumer code for the analyzer's
  specifications, is shared with Compze.Teventive.Specifications. The new fproj takes a copy.
- **The website's "Type ids" page** is `src/Compze.TypeIdentifiers/_docs/`: `type-ids.md`, `type-ids.cs` and `toc.yml`.
  It is written as Compze's documentation ("Compze stores and sends the type of a value by the type's type id"), and the
  website builds from Compze's checkout. The page moves to a folder that stays in Compze.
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

1. **In Compze, a Compze release:** the type map's list of its types public; copies of the two `Assembly` helpers and of
   `TransactionScopeBX.Execute` in the family, whose core then references Compze.SystemBX and Compze.Threading directly;
   the backends on SQL of their own, with Compze's SQL wiring passing them its connection source and creating their tables;
   the interning specifications on DbPool directly, in a specification sproj of the family's; a sample type of the
   specifications' own in place of `Compze.Abstractions.EntityId`.
2. **`C-Export-ProjectsWithHistory`:** every sproj of the family, with its specifications.
3. **The new repository:** build, CI with the three database servers, publishing, the shared catalog, code policies and the
   ConsumerProjects copy; then its first release. Creating the GitHub repository, its deploy key and the nuget.org policy
   each need Magnus's go.
4. **`C-Replace-ProjectsWithPackages` in Compze:** the docs page to its new folder, and the analyzer's project references
   out of `Directory.Build.targets`.
