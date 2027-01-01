# Changelog

All notable changes to Compze.Teventive.MemoryImageStateStore will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Internals.Logging 0.79.0-alpha (was 0.78.0-alpha)
  - Compze.Internals.TransactionsBX 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.Tessaging.Abstractions 0.122.0-alpha (was 0.121.3-alpha)
- **If your own code uses Compze.Internals.Logging or Compze.Internals.TransactionsBX,** rebuild it. Some of their extension
  classes have new names, so an assembly that was built with an earlier version can throw a `TypeLoadException` at run time.
  Its source needs a change only where it names one of them. The changelogs of
  [Compze.Internals.Logging](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md)
  and
  [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
  list them.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
- **If you store data in SQL Server, MySQL or PostgreSQL, raise the SQL packages too, all together.** A mix of old and new
  can throw a `TypeLoadException` at run time, and the restore may give no warning. The changelog of the package for your
  database, such as Compze.Teventive.MemoryImageStateStore.MySql, lists them.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- **A taggregate's `Version` continues across loads,** where each load used to restore it at version 1. So of two versions of a
  taggregate the higher is the newer, also after a restart, and the `TaggregateVersion` of its tevents no longer repeats. What
  is stored already starts at version 1.
- **Each JSON file holds its taggregate's version,** as its first member: `"$version": 7`. What this means for you:
  - **Earlier versions of Compze can't load a file that holds a version.** To go back to one, first remove the
    `"$version"` line from each file.
  - **A file without a version still loads,** at version 1. It gets the version when its taggregate next changes, or when you
    call `IMemoryImageStateStore.WriteAllToStorage`, which writes every file.
  - **A change that is undone leaves the file changed,** since its version is higher. Version control then still lists it.
  - **The texts that `ITaggregateJsonFiles.GetFileText` returns hold the version too,** and `DeserializeTaggregate` restores the
    version that its text holds.
  - **A snapshot must be serialized as a JSON object with members.** A unit of work that changes a taggregate whose snapshot is
    another kind of value, such as a list or a string, now fails, naming the class. Give the class a snapshot type with members.
- **Each row in the tables holds its taggregate's version,** in a new column `Version`, which the store adds to an existing table
  when it first uses the database. You need to do nothing. SQL of your own that inserts a row without a version gets
  version 1.
- **`IMemoryImageStateStore.LoadFromStorage` loads each version as it is stored,** also when it is lower than the one in memory, as
  after another program set the files back to an older state. `StorageChanges.Changed` includes a taggregate whose version
  alone differs.

## 0.125.0-alpha

- **Fixed: a unit of work didn't say why it rolled back when the first publish on a new taggregate had failed,** and the code
  had caught the exception. The message was only `_id._assert().NotNull()`. Now it says that a publish failed, and on which
  class.
- Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha), which compares taggregates by type and id. Compze.Teventive's
  [changelog](https://github.com/mlidbom/Compze/blob/main/src/Compze.Teventive/CHANGELOG.md) describes the change.
- **Requires Compze.Tessaging.Abstractions 0.121.3-alpha (was 0.121.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes the bugs it
  fixes, in connecting endpoints and in publishing tevents to other endpoints. Two changes may need something from you:
  - **The texts of its exceptions and log messages are reworded.** If your code, your tests or a log monitor look for one,
    check it.
  - **Publishing a tevent to other endpoints can require a type mapping that it didn't require before.** The exception names
    the type to map.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.

## 0.124.0-alpha

- **A taggregate class that is only `IAsyncDisposable` can no longer be declared with a registration,** as an `IDisposable`
  one already couldn't. The container held every instance of such a class that the store built until the container was
  disposed.
- **The documentation of `ITaggregateClassesBuilder.Taggregate(registration)` no longer advises against reading other
  taggregates.** It says how: the taggregate takes the `ITaggregateStoreReader` in its constructor and holds an
  `ITaggregateReference` to the other taggregate, not an instance.

## 0.123.0-alpha

- **One store can persist some taggregate classes in the domain database and others in JSON files.** It is still one memory
  image: `IMemoryImageStateStore.ConsistentRead` reads every class from one committed state, and reading, changing and indexing
  taggregates is the same whichever storage holds them.
  - **A unit of work that changes classes of both is rejected,** and rolls back, unless the files declare
    `AllowNonAtomicCommitsWithDatabase()`. The database then commits first, and the files after it, so a crash between the two
    loses the files' change. A power loss can lose the files' changes of the last moments before it.
  - [Stored in both](https://compze.net/Compze/Teventive/Taggregates/_docs/the-memory-image-state-store.html#stored-in-both) has an example.
- **Breaking: each class is declared where it is persisted.** What is stored is unchanged, and so is the code that reads and
  changes taggregates. Code that composes a store no longer compiles, and changes like this:

  ```csharp
  // Before
  registrar.MemoryImageStateStore(store => store
     .Taggregate(dependencies => new Vocab(dependencies))
     .Index<Vocab, string>(vocab => [vocab.Question])
     .StoreInDomainDatabase(rows => rows.UseMemoryPackCache(cacheFolder)));

  registrar.MemoryImageStateStore(store => store
     .Taggregate(dependencies => new Vocab(dependencies))
     .StoreInJsonFiles(folder, files => files.UseFolder<Vocab>("vocab")));

  // Now
  registrar.MemoryImageStateStore(store => store
     .StoreInDomainDatabase(database => database
        .UseMemoryPackCache(cacheFolder)
        .Taggregate(dependencies => new Vocab(dependencies))
        .Index<Vocab, string>(vocab => [vocab.Question])));

  registrar.MemoryImageStateStore(store => store
     .StoreInJsonFiles(folder, files => files
        .Taggregate(dependencies => new Vocab(dependencies), folder: "vocab")));
  ```

  - **`MemoryImageStateStoreBuilder.Taggregate` and `Index` are gone.** `TaggregateRowsBuilder` and `TaggregateFilesBuilder` have
    them, and share the new interface `ITaggregateClassesBuilder`. A method that declares some of an application's classes, such
    as `static MemoryImageStateStoreBuilder RegisterVocabs(this MemoryImageStateStoreBuilder store)`, takes and returns
    `ITaggregateClassesBuilder` instead, and then works for every storage, and in memory only.
  - **`TaggregateFilesBuilder.UseFolder<Vocab>("vocab")` is gone.** The folder is an argument of `Taggregate`. Without it, the
    folder is named by the class's GUID, as with `UseFolder<Vocab>()`.
  - **A store that persists nothing says so,** with the new `HoldInMemoryOnly`:
    `store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies => new Vocab(dependencies)))`. A store that declares no
    storage held its taggregates in memory only. Now it is rejected where it is composed.
  - **An index is declared beside a class it files.** One declared in a storage that persists no such class is rejected.

## 0.122.0-alpha

- **Requires Compze.Tessaging.Abstractions 0.121.0-alpha (was 0.120.0-alpha).** Nothing else changed in this package.
- **Upgrade all of an application's processes together.** Compze.Tessaging 0.121.0-alpha changes what the processes send each
  other, so a process that has it can't call one that has 0.120.0-alpha or earlier, nor be called by it. Such a call fails
  with a `TessageNotExecutedException`, and exactly-once tessages wait in the outbox. What is stored is unchanged, and so
  is Compze.Tessaging's public API.
- **An endpoint that stops normally no longer loses any call.** A tommand posted just as another endpoint finished its stop
  could fail with a `TessageOutcomeUnknownException`. Now the endpoint finishes and answers what had arrived when its stop
  began, and every later call waits for its next process.
  [Calls during a restart](https://compze.net/docs/tessaging/readiness-and-waiting-sends.html#calls-during-a-restart) says
  what a caller can rely on, and Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

## 0.121.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.DependencyInjection 0.76.0-alpha (was 0.75.0-alpha)
  - Compze.Internals.TransactionsBX 0.82.0-alpha (was 0.81.0-alpha)
  - Compze.Tessaging.Abstractions 0.120.0-alpha (was 0.119.0-alpha)
- **Async work passed to a synchronous unit of work, scope or transaction no longer compiles,** with the new versions of the
  packages that have those methods, which come with this one. Such a call could commit the transaction or end the scope while
  the work was still running, and when the work then failed, nothing rolled back. The compile error, CS0619, names the async
  form to use. Call that form, and await it. Code that still compiles runs as before.

  ```csharp
  // No longer compiles
  scopeFactory.ExecuteUnitOfWork(async unitOfWork => await RegisterAsync(unitOfWork));

  // Use this
  await scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await RegisterAsync(unitOfWork));
  ```

  These methods refuse it. Their packages' changelogs have the details, such as what to do with a `ValueTask`, or with a
  documentation comment that now gives the warning CS0419, that its `cref` is ambiguous:
  - `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`, in
    [Compze.UnitOfWork](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.UnitOfWork/CHANGELOG.md)
  - `IScopeFactoryMI.ExecuteInIsolatedScope`, in
    [Compze.DependencyInjection](https://github.com/mlidbom/Compze.DependencyInjection/blob/main/src/Compze.DependencyInjection/CHANGELOG.md)
  - `TransactionScopeBX.Execute` and `TransactionScopeBX.SuppressAmbient`, in
    [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and
  new gives the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Tessaging and the packages released with it, all at 0.120.0-alpha: Compze.Tessaging.Abstractions,
    Compze.Tessaging.MicrosoftSql, Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing,
    Compze.Hosting and Compze.Hosting.Testing. They bring a fix too: a `TypermediaClient` no longer logs a warning when it
    gives up opening a connection. Compze.Tessaging's
    [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.76.0-alpha, which require exactly
    Compze.DependencyInjection 0.76.0-alpha
  - Compze.UnitOfWork and Compze.Internals.UnitOfWork, both at 0.84.0-alpha

## 0.120.0-alpha

- **Requires Compze.Tessaging.Abstractions 0.119.0-alpha (was 0.118.0-alpha).** Nothing else changed in this package.
- **Compze.Tessaging 0.119.0-alpha has a breaking change that the compiler doesn't point out:** a tuery or typermedia
  tommand whose endpoint is known but down throws the new `HandlerUnavailableException`, where it threw a
  `NoHandlerForTypermediaTypeException`. If your code catches `NoHandlerForTypermediaTypeException` because an endpoint
  can be down, catch `HandlerUnavailableException` too. You need both, since a caller that has never discovered the
  endpoint still gets the first. Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

## 0.119.0-alpha

- **Requires Compze.Tessaging.Abstractions 0.118.0-alpha (was 0.117.0-alpha).** Nothing else changed in this package.
- **Compze.Tessaging 0.118.0-alpha has breaking changes, above all if you use a `TypermediaClient`:** it finds the
  endpoints that it calls through a registry, and waits for them. Its
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) says what to
  change in your code.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

## 0.118.0-alpha

- **This package no longer brings in Compze.Contracts.** If your code uses Compze.Contracts and got it only through this package,
  reference Compze.Contracts 0.8.0 yourself, or move your code to Compze.Internals.Contracts, whose
  [changelog](https://github.com/mlidbom/Compze.Utilities/blob/main/src/Compze.Internals.Contracts/CHANGELOG.md) says how. The two work
  side by side.
- **The assertion exceptions that Compze.Threading and Compze.DependencyInjection throw change type,** as those of Compze's own
  packages did in 0.114.0-alpha. Code that names the old `StateAssertionFailedException` or `ArgumentAssertionFailedException`, those of
  `Compze.Contracts.Exceptions`, may still compile, but a `catch` of one catches nothing. Name `InvalidOperationException`
  for the first and `ArgumentException` for the second, from which the old and the new derive alike.
- **Requires newer versions of the packages that Compze's other repositories release.** Raise those that you pin together with
  Compze's:
  - Compze.Threading 0.33.0 (was 0.32.1)
  - Compze.Threading.Interprocess 0.34.0-alpha (was 0.33.2-alpha)
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.Tessaging.Abstractions 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.Logging 0.78.0-alpha (was 0.77.0-alpha)
  - Compze.Internals.Serialization 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.TransactionsBX 0.81.0-alpha (was 0.80.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Tessaging and the packages released with it, all at 0.117.0-alpha: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
    Compze.Hosting.Testing
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.75.0-alpha, which require exactly
    Compze.DependencyInjection 0.75.0-alpha

## 0.117.0-alpha

- **Compze.Tessaging.Abstractions has versions of its own now.** It is released from [Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging), with the other
  Compze.Tessaging.* packages, Compze.Hosting and Compze.Hosting.Testing, and no longer with Compze. This package requires it at 0.116.0-alpha or
  later, where it required exactly its own version. Nothing changes in your code: the package ids and namespaces stay. If one version in
  your build sets all of Compze's packages, give those packages a version of their own.

## 0.116.0-alpha

- **The package Compze.Teventive.MemoryImageStateStore.Testing is gone:** Compze.Serialization.Testing replaces it. It lists a snapshot with `Sample(snapshot, storedAs: typeof(TheTaggregate))`. Its last release is 0.115.0-alpha. The
  [changelog of Compze.Serialization.Testing](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Serialization.Testing/CHANGELOG.md)
  says how to upgrade. The samples you have stored still read back.
- **Requires Compze.Internals.Serialization 0.116.0-alpha (was 0.81.0-alpha).** Raise the two together where you pin both: a mix fails.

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
  - Compze.Abstractions 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.Logging 0.77.0-alpha (was 0.76.0-alpha)
  - Compze.Internals.Serialization 0.81.0-alpha (was 0.80.0-alpha)
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  their code unchanged. Compze.Teventive's changelog says how to raise them.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.98.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- **Breaking change for compiled consumers: `TaggregateFilesBuilderTestingCE` is `TaggregateFilesBuilderTestingExtensions`.**
  Rebuild against this version. Code that calls `UseInMemoryFileSystem()` as a member needs no change.
- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).

## 0.95.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.72.0-alpha.** Rebuild consumers against the new
  version. `ContainerBuilder.Build`, `MicrosoftContainerBuilder.Build` and `AutofacContainerBuilder.Build` return
  `IDependencyInjectionContainer`. Code that named `MicrosoftContainer`, `AutofacContainer` or
  `DependencyInjectionContainer`, which are internal now, names `IDependencyInjectionContainer` instead. Code that named
  `ServiceResolver` or `ScopeResolver` depends on `IServiceResolver` or `IScopeResolver`. The interfaces
  `IMicrosoftBuilderInternals`, `IMicrosoftContainerInternals`, `IAutofacBuilderInternals` and
  `IAutofacContainerInternals` are gone.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.72.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0720-alpha).

## 0.91.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.71.0-alpha.** Rebuild consumers against the new
  version. Resolve components and sets through `container.RootResolver` or `scope.Resolver`. Use
  `container.ScopeFactory.BeginScope()` and `container.ScopeFactory.ExecuteInIsolatedScope(...)` to start scopes.
  Pass the corresponding property wherever code expects `Abstractions.IRootResolver` or `Abstractions.IScopeFactory`.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.71.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0710-alpha).

## 0.90.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage` → `WaitForStorageRelease`, and its
    parameter `atMost` → `timeout`
  - The parameter `atMost` of `MemoryImageStateStoreBuilder.LoadOnThreads` → `maxThreads`
  - The parameter `folderWith` of `MemoryImageStateStoreBuilder.StoreInJsonFiles<TService>` → `getFolder`
  - The parameter `keysOf` of `MemoryImageStateStoreBuilder.Index` → `getKeys`
  - `TaggregateFilesBuilder.FolderOf` → `UseFolder`
  - `Testing.TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory` → `UseInMemoryFileSystem`, and the parameter `files`
    of its overload → `fileSystem`
  - `ITaggregateJsonFiles.FileTextOf` → `GetFileText`
  - `ITaggregateJsonFiles.TaggregateFromFileText` → `DeserializeTaggregate`
  - `TaggregateOfAFile` → `TaggregateFileIdentity`
  - `ITaggregateTables.RunHoldingTheTablesAsync` → `RunWithTablesLockedAsync`, both overloads, and their parameter
    `waitingAtMost` → `timeout`
  - `ChangesFoundInStorage` → `StorageChanges`
  - The parameter `changeTheStorageFirst` of `IMemoryImageStateStore.LoadFromStorage` → `beforeLoad`
  - `Testing.IFileSystemInMemory` → `Testing.IInMemoryFileSystem`
- **The message that says how to name a class's folder says `UseFolder`.**

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `MemoryImageStateStoreBuilder.StoredInJsonFiles` → `StoreInJsonFiles`
  - `MemoryImageStateStoreBuilder.StoredInTheDomainDatabase` → `StoreInDomainDatabase`
  - `MemoryImageStateStoreBuilder.LoadingOnThreads` → `LoadOnThreads`
  - `TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase` → `AllowNonAtomicCommitsWithDatabase`
  - `ITaggregateJsonFiles.PathOf` → `GetPath`
  - `ITaggregateJsonFiles.TaggregateWhoseFileIs` → `FindTaggregate`
  - `Testing.IFileSystemInMemory.RestartTheMachine` → `RestartMachine`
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
- **The serializer now honours renames and removals in an assembly in the type map even when its mapper maps
  no types.** It previously rejected those declarations.
- **Check stored data before migrating.** If the database has no recorded version for such an assembly, migration
  reads its data as version 0. Reading newer data as version 0 can silently change values. Verify the source
  version and, if it is newer, record it in the database before migrating.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- **Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency:** what an application declares about its serialized data. The store's serializer refuses an invalid
  declaration, made with Compze.SerializedData's attributes, as it first serializes the type, with a message that says
  what to correct, and otherwise serializes as before: the declarations take effect only in a migration, which a later
  release brings.

## 0.81.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- **Breaking: a store kept in tables holds each row's class by the class's `TypeId`, and `TaggregateRowsBuilder.ClassNamed`
  is gone.** A class's rows are read whatever the class is renamed to or moved to, with no name declared for it.
  - Map each taggregate class the store keeps in tables, as you map your tevents: `map.Map<User>("<a GUID of its own>")`.
    A class with no mapping makes the store's first use throw, naming the class.
  - Delete your `ClassNamed` calls. `StoredInTheDomainDatabase()` now takes no argument unless you declare a cache:
    `StoredInTheDomainDatabase(rows => rows.StartingFromAMemoryPackCache(folder))`.
  - Tables an earlier version wrote must be converted before this version starts on them: rename the column
    `ClassName` of `MemoryImageStateStoreTaggregate` to `TypeId`, and replace each row's class name with its class's
    `TypeId` as the type map writes it, `ITypeMap.GetId(typeof(User)).CanonicalString`, such as
    `b9d058e1-dcf9-4657-9a1e-e4f38da826d0, 0`. Without the conversion, the store's first load fails on the missing column.
  - The load cache of a store kept in tables names each class's file by the class's `TypeId`, so its first start
    after the upgrade reads every row once, and writes the cache anew. Delete the files the earlier version left in
    the cache's folder.
- **A store kept in files can keep a class's files in the folder named by the GUID the type map maps the class to:**
  `FolderOf<User>()`, with no name. So renaming or moving the class changes no path. The store declares the class's
  assembly to the type map itself, and a class mapped to no GUID of its own makes the store's first use throw, naming it.
  `FolderOf<User>("users")` keeps a folder of the name you give.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- Requires Compze.DependencyInjection 0.70.0-alpha (previously 0.69.2-alpha). Upgrade any DI adapters to the same version.
  At shutdown the container reports failures of asynchronous scope cleanup it accepted. If cleanup fails after
  the container stops accepting it, DI rethrows the exception on the thread pool, which normally ends the process.
  Compze.DependencyInjection.ComponentSetExclusivityGuard is now internal.

## 0.76.0-alpha

- **Breaking: the store serializes its snapshots with nothing declared.** Delete `SystemTextJsonTaggregateSnapshotSerializer()`
  from your container's composition: it is gone.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- A unit of work that holds a database connection and then writes the store's files is refused, as before, by a message that
  names the store's folder and `AcceptingNonAtomicCommitsWithADatabase()`, and says the transaction holds another durable
  resource, such as a database connection. When the connection joins after the files, the refusal is the connection's: the
  transaction holds a durable resource already.
- **A store kept in the domain database's tables measures its first load's wait for another memory image to release them
  on the container's clock,** the `TimeProvider` registered in it, rather than in real time. A test that registers a
  `FakeTimeProvider` and doesn't advance it no longer sees that wait time out.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.
- **A store kept in the domain database's tables pings the session holding its lock on the tables every 30 seconds on the
  container's clock,** the `TimeProvider` registered in it, rather than in real time. A test that registers a
  `FakeTimeProvider` brings the next ping on by advancing it.

## 0.71.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- **A taggregate class whose registration takes a scoped service now fails when the store first restores an instance of it,**
  with the container's own error, rather than when the container is built. So does a service that `StoredInJsonFiles`
  finds the folder with, when it is scoped. The store resolves both from the container's root, which refuses a scoped
  service.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- **Breaking.** Dispose a container that has created a memory image state store with `await using` or
  `IAsyncDisposable.DisposeAsync`, including for files and in-memory stores. Synchronous disposal throws before
  releasing anything. Disposal awaits outstanding loads and prepared writes before releasing the storage lock.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.28.0-alpha

- **Breaking change in the testing API.** The in-memory file system uses the creating container's `TimeProvider`.
  Replace `files.LetTimePass(duration)` with `clock.Advance(duration)` on a registered `FakeTimeProvider`.
  Reusing those files in a second store retains that clock. Writes still get distinct timestamps while time stands still.
  Recovery of real files continues to compare the operating system's file timestamps against system time.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0), Compze.Threading.Interprocess 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.25.1-alpha (was 0.25.0-alpha), Compze.Teventive 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.27.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.27.0-alpha

- **Breaking: built against the packages that mark a bux BX, not CE:** BX marks a bux, our word for beautifying,
  simplifying extensions for another library. They are Compze.Internals.SystemBX 0.37.0-internal, which was
  Compze.Internals.SystemCE, and Compze.SystemBX 0.5.0-beta, which was Compze.SystemCE, with Compze.Unit 0.8.0 and the
  Threading family 0.29.0, released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). What code
  of yours that uses them renames:
  - `using Compze.SystemCE;` for `Unit` becomes `using Compze;`, needed only outside a namespace under `Compze`, and
    `using static Compze.SystemCE.UnitStatics;` becomes `using static Compze.UnitStatics;`.
  - The namespaces `Compze.SystemCE` and `Compze.Internals.SystemCE` become `Compze.SystemBX` and
    `Compze.Internals.SystemBX`, and each `CE` below them `BX`, such as `Compze.Internals.SystemBX.LinqBX`.
  - Their classes' `CE` becomes `BX`: `LazyCE` is `LazyBX`, `StringCE` is `StringBX`, and so on; `IAsyncLockCE` is `IAsyncLock`.
  Their changelogs list each.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.Tessaging.Abstractions 0.27.0-alpha (was 0.26.1-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Threading.Interprocess 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Teventive 0.32.0-alpha (was 0.31.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.4-alpha

- **A store kept in the domain database writes an asynchronous unit of work's rows asynchronously, just before it
  commits.** It wrote them with synchronous commands as the unit of work's transaction prepared, holding the caller's
  thread through the writes and the commit, so callers that awaited several such units of work together had them one
  after another.
  - **A unit of work that `ExecuteUnitOfWorkAsync` runs** awaits the writes just before it commits, holding no thread
    while they wait for the database. The rows are written in its transaction, and commit or roll back with it, as before.
  - **A synchronous unit of work, or one that a caller's own `TransactionScope` commits,** still writes them as its
    transaction prepares.
  - **A store kept in files** still writes as the unit of work's transaction prepares.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.2-alpha (was 0.31.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.1-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.0-alpha (was 0.30.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.30.1-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.0-alpha

- Compze.Threading.Interprocess now releases independently. Its 0.28.0-alpha release requires exactly Compze.Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Tessaging.Abstractions 0.26.0-alpha (was 0.25.0-alpha), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Threading.Interprocess 0.28.0-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Teventive 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.Tessaging.Abstractions 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Teventive 0.29.0-alpha (was 0.28.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.2-alpha

- **A memory image refused the domain database's tables names the database they are in, and its server,** as a connection to the database names them, so that whoever reads the refusal can go straight to that server's live locks: "The memory image state store kept in the tables of the domain database Orders on server DBSERVER1 is held by another, …". A batch refused the tables, by `ITaggregateTables.RunHoldingTheTablesAsync`, names them the same way. Both refusals said only "the domain database's tables". Neither names the connection string, nor anything else of it, such as a password.

## 0.24.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.28.1-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Tessaging.Abstractions 0.24.0-alpha (was 0.23.0-alpha), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha), Compze.Threading.Interprocess 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Teventive 0.28.0-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.23.0-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- **A get for update stops waiting for a taggregate another unit of work holds when the caller's token is cancelled,** as Compze.Teventive's taggregate stores now promise, with an `OperationCanceledException` that carries the token.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **Breaking: a typed lookup of an id the store holds as another class finds nothing, where it threw,** as Compze.Teventive's taggregate stores now promise. Getting such an id for update copies nothing, and takes the id's lock, as for an id the store doesn't hold.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.1-alpha

- **A store kept in the domain database's tables no longer waits, at its first load inside a unit of work, for a connection only other units of work can give back:** the load reads on a connection pool of its own on the database, which the server shows as "Compze memory image loads", in the SQL layer packages' versions this version requires. It read on the pool units of work hold their transactions' connections from, in a transaction of its own, so a first load inside a unit of work waited for a second connection until the pool timed out: at once with a pool of one connection, and under load with any.
- **A first load refused the tables inside a unit of work throws the refusal naming the memory image that holds them,** where it failed with the driver's pool timeout: the process locks of Compze.Sql.Common read the holder on a session of their own pool now.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Tessaging.Abstractions 0.21.0-alpha (was 0.20.1-alpha), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha), Compze.Threading.Interprocess 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Teventive 0.24.0-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.8-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.1-alpha (was 0.20.0-alpha), Compze.Teventive 0.23.2-alpha (was 0.23.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.23.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.6-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.23.0-alpha (was 0.22.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha), Compze.Teventive 0.22.2-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.25.0-internal), Compze.Tessaging.Abstractions 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.25.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.19.1-alpha (was 0.19.0-alpha), Compze.Teventive 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **New: `ITaggregateTables.RunHoldingTheTablesAsync<TResult>(purpose, waitingAtMost, batch)` returns what its batch returns,** such as what a conversion of the rows did, once the tables are released: a caller no longer keeps the batch's result in a variable of its own. Otherwise it holds the tables as the overload whose batch returns nothing does.

## 0.19.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Tessaging.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.Threading.Interprocess 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Teventive 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.1-alpha

- **A load of no more taggregates than one loading thread takes at a time files them in its indexes on the thread that loads,** as it already ran their key functions there, rather than starting a thread for each index after the first. In Compze's measurement on a machine of 16 cores, a reload of 10 notes in 18 indexes like JAStudio's cost 0.83 ms of processor time instead of 7.0 ms, and took 0.84 ms instead of 2.8 ms. A larger load files its indexes on its threads, as before.

## 0.18.0-alpha

- **New: `ITaggregateTables.RunHoldingTheTablesAsync(purpose, waitingAtMost, batch)` holds a store's tables in the domain database for a batch of the consumer's own,** such as renaming the name a class is declared with in the rows, and runs it on the database session that holds them: meanwhile no memory image loads the tables, in any process. Each database's SQL layer registers `ITaggregateTables`, so a program that composes only the domain database and the SQL layer holds the tables, with no store and none of the application's taggregate classes. It takes the lock a memory image's first load takes, and records the purpose as the holder, so a first load refused meanwhile names it. It waits at most `waitingAtMost` for the holder, then throws a `TimeoutException` that names the holder, and runs nothing. The connection is the driver's own and takes no part in an ambient transaction. The session is ended after the batch, also when the batch throws, and the batch's exception comes out of the call. Taking the tables also stops a memory image whose session holding them died, and that hasn't noticed yet, from writing them.
- **A first load refused the storage says that the store "is held by another",** no longer that it "is used by another memory image": a batch may hold a store's tables too. The holder it names says what for.
- **`IMemoryImageStateStore.ConsistentRead`'s documentation warns against taking, inside the callback, a lock that a unit of work may hold while it commits:** the commit waits for the read to end, the read waits for the lock the committing thread holds, and after the lock timeout the process stops.

## 0.17.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha), Compze.Teventive 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.17.1-alpha (was 0.17.0-alpha), Compze.Teventive 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Breaking: the factory a class is declared with is handed the container's `TaggregateDependencies`:** `store.Taggregate(dependencies => new Vocab(dependencies))`. A class declared by a registration takes them as any other service: `TrackedTransient.For<Vocab>().CreatedBy((TaggregateDependencies dependencies, Dictionary dictionary) => new Vocab(dependencies, dictionary))`. The store builds every instance by the declaration, those a unit of work creates included.
- **A unit of work creates a taggregate with `ITaggregateStoreUpdater.Create<TTaggregate>()`,** which replaces `Add`: see Compze.Teventive's changelog.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.Tessaging.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.Teventive 0.17.0-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **A load builds the indexes on its loading threads too,** no longer on the thread that loads alone: the key functions run for many taggregates at once, each taggregate's for every index of its class, and then the indexes file the taggregates under their keys, many indexes at once. A reload builds them the same way. In Compze's measurement on a machine of 16 cores, 80,000 notes in 18 indexes like JAStudio's loaded from their files in 2.10 s instead of 3.35 s: building the indexes took about 0.4 s instead of about 1.7 s.
- **Breaking for an index key function that shares mutable state:** a load now runs a key function for many taggregates at the same time, as it runs their restores. Whatever its runs share, such as a cache of its own, must be thread safe. A key function that only reads its taggregate's state, as the documentation has always asked, needs no change.

## 0.15.0-alpha

- **A store kept in tables can start from a load cache:** a package of its own plugs one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's `rows.StartingFromAMemoryPackCache(folder)`. A start then reads each row's id and the hash of its snapshot, takes from the cache each snapshot it holds with that hash, and reads only the other rows. The database computes each row's hash whenever the row is written, whatever writes it, so a row restored from a backup or changed by hand is read, never taken from the cache as it was. In Compze's measurement of a store of 8,400 rows in PostgreSQL, about 42 M characters of JSON, loaded on 16 cores, a start from a cache holding every row took 0.20 s instead of 0.57 s over the network, and 0.31 s instead of 0.65 s from a database on the same machine, and one missing the 100 rows changed since it was written 0.24 s and 0.43 s. A start whose cache holds nothing reads every row and writes the cache: 0.63 s and 0.76 s.
- **A store kept in tables deserializes and restores each row as it arrives,** on the loading threads, while the rest are still being read, rather than once the last row is read.

## 0.14.0-alpha

- **A load runs on as many threads as the machine has physical processor cores:** reading the files or rows, deserializing each snapshot and restoring each taggregate, whether the store is kept in files or in tables. In Compze's measurement on a machine of 16 cores, a store of JAStudio's 80,000 notes loaded from its files in 2.3 s instead of 4.4 s, and from its MemoryPack cache in 0.90 s instead of 1.16 s, and a store of 8,400 rows in PostgreSQL in 1.05 s instead of 1.34 s. More threads than physical cores, on the hyperthreads, made no load faster. The indexes are built on the thread that loads, as before.
- **Breaking for a taggregate whose restore shares mutable state:** a load now restores many taggregates at the same time, so the function that builds an empty instance, the class's constructor and `RestoreFrom` run for different taggregates at once. Whatever they share with each other, such as a cache in a static field or in a service, must be thread safe. A restore that touches only its own taggregate's state needs no change.
- **`MemoryImageStateStoreBuilder.LoadingOnThreads(int atMost)`** has each load run on at most that many threads, the thread that loads included: fewer for an application that shares its machine with work a burst of load at its start would slow, down to 1, which loads on the thread that loads alone. Fewer than 1, or a second declaration, is refused.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **A start after a power loss or a system crash no longer trusts the load cache, if a store was open on the files:** a store kept in files now keeps a marker in its own folder while it is open, `.state-store/memory-image-state-store.open`. A start that finds the marker left from before the machine last started reads every file once, rather than trust a load cache such as `StartingFromAMemoryPackCache()`'s, which compares only each file's length and last write time: a power loss can tear a file and keep both. A torn file then fails the start, naming the file, instead of hiding behind the cache, where version control could commit it. A store that holds a file written in the minute before it closes keeps the marker as it closes, since the file may not be on the disk yet. After a crash of the process alone, which tears nothing, the cache is trusted as before.
- **A journal torn by a power loss or a system crash fails the start with a message that names it,** says that its commit may be partly done, and says what to do: restore the store's files from version control if they are in it, and delete the journal. It failed with a bare JSON error.
- **The documentation says what a commit to the files survives:** a crash of the process, yes; a power loss or a system crash, not necessarily, since nothing is flushed to the disk, and a torn journal or file then fails the next start loudly. `StoredInJsonFiles` says so.
- **Specifications can start a store again on the same files in memory:** `OnAFileSystemInMemory(IFileSystemInMemory)` puts a store on another container's file system in memory, `IFileSystemInMemory.RestartTheMachine()` has the next store start as after a power loss or a system crash, `LetTimePass` moves the files' clock on, and `GetLastWriteTimeUtc` and `SetLastWriteTimeUtc` change a file behind the store while keeping its last write time.

## 0.12.0-alpha

- **A store kept in the domain database's tables can no longer commit after it has lost its lock on them,** and so can no longer overwrite the rows of the memory image that took the tables over. When the database session holding the lock ended while the process lived, as on a dropped connection, a database restart or an administrator ending the session, the store went on committing until its keepalive noticed, up to about 30 seconds, while another memory image could already have taken the tables and loaded them: the two overwrote each other's rows unnoticed. Now taking the tables advances an ownership generation in the database, and each writing transaction checks it under a shared lock that lasts until the transaction ends. Once another memory image has taken the tables, this one's units of work, deletes included, and `WriteAllToStorage` fail. The new memory image's first load waits for the writes already admitted, and includes what they committed. The check costs each commit a little work on the database server, though no extra round trip: in Compze's measurement of one-row commits against a database on the same machine, about 15% fewer commits per second on SQL Server and PostgreSQL (about 0.15 to 0.25 ms per commit), and no measurable change on MySQL.
- **Upgrading from an earlier version: shut down the memory image of the earlier version before starting one of this version on the same tables.** The earlier version doesn't check the ownership generation, so nothing stops its writes during a handover between the two.

## 0.11.0-alpha

- **A store kept in the domain database's tables no longer loses a commit whose outcome is in doubt,** as when the connection to the database breaks while the database acknowledges the commit. The store kept the state from before the unit of work, and its next commit of the same taggregate could overwrite the committed row, losing that commit unnoticed. Now the store stops serving its state before the unit of work releases its taggregates' locks. The first use once no unit of work is open in the store reloads the committed rows and rebuilds the indexes; a use before that throws. A reload that fails leaves the store stopped, and a later use tries again.
- **Each load from the tables waits for writes the database is still committing:** it reads in a transaction of its own, under a shared lock on the table, so it can't miss a commit still completing on the database server. A unit of work's commit runs the same SQL as before.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha), Compze.Teventive 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Compze.Threading.Interprocess 0.20.0-alpha changes the file an interprocess object keeps, which this package keeps none of: the process locks it takes are as before. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Tessaging.Abstractions 0.15.0-alpha (was 0.14.1-alpha), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.Threading.Interprocess 0.20.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Teventive 0.16.0-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.9-alpha

- **Keeps taggregates in the tables of a SQL Server, PostgreSQL or MySQL domain database, or in files.** Compze dropped SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Compze.Teventive.MemoryImageStateStore.Sqlite is discontinued: its last version, 0.4.20-alpha, requires this package's 0.9.8-alpha exactly, so an application on SQLite stays there. The documentation's examples declare PostgreSQL.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.8-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE.
- **No longer requires Compze.Internals.SystemCE's exact version:** it uses only Compze.Internals.SystemCE's public API, so a minimum version of it is enough.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.14.1-alpha (was 0.14.0-alpha), Compze.Teventive 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.7-alpha

- **The refusal of a store whose lock's holder recorded nothing names the second cause:** besides a memory image that took the lock this instant, a record that is gone, as when the storage that kept it was emptied while the lock was held, such as a database that a pool emptied while a test still used it. It said only the first, which misled.

## 0.9.6-alpha

- **For files, the store's process lock is opened over its file,** as Compze.Threading.Interprocess now opens one. The lock is where it was, `memory-image-state-store.lock` in the store's own folder, so a store of this version and one of an earlier version still exclude each other. Its holder records itself in `memory-image-state-store.lock.holder` beside it, where it was `memory-image-state-store.holder`.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.17.0-alpha (was 0.16.4-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.5-alpha

- **Documentation: the serializer of snapshots the container registers is Compze.Serialization.SystemTextJson's `SystemTextJsonTaggregateSnapshotSerializer()`,** since Compze no longer supports Compze.Serialization.Newtonsoft. Nothing else changes.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Teventive 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.3-internal (was 0.18.2-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.2-internal (was 0.18.1-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.1-internal (was 0.18.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- `IMemoryImageStateStore.ConsistentRead` reads taggregates and indexes together from one committed state, including inside a unit of work. Commits and reloads wait while the synchronous callback runs. Holding up installation of an irrevocable commit past the lock timeout stops the process.
- If an index cannot file a taggregate during a reload, the previous taggregates and all their index entries stay visible together.

## 0.8.0-alpha

- **Breaking change.** A unit of work now refuses a second taggregate store call while a get for update is pending, including reads through references and indexes. Await each call before starting another. Use `GetForUpdate` or `TryGetForUpdate` inside synchronous callbacks, including snapshot restoration.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.Threading.Interprocess 0.16.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- `index.Lookup(key).StillPresent()` skips taggregates deleted before their references are read. Check the returned taggregates' current keys when a change of key matters.
- A unit of work waiting for another to release a taggregate, or for a reload or rewrite to finish, can now wait for as long as its transaction lives. If the transaction ends while waiting for a taggregate, the exception identifies it.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Tessaging.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.Threading.Interprocess 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Teventive 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **`ITaggregateJsonFiles` gives a taggregate's file text and restores a taggregate from it.** `FileTextOf(taggregate)` gives the exact text the store would write for the supplied instance. `TaggregateFromFileText(taggregateClass, text)` restores a new instance from that text, including an earlier version from source control, with the same strict reading as loading a file. Both use the store's registered snapshot serializer.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Breaking: the store serializes snapshots with Compze's serializer, never with options of the consumer's own.** `StoredInJsonFiles(folder, files => …)`, `StoredInJsonFiles((TService it) => …, files => …)` and `StoredInTheDomainDatabase(rows => …)` take no `JsonSerializerOptions`, and the container registers Compze's serializer of snapshots, such as with Compze.Serialization.Newtonsoft's `NewtonsoftTaggregateSnapshotSerializer()`. A snapshot is a consumer's type, so it is serialized as Compze serializes every consumer's type it keeps: a polymorphic value in it is written with the type map's `TypeId` for its type, which needs a mapping, so that the type can be renamed freely. The snapshot type itself needs none. The files and rows hold what Compze's serializer writes, so what a store wrote with System.Text.Json isn't read.
- **The ids it takes and returns are `EntityId`s,** as `TaggregateId` is gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.Tessaging.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Teventive 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.10.0-alpha (was 0.9.0-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha), Compze.Threading.Interprocess 0.12.0-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Teventive 0.10.0-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.1-alpha (was 0.11.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal), Compze.Teventive 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging.Abstractions 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha or newer), Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal or newer), Compze.Teventive 0.9.1-alpha (was 0.9.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **A disposed store refuses every use, and releases its storage's lock only once no write of it can still land in the storage,** for files and tables alike. A store disposed while a unit of work still ran released the lock at once, and the unit of work's write landed after the next memory image had taken the storage, over what that one wrote: two memory images wrote the same storage, which the lock exists to prevent.
  - **A unit of work that has prepared its write as disposing begins commits or rolls back as it would have, and disposing waits for it.** One that hasn't fails at its next get, add or read of the store, or as it commits, with an `InvalidOperationException` saying the store is disposed, and rolls back. Reads, reloads and `WriteAllToStorage()` after disposing fail the same way.
  - **Disposing waits at most a minute for the loads and writes under way to end.** Should one still be under way then, disposing throws a `TimeoutException`, and the store keeps holding the storage until the process ends, rather than release it while a write can still land. A first load waiting for another memory image to release the storage is one of them.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.13.0-internal (was 0.12.1-internal), Compze.Tessaging.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Its part of `ITaggregateStoreUpdater.GetForUpdateAsync` and `TryGetForUpdateAsync`, of Compze.Teventive: it waits for its lock of the taggregate holding no thread.**
- **Requires newer minor versions of other Compze packages:** Compze.Teventive 0.9.0-alpha (was 0.8.0-alpha), Compze.Threading.Interprocess 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **A store's first load takes its storage's lock, and holds it until the container disposes the store: a second memory image is refused,** in another process, in another container of the same process, and, for a store kept in tables, on another machine. Its first load fails with a `TimeoutException` saying another memory image uses the storage, what that one holds it for, which process it is, on which machine, and since when, and how to declare a wait. A first load that fails takes nothing, and the next use tries again.
  - **For files, the lock is `memory-image-state-store.lock` in the store's own folder, `.state-store`,** Compze.Threading.Interprocess's `IProcessLock`, which the operating system releases when its holder's process dies; on Unix the holder records itself in `memory-image-state-store.holder` beside it. So a second process no longer finishes another's commit as a crash's leftovers, nor writes over its files unseen.
  - **For tables, the lock is a process lock of the domain database,** the kind an exactly-once endpoint holds, one for the database whichever classes a store keeps: two stores can no longer use one database, even with classes of their own. The database releases it when its holder's process dies. Should the database session holding it die under a live holder, as when the database becomes unreachable, the store logs it, and fails every unit of work that changes it from then on, and `WriteAllToStorage()`.
- **`MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage(atMost)` has the first load wait at most that long for another memory image to release the storage,** for a hand-over between processes, and fail as above once the wait has passed. Compze doesn't tell the holder that another waits: the consumer's hand-over does.
- **One memory image at a time uses a store's tables, as one uses a store's files: what served several memory images is gone.** The store is built to be fast for one process (Magnus, 2026-11-26). `rows.CatchingUpAsOtherMemoryImagesOnThisMachineCommit()` and `IMemoryImageStateStore.ChangesCommittedByOtherMemoryImages` are removed. A get for update or an add no longer takes the taggregate's lock in the database, nor reads its row; a unit of work no longer catches up with what others committed; and commits are no longer numbered from a counter in the database, so commits that write the store no longer commit one at a time. A unit of work's rows are written in its transaction as it prepares, and every read reads memory.
  - **`LoadFromStorage()` on a store kept in tables reports a taggregate changed when the state its row holds isn't the state the store held,** compared as for files, by what the store's serializer and the consumer's options write, where it compared commit numbers. A reload costs one or two serializations for each taggregate the store held.
  - **`WriteAllToStorage()` on a store kept in tables is one transaction that writes every row,** with no counter to take first.
  - **A deleted taggregate's row is deleted,** where it was kept with no snapshot for other memory images to find the deletion.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha), Compze.Tessaging.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive 0.8.0-alpha (was 0.7.1-alpha), Compze.Threading.Interprocess 0.10.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- **Internal: the wait for another memory image's commit is one wait on Compze.Threading.Interprocess's signal,** instead of a loop of one-minute waits. Nothing a consumer sees changes.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading.Interprocess 0.8.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Documentation: files that accept non-atomic commits with a database commit after the database, whichever the database,** as `AcceptingNonAtomicCommitsWithADatabase()` now says. Before the versions of Compze.Sql.Sqlite and Compze.Sql.MySql whose connections commit as their transaction's decision, they committed before a SQLite or MySQL connection. And when the database's commit is in doubt, as when its connection breaks while it commits, the files don't commit, though the database may have, as `AcceptingNonAtomicCommitsWithADatabase()` now says too.
  - **`StoredInTheDomainDatabase(options, rows => rows.ClassNamed<TTaggregate>(name))` keeps the store in tables of the domain database,** beside the store's SQL layer for it, from one of the packages Compze.Teventive.MemoryImageStateStore.Sqlite, .MicrosoftSql, .PostgreSql and .MySql: `SqliteMemoryImageStateStoreSqlLayer()` and its siblings, declared after the domain database. A row for each taggregate holds its class by the name declared for it, which renaming or moving the class leaves readable, and exactly what the consumer's `JsonSerializerOptions` make of its snapshot. A unit of work commits as one database transaction, with whatever else it writes to the domain database, such as an exactly-once endpoint's inbox and outbox. Each class the store keeps is named, and no two share a name: asserted where the store is composed.
    - **Several memory images share the tables:** other processes, and other containers of one process. Getting a taggregate for update, or adding one, takes the taggregate's lock in the database, and takes its state from its row when another memory image has committed it since, so no update is lost. A memory image catches up with what the others committed at each unit of work's first get for update or add; reads outside a unit of work read what it last caught up with, with no round trip to the database.
    - **Commits are numbered in the order they commit,** from a counter in the database that each commit takes at the very end of its prepare and holds until it commits, so catching up by number misses no commit. Commits that write the store's rows commit one at a time while they write their rows.
    - **`rows.CatchingUpAsOtherMemoryImagesOnThisMachineCommit()`** has a memory image catch up within about 50 ms of another's commit on the same machine, woken by an interprocess signal, and query the database only when one has committed.
    - **`IMemoryImageStateStore.ChangesCommittedByOtherMemoryImages`,** an `IObservable<ChangesFoundInStorage>`, tells what a memory image found that others committed: in the order found, one batch at a time, never on the thread that found them.
    - `LoadFromStorage()` reports a taggregate changed when its row was written by another commit than the one the store holds it as, and `WriteAllToStorage()` writes every row anew as one commit, which takes the counter first, so that no other memory image commits meanwhile.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.9.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **The memory image state store, a memory image of taggregates: every taggregate held in memory for the container's life, rebuilt at its start from a snapshot of each, which its storage keeps.** It keeps taggregates as their state, not their history. Composed with `MemoryImageStateStore(...)`, which declares the taggregate classes it keeps, each with a factory for empty instances, its indexes, and its storage.
  - Each unit of work gets a private copy of each taggregate it gets for update, and holds the taggregate's lock until it completes.
  - The tevents the copies publish are dispatched synchronously as each publish cascade ends, once the taggregate's invariants hold, so participation handlers run inside the unit of work's transaction, and a handler's failure comes out of the domain call.
  - A committed taggregate is read only, and read without a lock.
  - A taggregate that publishes an `ITaggregateDeletedTevent` is taken out of the store, its indexes and its storage when the unit of work commits. One added and deleted in the same unit of work writes nothing.
  - `ITaggregateIndex<TTaggregate, TKey>` files taggregates under keys their state gives, and reads its own unit of work's changes. A lookup gives its references in no particular order, as an `IReadOnlyCollection`: a caller that needs an order sorts what it finds. An index keeps no record of each taggregate's keys: a commit takes a changed taggregate's old keys from its committed instance, so a key function must give keys from the taggregate's own state alone; one that doesn't fails the unit of work, which rolls back. A store has one index for each pair of taggregate class and key type, and a second is refused where it's declared. For a moment during a commit, a lookup outside the unit of work can find a taggregate under a key its new state no longer gives.
  - A taggregate class is declared with a factory for its empty instances, `Taggregate(() => new StoredVocab())`, or, when its instances need services of the container, with a registration of the container, with as many dependencies as its constructor takes: `Taggregate(TrackedTransient.For<VocabNote>().CreatedBy((Dictionary dictionary, Readings readings) => new VocabNote(dictionary, readings)))`. The store registers it and resolves each empty instance from the container's root, so the services must be singletons: a registration that takes a scoped service, directly or through a tracked transient it takes, is refused when the container is built, with a message naming the class and the scoped service, the same with every DI container. The registration must be a `TrackedTransient`, and the class not `IDisposable`.
  - `IMemoryImageStateStore.LoadFromStorage` loads everything again while running, keeping every reference, and reports which taggregates were added, changed or removed, as collections in no particular order. `LoadFromStorage(changeTheStorageFirst)` first runs a change to the storage, such as a fast-forward of a checkout, while no unit of work is open and new ones wait. A taggregate counts as changed when the state its file holds isn't the state the store held, as the store's serializer and the consumer's options write state, so snapshot types need no equality: a file unchanged since the store last read or wrote it, by its length and last write time, is compared with nothing, and a changed one is compared with what the store would write for the taggregate it held.
  - `IMemoryImageStateStore.WriteAllToStorage()` writes every taggregate's file anew, as the store's serializer and the consumer's options write its snapshot now, as one commit through the journal, while no unit of work is open: after a change to the snapshot types or to the serializer's options, so that the files don't stay a mix of the old form and the new.
  - `ITaggregateStoreBulkReader.ReferencesToAll<TTaggregate>()` gives a reference to every taggregate of a class the memory image state store keeps, and inside a unit of work reads its own additions and deletions.
  - The store loads everything from its storage at its first use, on that use's thread and inside its transaction, if any: `LoadFromStorage()` called at the application's start chooses when. It writes each unit of work in two steps, prepare and commit. Its storage is JSON files, or memory only when none is declared. The storage seam is internal: Compze's JSON store, on the disk or on a file system in memory, covers what a consumer's own storage was for, the files in a consumer's layout and format, and in-memory storage for specifications.
  - `StoredInJsonFiles(folder, options, files => files.FolderOf<TTaggregate>(folder))` keeps the store in JSON files: a folder for each class, and a file for each taggregate, `<first two hex digits of the id>/<id>.json` in its class's folder. A file holds exactly what the consumer's `JsonSerializerOptions` make of the snapshot, in UTF-8 without a byte order mark. A unit of work's files are written all or none: each is written whole under a temporary name when the unit of work prepares, and at the commit a journal of the renames and deletions is written before any is made, so a start after a crash finishes the commit or discards it. The store's own files are in `.state-store` under the folder. For a folder that a service of the container knows, `StoredInJsonFiles((CorpusPaths paths) => paths.Corpus, options, files => ...)` resolves the service from the container's root, so it can't be scoped: a scoped one, or one that takes a scoped service, directly or through a tracked transient it takes, is refused when the container is built, with a message naming the scoped service, the same with every DI container.
  - **A unit of work that writes the JSON files can't also hold a database connection,** by default. The files and the database commit one after the other, so a crash between the two commits could lose one of the changes. Such a unit of work is refused, and rolls back: for Compze's own connections, such as the tevent store's and the exactly-once outbox's and inbox's, and for any SQL Server connection. A unit of work that only reads the store is never refused, and a container may hold this store and the tevent store. A consumer to whom that loss is acceptable declares `files.AcceptingNonAtomicCommitsWithADatabase()`.
  - **What it does when it fails or waits:** a failure after a commit's journal is written, such as a file another program holds for more than about two seconds, stops the process (`Environment.FailFast`), and the next start finishes the commit from its journal. The files are written, not flushed to the disk, so a commit outlives the process, not the machine losing its power. Its waits are fixed at 30 seconds: a get for update's for another unit of work's lock, `LoadFromStorage`'s and `WriteAllToStorage`'s for the open units of work, and a unit of work's for a load again to end; each then throws.
  - A store kept in files can start from a cache that a package of its own plugs in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's `StartingFromAMemoryPackCache()`: it reads only the files that are new, or whose length or last write time changed since the cache was written.
  - `ITaggregateJsonFiles`, which the container resolves for a store kept in JSON files, finds the way between the files and the taggregates without knowing the layout: `PathOf<TTaggregate>(id)` gives the full path of a taggregate's file, whether it exists yet or not, `PathOf(taggregate)` gives it for a taggregate in hand, by its class at runtime and its id, for code that holds taggregates of several classes through a type they share, and `TaggregateWhoseFileIs(path)` gives the class and id of the taggregate whose file a full path is, as a `TaggregateOfAFile`, or null for any other path: such as for a view of what version control lists as changed. It reads only the path, so it answers for a deleted file too. Paths are compared ignoring case, as the store compares them.
  - For specifications, in the namespace `Compze.Teventive.MemoryImageStateStore.Testing`: `files.OnAFileSystemInMemory()` puts a store's files on a file system in memory instead of on the disk: the store works as on the disk, with the same layout, the consumer's JSON options, the journal and any cache, and touches no file on the disk. A specification reads and changes the files by path through `IFileSystemInMemory`, such as to change a file behind the store before a reload.
