# Changelog

All notable changes to Compze.Serialization.Testing, named Compze.Serialization.SystemTextJson.Testing until 0.75.0-alpha, will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **Requires Compze.Internals.Contracts 0.9.0 instead of Compze.Contracts, which it replaces.** It is for Compze's internal use. If
  your code uses Compze.Contracts and got it only through this package, reference Compze.Contracts 0.8.0 yourself. The two work
  side by side.
- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.
- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts,** the only change in
  them. Raise those that you pin together with Compze's:
  - Compze.Internals.Serialization 0.81.0-alpha (was 0.80.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- **Each store's samples are now in a testing package of their own, and a specification declares its stores.** This package knows no
  store any more, so it brings none along. The samples already stored still read back: their files haven't changed. To upgrade:
  - **Reference the testing package of each store you use,** and add a `using` for its namespace, which is the package's name:
    Compze.Teventive.MemoryImageStateStore.Testing for `Snapshot`, Compze.Teventive.TeventStore.Testing for `Tevent`,
    Compze.Tessaging.Testing for `Tessage`, and Compze.DocumentDb.Testing for `Document`.
  - **Declare the stores where you create the samples,** in the new argument of `ISerializationSamples.FromFolder`:
    `stores => stores.MemoryImageStateStore().Tessaging()`.
  - **List a value for every declared store that persists a class.** An exactly-once tevent that a tevent store persists too is
    listed with both `Tevent` and `Tessage`. Listing it once was enough before, and left the other store's form of it unguarded.
  - **If you have samples of a store you don't have,** such as tevents without a tevent store, delete them and their listings. A stored
    sample of a store that isn't declared fails the check.
- **A store of your own can have samples too:** implement `ISampledStore` for it.
- **A snapshot known by its class's type id reads back even when none is listed by it,** since the store tells its snapshot type from
  the class.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- Requires Compze.SerializedData 0.4.0-alpha (was 0.3.0-alpha), whose `ISerializedDataMigrator` fails when the database records the
  version of an assembly that the migration's container doesn't map.

## 0.103.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.102.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.101.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.100.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.99.0-alpha

- **`ISerializationSamples.FromFolder` finds the assemblies of the stored classes in the type mappings, and no longer
  takes both.** An assembly missing from the list was overlooked in silence, and the classes stored from it went without
  samples. Now there are two methods:
  - `FromFolder(folder, declareTypes)` requires a value listed of each stored class in every assembly that
    `declareTypes` declares, Compze's own left out. Code that passed both arguments deletes the list of assemblies.
    Pass the method that the migration of your domain database declares its types with, so that no assembly it reads can
    be missing.
  - `FromFolder(folder, storedClassAssemblies)` is for snapshots known by a name of their class's own, with no type
    mappings. Code that passed no type mappings compiles unchanged.
- The check may now fail for a stored class in an assembly that was mapped and not listed. List a value of it, and commit
  the sample the check stores.

## 0.98.0-alpha

- **`ISerializationSamples.Tessage` takes an `IAtLeastOnceTessage`, and `AssertEachReadsBack` requires a value listed of
  each class that is one.** It took, and required, only `IExactlyOnceTessage`s, while an endpoint's inbox and outbox
  also store at-least-once tommands, and a migration of the domain database reads those too. So a member removed from
  one passed the check, and then stopped the migration.
  - Existing calls compile unchanged: every `IExactlyOnceTessage` is an `IAtLeastOnceTessage`.
  - The check now fails for each `IAtLeastOnceTommand` in the assemblies of the stored classes with no value listed.
    List one of each, and commit the samples the check stores.
  - The check looks only in the assemblies you name. Name each assembly that declares tommands your endpoints store.

## 0.97.0-alpha

- **Requires Compze.Threading 0.32.1 and the packages built on 0.32. Raise them all in one move.** Compze.Threading 0.32.0
  was a binary break: a package built on 0.31 fails at run time on 0.32 wherever it awaits through `caf()`, and NuGet
  doesn't warn of it. The set: Compze.Threading.Interprocess 0.33.2-alpha, Compze.DependencyInjection 0.73.0-alpha, the
  Compze.Internals.Sql packages 0.83.0-alpha, Compze.UnitOfWork 0.81.0-alpha, Compze.SerializedData 0.3.0-alpha,
  Compze.Internals.Logging 0.76.0-alpha and Compze.Internals.TransactionsBX 0.79.0-alpha, and in tests Compze.Must 0.21.0,
  Compze.Threading.Testing 0.30.0-alpha and Compze.DbPool 0.42.0-alpha with its service tool.
  Code that names what these renamed renames it:
  - Compze.Threading: `IProcessLock.FindLastHolderDescription()`, `IProcessLockFamily.CreateLock(lockName)`, `NewGlobal` and
    `NewLocal` on `IMutex`, `IAwaitableMutex`, `IProcessShared` and `IAwaitableProcessShared`, `LockTimeoutException`,
    `ConditionWaitTimeoutException`, `TestingTaskRunner.Create(timeout)`, and `IAwaitableMonitor.New()` for the removed
    `WithDefaultTimeout()`.
  - Compze.DependencyInjection: its four classes of extension members end in `MI` where they ended in `CE`.
  - Compze.DbPool: `IDbPool.GetDatabase`, `IReservedDatabase.ShareReservation` and `ShareReservationAsync`, and the pool
    factories `IDbPool.NewMsSql()`, `NewPgSql()` and `NewMySql()`.
  See the [Compze.Threading changelog](https://github.com/mlidbom/Compze.Threading/blob/Compze.Threading/v0.32.1/src/Compze.Threading/CHANGELOG.md#0320).

## 0.96.0-alpha

- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).

## 0.95.0-alpha

- **Requires Compze.TypeIdentifiers at 0.73.0-alpha, a breaking release of its.** An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`:
  `[assembly: AssemblyTypeMapper(typeof(TheMapper), IsExhaustive = true)]`. The analyzer and its code fix check the same
  types as before. Stored type ids are unchanged.
  See the [Compze.TypeIdentifiers changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.TypeIdentifiers/v0.73.0-alpha/src/Compze.TypeIdentifiers/CHANGELOG.md#0730-alpha).

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- **Renamed for standard terms, with no change in behavior:** `ISerializationSamples.In(folder, …)` →
  `ISerializationSamples.FromFolder(folder, …)`, and its parameter `assembliesOfTheStoredClasses` →
  `storedClassAssemblies`. The samples in the folder are read as before.

## 0.92.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.91.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.90.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- **Exception, log and diagnostic messages say the standard terms,** as the documentation now does: "stores" and
  "persists" for "keeps", "handling attempt" for "try", "rejects" for "refuses", "requests" for "asks", "responds" for
  "answers", "timeout" for "patience", "handover" for "hand-over". A specification that asserts on a message's text
  needs the new words. No behavior changed.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- **Samples now record the serialized data version of an assembly even when its mapper maps no types.**
  Declare that assembly in `ISerializationSamples.In`. The check reads an earlier sample with no recorded version
  for that assembly as version 0. If the sample was stored at a later version, record it in the sample first.

## 0.86.0-alpha

- **A sample that doesn't read back recommends Compze.SerializedData's declarations for what a domain database stores,**
  in the check's message and in the README: `[RenamedFrom("…", version: n)]` on a renamed member and
  `[RemovedMember("…", version: n)]` on a type a member was removed from, with the assembly's `SerializedDataVersion`
  raised to n and the domain database migrated as the build is deployed. It recommended `[JsonPropertyName]` and
  `[RemovedMembers]`, which still work, and which a snapshot that a memory image state store stores in JSON files keeps
  using, as no migration rewrites files: when a snapshot's sample doesn't read back, the message recommends both. compze.net's
  [Serialized data versions](https://compze.net/docs/serialized-data/serialized-data-versions.html) says more.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- **A sample records the serialized data versions it was stored at:** those that the build storing it declares with
  Compze.SerializedData's `SerializedDataVersionAttribute`, of the assemblies of the type map's types, as the file's
  `SerializedDataVersions`. A file without them was stored at version 0 of every assembly, as every sample stored until
  now was, and a build whose assemblies declare no version stores its samples as before.
- **A sample is read at the versions it was stored at,** and compared with what the store writes of it today: a member
  renamed or removed in a later version, as Compze.SerializedData's declarations say, is read as it was stored, and is no
  loss. A member renamed since a sample was stored holds a value in it under its current name, so it needs no other
  sample to guard it.
- **A sample stored at a version of an assembly below its `MinimumSupportedVersion`, or above the version the build
  declares, fails the check,** under "Stored at serialized data versions this build doesn't read". Below the minimum, the
  message says to delete the sample, with the declarations only it needed.
- **The failure lists the samples it stores under "Stored new",** where it said "Kept new".
- Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency.

## 0.81.0-alpha

- **Requires Compze.TypeIdentifiers 0.71.0-alpha (was 0.70.2-alpha), and Compze.Internals.TypeIdentifiers.Interning
  0.72.0-alpha (was 0.71.0-alpha),** where it uses the interner; the interner's SQL backends stay at 0.71.0-alpha. The
  interner requires the core's exact version, so an application that pins Compze.TypeIdentifiers or the interner
  raises the two together.

## 0.80.0-alpha

- **`Snapshot<TTaggregate, TSnapshot>(snapshot)`, with no name, lists a snapshot among its class's samples known by the
  class's TypeId,** so renaming the class, or the words of its domain, changes no sample. The class needs a mapping in
  an assembly declared to the samples, `types => types.MapTypesFromAssemblyContaining<VocabNote>()`; listing the
  snapshot of a class with none throws, naming it. The sample's file is named by the class's name.
  `Snapshot<TTaggregate, TSnapshot>("vocab", snapshot)` keeps knowing them by the name you give.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

## 0.76.0-alpha

- **Breaking: renamed to Compze.Serialization.Testing, from Compze.Serialization.SystemTextJson.Testing,** whose last
  release is 0.75.0-alpha, since Compze.Serialization.SystemTextJson is no more. Its namespace is
  `Compze.Serialization.Testing`: change your `using Compze.Serialization.SystemTextJson.Testing;`. Its API is as it was.
- **It writes each kind of value with the serializer of the store that keeps it,** and so depends on Compze.Tessaging,
  Compze.Teventive.TeventStore, Compze.Teventive.MemoryImageStateStore and Compze.DocumentDb.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.71.0-alpha

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.1-alpha

- **A stored member holds a value when any sample holds a value in it for its type, wherever the type sits.** The check
  of members that no sample holds a value in judged each member by its path, so a type held in two places, such as an
  image's text that a real image never has where the same type's text is filled elsewhere, had to be given a value it
  can't have. Values of collections and dictionaries behind an interface are now followed to their types too.

## 0.68.0-alpha

- **Breaking: `ISerializationSamples.In` takes the assemblies of the stored classes,** and the type declarations only of
  what the samples hold with a type id: `In(folder, assembliesOfTheStoredClasses, declareTypes)`, where `declareTypes`
  may be left out. The type map no longer decides where the check looks for the classes your stores keep, so a consumer
  that stores only snapshots, and has no type map, declares no type id strategy its production doesn't make. Change the
  one line: `In("SerializationSamples", types => types.MapTypesFromAssemblyContaining<VocabNote>())` becomes
  `In("SerializationSamples", [typeof(VocabNote).Assembly], types => types.MapTypesFromAssemblyContaining<VocabNote>())`,
  or, with nothing to declare, `In("SerializationSamples", [typeof(VocabNote).Assembly])`.
- **`AssertEachReadsBack` fails for a stored member that no sample of its class holds a value in,** and names it. A
  member holding null, `Option<T>.None` or an array with no items guards nothing. One sample may leave a member empty
  where another of the same class fills it. A member added later fails the check until the value you list fills it.

## 0.67.0-alpha

- **The first release: serialization samples, `ISerializationSamples`.** A consumer's specification lists a value of each
  shape its stores keep: taggregate snapshots, tevents, exactly-once tessages and documents. The check keeps the JSON
  Compze's stores write of each in a file, checked in, and reads every such sample back with each later build. It fails
  for a sample that no longer reads, one that loses a stored value when read and written again, and a class the stores
  keep with no value listed. So a stored member renamed without keeping its stored name, or a type id mapping removed,
  fails a specification before it ships.
