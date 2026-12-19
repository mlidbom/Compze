# Compze.TypeIdentifiers in an fproj of its own: what couples it to Compze

**Three small cuts free the type identity core, its analyzer and its code fix. The rest of the family hangs on Compze's
dependency injection and SQL plumbing, which stay in Compze, so it stays with them.** The core uses two public extension
properties of Compze.Internals.SystemBX, and Compze uses one internal interface of the core. Nothing else in the code
crosses the line. The real cost is not in the code: the core still changes together with Compze's serializer and stores,
and each such change would become two releases.

Asked on topic
[What would it take to get the type identifiers code into its own fproj?](cloyt:topic?id=16863a3ba4f14064aec104b00d6130ae),
investigated in pow [extracting-type-identifiers](pow:bd1eca5f888d4de4afcebba96264b1db). The move would follow
[the library extraction plan](strategic/library-extraction-plan.md), as DbPool's and the utilities' did.

Terms used here:

- **The core:** Compze.TypeIdentifiers, with Compze.TypeIdentifiers.Analyzers and Compze.TypeIdentifiers.CodeFixes, which
  its package carries in `analyzers/dotnet/cs`.
- **The family:** every sproj named `Compze.TypeIdentifiers*`.

Measured at `76f8677d5` (2026-12-19): the uses with `C-Get-AssemblyUses` over a Debug build, in both directions; the
project files; the commits with `git log` since 2026-10-01. No tests were run for this.

## What each sproj of the family uses of Compze

| Sproj | Lines of C# | What it uses of Compze | Moves? |
|---|---|---|---|
| Compze.TypeIdentifiers | 1,445 | Compze.Internals.SystemBX: `AssemblyBX.SimpleName` and `AssemblyBX.PublicKeyTokenString`, both public, in `TypeNameMapper.cs` and `TypesNoReaderCanBuild.cs` | Yes, with copies of the two |
| Compze.TypeIdentifiers.Analyzers | 448 | Nothing | Yes |
| Compze.TypeIdentifiers.CodeFixes | 338 | Nothing | Yes |
| Compze.TypeIdentifiers.Interning | 527 | Nothing of Compze's. Of the core: the internal `PersistedTypeSpelling.UsesRetiredTypeMapping` | The choice below |
| Compze.TypeIdentifiers.DependencyInjection | 106 | Compze.DependencyInjection: 10 public members | Stays: in the new fproj, it would make that fproj depend on Compze |
| Compze.TypeIdentifiers.Interning.MicrosoftSql, .MySql, .PostgreSql | 211–234 each | 14 internal members each of Compze.Sql.Common and Compze.Sql.MicrosoftSql, .MySql or .PostgreSql: the connection pools, `SessionScopedLock<TConnection>`, the schema managers and schema contributions, the command parameter extensions. Also Compze.DependencyInjection and `TransactionScopeBX` | Stay: they are adapters on Compze's SQL plumbing |
| Compze.TypeIdentifiers.InternalSpecifications | 1,158 | Nothing | Yes |
| Compze.TypeIdentifiers.Specifications | 1,543 | `Compze.Abstractions.EntityId`, as a sample mapped type, in 3 files. Compze.DependencyInjection and Compze.DependencyInjection.Microsoft, in `When_components_declare_the_type_mappings_they_require.cs`, the specification of Compze.TypeIdentifiers.DependencyInjection. Compze.Tests.Infrastructure.ConsumerProjects, for the analyzer's and the code fix's specifications | Yes: a sample type of its own, the DependencyInjection specification to a Compze test sproj, a copy of ConsumerProjects |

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

Within the family, Compze.TypeIdentifiers.Interning uses `PersistedTypeSpelling.UsesRetiredTypeMapping`. That is internal
to the new fproj if Interning moves, and another public member of the core if it stays.

## The choice: does Compze.TypeIdentifiers.Interning stay in Compze?

**Recommended: it stays, with its SQL backends.** It has no adapter and no specification outside Compze's SQL plumbing:
its three backends use Compze.Sql's internals, and its specifications run on Compze's database matrix, in
`test/Compze.Tests.Integration/Sql/TypeIdInterning/` and the two `The_interner.cs`. Of the changes that spanned both
sides, below, four were Interning alone, all with Compze's stores. Staying costs a public member of the core for the
retired-mapping test, and a package named `Compze.TypeIdentifiers.Interning` released from Compze, which a rename can fix
later.

**For moving it:** interning is type identity's own knowledge. It links every spelling of one type, through
reclassification and retired GUIDs, so the core's internals would stay internal. But it would move with no
specifications: the new fproj would need its own, on a persistence of its own such as one in memory, while the SQL
backends and their specifications stay in Compze, and a change to its port, `ITypeIdInternerPersistence`, would become
two releases.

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
- **Releases:** the package is released with all of Compze's at one version, and the release scripts count a change to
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
- **4 changed Interning alone,** with DocumentDb, the inbox and the memory image (`ca7868d4c`, `dc9077dd2`, `6eb0b62f3`,
  `ab3bcffd5`).

In an fproj of its own, each of the nine would have been a release of Compze.TypeIdentifiers before Compze could take it.

## The steps

As in [the library extraction plan](strategic/library-extraction-plan.md)'s "How a move is made":

1. **In Compze, a Compze release:** `ITypeMapListingItsMappedTypes` public; copies of the two `Assembly` helpers in the
   core, which then references Compze.SystemBX and Compze.Threading directly; the retired-mapping test public, if
   Interning stays; in the specifications, a sample type of their own, and the DependencyInjection specification moved
   to a Compze test sproj.
2. **`C-Export-ProjectsWithHistory`:** the core, both specification sprojs, and Interning if it moves.
3. **The new repository:** build, CI, publishing, the shared catalog, code policies and the ConsumerProjects copy; then
   its first release. Creating the GitHub repository, its deploy key and the nuget.org policy each need Magnus's go.
4. **`C-Replace-ProjectsWithPackages` in Compze:** the docs page to its new folder, and the analyzer's project references
   out of `Directory.Build.targets`.
