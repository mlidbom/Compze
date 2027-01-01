# Changelog

All notable changes to Compze.Teventive will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Internals.TransactionsBX 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.UnitOfWork and Compze.Internals.UnitOfWork 0.85.0-alpha (was 0.84.0-alpha)
  - Compze.Tessaging.Abstractions 0.122.0-alpha (was 0.121.3-alpha)
- **If your own code uses Compze.Internals.TransactionsBX,** rebuild it. Some of its extension classes have new names, so an
  assembly that was built with an earlier version can throw a `TypeLoadException` at run time. Its source needs a change only
  where it names one of them. The changelog of
  [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
  lists them.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
- **If you store data in SQL Server, MySQL or PostgreSQL, raise the SQL packages too, all together.** A mix of old and new
  can throw a `TypeLoadException` at run time, and the restore may give no warning. The changelog of the package for your
  database, such as Compze.Teventive.TeventStore.MySql, lists them.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- **`ITaggregate.Version` means the same in every store.** A memory image state store now persists it, so it continues across
  loads, as it always did in a tevent store. Until now, each load restored a taggregate at version 1, and two of its tevents
  could have the same `ITaggregateTevent.TaggregateVersion`.

## 0.125.0-alpha

- **Taggregates and tentities, shared ones included, are compared by type and id, no longer by reference.** Two instances of
  the same taggregate, such as the one last committed and a unit of work's own copy, are now equal to `Equals`, `==`, sets,
  dictionaries and `Contains`, and so are two instances of the same tentity.
  [Equality](https://compze.net/Compze/Teventive/Taggregates/_docs/taggregates.html#equality) describes it.

  ```csharp
  var user = reader.Get<User>(id);
  var userToChange = taggregates.GetForUpdate<User>(id);
  user == userToChange // was false, is now true
  ```

  - **If your code relies on two instances being different, use `ReferenceEquals`.** Equal instances can have different
    states, since each is one version of the taggregate. So a comparison doesn't tell you whether anything has changed.
  - **The type is the instance's actual type,** as `GetType()` returns it.
  - **`==` between two variables of an interface type, such as `ITaggregate`, still compares references,** as it does for every
    interface in C#. Use `Equals` there.
  - **An instance whose created tevent isn't published yet has no id, and equals only itself.** Comparing it with another
    instance of its type, getting its hash code, or adding it to a set now throws. Comparing it with `null` works.
  - **`==` gives the same answer as `Equals(object)` in a class that overrides it.** You can delete an override that compares
    type and id.
- **Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha),** whose `Entity<TEntity>` taggregates get their equality
  from.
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

- No changes of its own: every release publishes all of Compze's packages.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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
  - Compze.Internals.UnitOfWork 0.84.0-alpha (was 0.83.0-alpha)
  - Compze.UnitOfWork 0.84.0-alpha (was 0.83.0-alpha)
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
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.TypeIdentifiers 0.74.0-alpha (was 0.73.0-alpha)
  - Compze.TypeIdentifiers.DependencyInjection 0.71.0-alpha (was 0.70.1-alpha)
  - Compze.Tessaging.Abstractions 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.TransactionsBX 0.81.0-alpha (was 0.80.0-alpha)
  - Compze.Internals.UnitOfWork 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.UnitOfWork 0.83.0-alpha (was 0.82.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Threading.Interprocess 0.34.0-alpha, which requires exactly Compze.Threading 0.33.0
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

- **CompzeTeventive0018, the warning of a taggregate's tevent sampled without its taggregate class, is gone,** and with it the package
  Compze.Teventive.Tessaging.Testing, whose last release is 0.115.0-alpha. Compze.Serialization.Testing, released from Compze.Infrastructure from now
  on, lists every value in one way. Its
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Serialization.Testing/CHANGELOG.md) says how to upgrade your samples.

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
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)
  - Compze.Internals.UnitOfWork 0.82.0-alpha (was 0.81.0-alpha)
  - Compze.UnitOfWork 0.82.0-alpha (was 0.81.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- **Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now
  on,** with their package ids, namespaces and code unchanged. Their versions no longer follow Compze's: an application that
  pins them, as in a Directory.Packages.props, takes the versions Compze.Infrastructure releases, 0.110.0-alpha at the
  least. Raise them together with Compze's packages this time, since those of 0.109.0-alpha and earlier require them at
  exactly their own version.

## 0.109.0-alpha

- **New build warning CompzeTeventive0018 (a taggregate's tevent is sampled without its taggregate class),** for a taggregate's tevent
  listed as a serialization sample with Compze.Tessaging.Testing's `Tessage(tessage)`. List it with `Tessage<TTaggregate>(tevent)` of
  Compze.Teventive.Tessaging.Testing.

## 0.108.0-alpha

- **Publishing a taggregate's tevent from outside the taggregate no longer throws:** only the build warning CompzeTeventive0007 (a
  taggregate's tevent is published from outside the taggregate) now stops it. Its message no longer mentions an `ArgumentException`.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- **Breaking change for compiled consumers: `ITaggregateReferenceCE` is `ITaggregateReferenceMI`, and `TeventSubscriberCE`
  is `TeventSubscriberMI`.** Rebuild against this version. Code that calls `CurrentOrNone`, `SelectExisting`,
  `BeforeHandlers` and `AfterHandlers` as members needs no change. `MI` marks a mixin: extension members that are part of
  the main API of a type of ours.
- **Requires Compze.UnitOfWork and Compze.Internals.UnitOfWork at 0.80.0-alpha.** The public API of Compze.UnitOfWork is
  unchanged. Code that calls the participation extensions of Compze.Internals.UnitOfWork renames its calls:
  `IUnitOfWorkResolver.JoinAmbientTransaction`, `IUnitOfWorkResolver.FindManaging`, `UnitOfWorkId.Current`, which is a
  property now, and `UnitOfWorkId.TryReportPostCommitFailure`.
  See the [Compze.Internals.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.UnitOfWork/v0.80.0-alpha/src/Compze.Internals.UnitOfWork/CHANGELOG.md#0800-alpha).

## 0.95.0-alpha

- **Requires Compze.TypeIdentifiers at 0.73.0-alpha, a breaking release of its.** An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`:
  `[assembly: AssemblyTypeMapper(typeof(TheMapper), IsExhaustive = true)]`. The analyzer and its code fix check the same
  types as before. Stored type ids are unchanged.
  See the [Compze.TypeIdentifiers changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.TypeIdentifiers/v0.73.0-alpha/src/Compze.TypeIdentifiers/CHANGELOG.md#0730-alpha).

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `IMutableTeventDispatcher<TTevent>.Handles(tevent)` → `CanHandle(tevent)`
  - the parameters `runBeforeHandlers` and `runAfterHandlers` of `ITeventSubscriber<TTevent>.BeforeHandlers` and
    `AfterHandlers` → `action`
  - the parameter `theTevent` of `ITeventiveInternals.PublishInternal` → `tevent`

## 0.92.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.72.0-alpha.** Rebuild consumers against the new
  version. `ContainerBuilder.Build`, `MicrosoftContainerBuilder.Build` and `AutofacContainerBuilder.Build` return
  `IDependencyInjectionContainer`. Code that named `MicrosoftContainer`, `AutofacContainer` or
  `DependencyInjectionContainer`, which are internal now, names `IDependencyInjectionContainer` instead. Code that named
  `ServiceResolver` or `ScopeResolver` depends on `IServiceResolver` or `IScopeResolver`. The interfaces
  `IMicrosoftBuilderInternals`, `IMicrosoftContainerInternals`, `IAutofacBuilderInternals` and
  `IAutofacContainerInternals` are gone.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.72.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0720-alpha).
- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `ITaggregateStoreReader.Reference` → `GetReference`
  - `ITaggregateReferenceCE.CurrentIfPresent` → `CurrentOrNone`
  - `ITaggregateReferenceCE.StillPresent` → `SelectExisting`
  - `SnapshotRoundTrip.DifferencesBetweenItAndItsCopy` → `FindDifferences`
  - `Shared.SharedTomponentSlotInAnOwner<TTomponentTevent>` → `BoundSharedTomponentSlot<TTomponentTevent>`
  - `SharedTomponentSlot.In(owner)` → `BindTo(owner)`, and the parameter `tomponentOf` of the slot's constructor →
    `getTomponent`
  - `Tevents.IGetSetTaggregateEntityTeventEntityId<TTeventImplementation, TTevent>` →
    `ITeventEntityIdGetterSetter<TTeventImplementation, TTevent>`
  - `Tevents.IGetTaggregateEntityTeventEntityId<TTevent>` → `ITeventEntityIdGetter<TTevent>`, and its `GetId` →
    `GetEntityId`
- **The analyzers recognize a tentity's id getter and setter by `ITeventEntityIdGetterSetter`.**
- **Breaking change. Upgrade Compze.UnitOfWork and Compze.Internals.UnitOfWork together to 0.79.0-alpha.**
  Replace `container.ExecuteUnitOfWork(...)` with `container.ScopeFactory.ExecuteUnitOfWork(...)` and recompile.
  Asynchronous calls already use the scope factory. See the
  [Compze.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.UnitOfWork/v0.79.0-alpha/src/Compze.UnitOfWork/CHANGELOG.md#0790-alpha).

## 0.91.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.71.0-alpha.** Rebuild consumers against the new
  version. Resolve components and sets through `container.RootResolver` or `scope.Resolver`. Use
  `container.ScopeFactory.BeginScope()` and `container.ScopeFactory.ExecuteInIsolatedScope(...)` to start scopes.
  Pass the corresponding property wherever code expects `Abstractions.IRootResolver` or `Abstractions.IScopeFactory`.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.71.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0710-alpha).

## 0.90.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `ITaggregateStoreBulkReader.ReferencesToAll` → `GetAllReferences`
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
- `ITypeMap.Assemblies` lists the assemblies the map was built from, including those whose mappers map no types.
  On `TypeIdentifiers.ITypeMap`, use `ITypeMap.MappedTypes` for `ITypeMap.TypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.MappedOpenGenericTypes` for `ITypeMap.OpenGenericTypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.StableNamedAssemblyTypes` for `ITypeMap.TypesOfTheAssembliesDeclaredStableNamed` and
  `ITypeMap.IsStableNamed` for `ITypeMap.KeepsTheNameOf`.
- Remove calls to `TypeMapBuilder.UseStableNameStrategyForAssemblyContaining<T>()` for framework assemblies.
  Those calls now throw. Framework types already use their .NET names.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.81.0-alpha

- **Requires Compze.TypeIdentifiers 0.71.0-alpha (was 0.70.2-alpha), and Compze.Internals.TypeIdentifiers.Interning
  0.72.0-alpha (was 0.71.0-alpha),** where it uses the interner; the interner's SQL backends stay at 0.71.0-alpha. The
  interner requires the core's exact version, so an application that pins Compze.TypeIdentifiers or the interner
  raises the two together.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- **Requires Compze.UnitOfWork 0.78.0-alpha, which Compze.Infrastructure releases from now on,** with its package id and
  namespaces unchanged. Its version no longer follows Compze's: an application that pins Compze.UnitOfWork, as in a
  Directory.Packages.props, takes the version Compze.Infrastructure releases, 0.78.0-alpha at the least. Also requires the
  new Compze.Internals.UnitOfWork, through which it takes part in units of work it didn't begin, and
  Compze.Internals.TransactionsBX, which Compze.Internals.SystemBX's helpers for `System.Transactions` moved to.

## 0.77.0-alpha

- Requires Compze.DependencyInjection 0.70.0-alpha (previously 0.69.2-alpha). Upgrade any DI adapters to the same version.
  At shutdown the container reports failures of asynchronous scope cleanup it accepted. If cleanup fails after
  the container stops accepting it, DI rethrows the exception on the thread pool, which normally ends the process.
  Compze.DependencyInjection.ComponentSetExclusivityGuard is now internal.
- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

## 0.76.0-alpha

- **A taggregate store requires the type mappings of Compze.Teventive's own types,** which its tevents hold wherever they are
  kept or published to other endpoints. An endpoint used to get them from its serializer's registration, which no longer
  exists. Requires Compze.TypeIdentifiers.DependencyInjection.

## 0.75.0-alpha

- `TaggregateStores.ITaggregateStoreUpdater` now explains how to start a Compze unit of work when a caller supplies its
  own transaction. As before, only a transaction begun by a Compze unit of work can change taggregates.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.32.2-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.25.1-alpha (was 0.25.0-alpha), Compze.Tessaging.Abstractions 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.32.1-alpha

- The compiler analyzer that warns when a nested tevent interface is written without its whole nesting used about 99% less
  analyzer time in Compze's specification builds. Median time fell from 1.778 s to 0.020 s for Tessaging and from 0.331 s
  to 0.004 s for Teventive. The warning still points to the same references and the IDE offers the same fix.

## 0.32.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Tessaging.Abstractions 0.27.0-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.31.2-alpha

- **An asynchronous unit of work prepares its taggregate stores' writes asynchronously, just before it commits, where a
  store can:** Compze.Teventive.MemoryImageStateStore's store kept in the domain database does. Its caller's thread isn't
  held through those writes, and callers awaiting several such units of work together have them run together. A
  synchronous unit of work, or one that a caller's own `TransactionScope` commits, prepares them as its transaction
  prepares, as before.

## 0.31.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.31.0-alpha

- **Write nested tevent interfaces with their whole nesting.** CompzeTeventive0017 warns at a shortened reference
  outside the outermost interface declaration. Its code fix writes every level and supports Fix all.
- **CompzeTeventive0007 also warns when a tommand handler returns a taggregate's tevent in a `TommandHandlerResult`.**
- **CompzeTeventive0010 explains how to give a base taggregate its shared tevents** when its root has no levels.

## 0.30.1-alpha

- **The warning about losing a tevent property's value on read-back (CompzeTeventive0016) accepts getters that
  compute from constants or stored properties.** Getters may follow a chain of properties when every link is read
  back. This includes explicit interface implementations. When an explicit
  property has its class's name, the warning now explains how to keep the value in a public property of another name.

## 0.30.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Tessaging.Abstractions 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.29.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Tessaging.Abstractions 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.28.1-alpha

- **Publishing a tevent allocates 88 bytes less.** The check that a deleted taggregate publishes nothing more built its error
  message's closure on every publish; it now builds it only when the check fails. The exception and its message are as before.

## 0.28.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Tessaging.Abstractions 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.27.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.23.0-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.27.0-alpha

- **A taggregate's tevent interface that no class implements warns, CompzeTeventive0015, and its code fix adds the class:** nested in,
  and deriving from, the tevent class of the interface it is nested in, with a constructor parameter kept in a get-only property for
  each of the interface's properties, and abstract classes for the interfaces above it that have none; a root with no class gets
  one in a new file. The fix only adds, and never writes a type id. Run it in Rider, Visual Studio, or with
  `dotnet format analyzers --diagnostics CompzeTeventive0015`.
- **A tevent class's property that Compze's serializer can't read back warns, CompzeTeventive0016:** one implemented explicitly,
  which is never written, and one computed with no constructor parameter of its name, which is never read.

## 0.26.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal), Compze.TypeIdentifiers 0.12.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.0-alpha

- **`ITaggregateStoreUpdater.GetForUpdate`, `TryGetForUpdate` and their async forms take an optional `CancellationToken`.** Cancelling it ends a wait for a taggregate another unit of work holds, in both taggregate stores, with an `OperationCanceledException` that carries the token. Pass a handler's token, so that a forced stop of its endpoint doesn't wait for the lock or for the transaction's timeout.
- **A cancelled get for update rolls the unit of work back,** even when the caller catches the exception, as a failed publish does: after a cancelled command a database's transaction can't be trusted to commit what it did before.
- **Breaking for code compiled against an earlier version:** the four methods' signatures changed, so callers recompile, and a class that implements `ITaggregateStoreUpdater` itself adds the parameter.
- **`ITaggregateStoreBulkReader.ReferencesToAll` documents what it does with an interface or a base class:** it reads every kept class assignable to it, such as two classes the memory image state store keeps through an interface both implement. The tevent store reads through one only when one class alone of those declared for it is one.

## 0.25.0-alpha

- **Breaking: a typed lookup of an id held as another class finds nothing, where it threw.** For `ITaggregateStoreReader.Get` and `TryGet`, `ITaggregateStoreUpdater.GetForUpdate`, `TryGetForUpdate` and their async forms, and `ITaggregateReference<TTaggregate>.Current`, the class asked for and the id together are the key: an id that a store holds as another class is answered as an id no store holds is. The `Try` forms give false or null, and the others throw the `ArgumentOutOfRangeException` of an absent taggregate, where they threw an `InvalidOperationException`. Its message names the class asked for, and the class the id is held as.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Tessaging.Abstractions 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.2-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal), Compze.TypeIdentifiers 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.1-alpha (was 0.20.0-alpha), Compze.Tessaging.Abstractions 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.1-alpha

- **Its taggregate stores publish their taggregates' tevents through a publisher of Tessaging's own,** since `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` refuse a taggregate's tevent as of Compze.Tessaging 0.44.0-alpha: upgrade Compze.Tessaging.Abstractions, Compze.Tessaging and Compze.Teventive together. The publication is the same: the participation handlers, then an exactly-once tevent's outbox rows, in the unit of work's transaction. CompzeTeventive0007's message says that the publisher refuses the tevent.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- **The warnings of the structure of a taggregate's tevents check its rules as settled, and are on by default:** your build shows each deviation from them. A line in your `.editorconfig`'s `[*.cs]` section turns one off, such as `dotnet_diagnostic.CompzeTeventive0001.severity = none`. Any lines you added to turn them on can go. [The structure of a taggregate's tevents](https://compze.net/Compze/Teventive/Taggregates/_docs/tevent-structure.html) has a section for each.
  - **New, CompzeTeventive0009: one root per taggregate,** which directly extends `ITaggregateTevent` or `ITaggregateTeventWithIdentity`, or the root of the one taggregate its taggregate inherits. A level that directly extends `ITaggregateTevent` warns, and so does a root that extends the roots of two taggregates.
  - **CompzeTeventive0001: every other tevent interface of a taggregate is nested in its root.** It warns of the same code as before.
  - **CompzeTeventive0002: a tevent interface nested in a taggregate's tevent interface implements it.** It now concerns tevent interfaces only: an enum, a class or another interface nested in a level no longer gets it.
  - **New, CompzeTeventive0010: no root without levels nested in it,** so a hierarchy declared flat warns, and so does the root of an inheriting taggregate's own tevents that has none.
  - **CompzeTeventive0003: a taggregate's tevent interface extends only tevent interfaces of its own taggregate, or of one its taggregate inherits.** Reworded; it warns of the same code as before, but for a root that extends the roots of two taggregates, which CompzeTeventive0009 warns of now.
  - **New, CompzeTeventive0011 and CompzeTeventive0012: a tevent class declares exactly one tevent interface, which extends the one the class it derives from declares.** They replace CompzeTeventive0006, a class that implements the tevents of two taggregates, which is gone.
  - **CompzeTeventive0008 is gone:** a taggregate that inherits another may be declared in another assembly than its tevents.
  - **CompzeTeventive0004's message names the class to derive from,** for a taggregate that inherits another too.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal), Compze.TypeIdentifiers 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.1-alpha

- **The warnings of the structure of a taggregate's tevents, CompzeTeventive0001 to CompzeTeventive0008, are off by default for now,** while their rules are under review: your build shows none of them. A line for each in your `.editorconfig`'s `[*.cs]` section turns it on, such as `dotnet_diagnostic.CompzeTeventive0001.severity = warning`. Any lines you added to turn them off can go. The suppressions of the .NET SDK's warnings that tevent hierarchies break on purpose are unchanged.
- **The compiler gets the package's analyzers once, not twice,** in a project that reaches the package through another package or project. NuGet gives such a project the analyzers itself, so the `buildTransitive` targets that 0.22.0-alpha added gave them a second time. The targets are gone; every project that reaches the package, itself or through another package or project, still gets the analyzers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **The tevent analyzers reach the projects that reference Compze.Teventive only through another package,** such as Compze.Teventive.TeventStore. NuGet gives a package's analyzers only to the projects that reference it themselves, so such a project had no tevent warnings, and the SDK's warnings on its tevent hierarchies weren't suppressed. The package's `buildTransitive` targets now give the analyzers to every C# project that reaches it, unless the project references Compze.Teventive itself, where they come as before.
- **The suppression of CA1715 and CA1034 on the levels and tevent classes of every tevent hierarchy moved to Compze.Tessaging.Abstractions' package,** which this package depends on, so that it reaches the projects that declare only plain tevents too. Nothing changes for a project that references this package. This package keeps suppressing CA1812 on a taggregate's wrapper tevent classes, and CA1034 on the getter and setter of a tentity's tevent id, which is now reported as suppression CompzeTeventive1005, not CompzeTeventive1004.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.25.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **New warnings: the package gives your compiler analyzers that warn of each deviation from the structure of a taggregate's tevents,** with no setup: CompzeTeventive0001 to CompzeTeventive0008. A tevent of a taggregate's declared outside its tevent hierarchy, or not nested in a level it is; one that extends another taggregate's hierarchy; a class implementing a taggregate's tevent that is none of its tevent classes, or is in another assembly than its hierarchy; and a taggregate's tevent published through `IUnitOfWorkTeventPublisher` or `IIndependentTeventPublisher`. Each warning says why the code is wrong and what to do instead, and links to its section of [the structure of a taggregate's tevents](https://compze.net/Compze/Teventive/Taggregates/_docs/tevent-structure.html). They are warnings, not errors.
- **The .NET SDK's warnings that the structure of tevents breaks on purpose are suppressed where it does, and nowhere else:** CA1715, that an interface's name starts with `I`, and CA1034, that a nested type isn't visible, on the levels of every tevent hierarchy and on the tevent classes nested in the tevent classes they derive from; CA1812, that an internal class is never instantiated, on a taggregate's wrapper tevent classes, whose instances Compze makes. A tevent file needs no `#pragma` or `.editorconfig` section for them.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.25.0-internal (was 0.24.0-internal), Compze.TypeIdentifiers 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.19.1-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Tessaging.Abstractions 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

- **A taggregate reads the time its tevents are stamped by, with its protected `UtcNow`:** the time by the clock of the container that built it, cut to whole microseconds as the stamps are, so a tevent published at that moment has that very time as its `UtcTimeStamp`. It is for a time of the taggregate's own that a tevent records, such as when a lease it grants expires. A test's `FakeTimeProvider`, registered in the container, moves it.

## 0.18.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **Behavior change: reading or changing taggregates in a unit of work whose transaction has aborted throws a `TransactionAbortedException`.** A read used to return the committed taggregates, so that the unit of work no longer saw what it had changed itself, and a change threw a `StateAssertionFailedException` saying, wrongly, that the transaction was begun elsewhere. A unit of work's transaction aborts before the unit of work ends when the unit of work outlives the transaction's timeout, 45 seconds unless it was given another, or when something rolls the transaction back. Nothing the unit of work changed commits then, and the exception says so.
- **Changing taggregates in an ambient transaction that no `ExecuteUnitOfWork` began throws a `StateAssertionFailedException` that says so,** such as in a transaction that a `TransactionScope` of the caller's own began, which a unit of work run inside it joins.
- **Since 0.17.0-alpha, a new taggregate's tevents reach their handlers as each of its publishes ends, which that release's notes left out.** `Add` dispatched all of a new taggregate's tevents together, once it was fully built. A taggregate from `Create` is dispatched as each of its publishes ends, as one already in the store always was. So a handler of a creation tevent sees the taggregate only as far as it is built at that tevent, and a handler that reads a new taggregate's whole state may need to handle the creation's last tevent instead.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.17.1-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Breaking: `ITaggregate.Commit` is gone,** with the list of not yet committed tevents every taggregate kept. A store follows each taggregate's tevents on `TeventStream` from its creation, so nothing needs the tevents a taggregate published before a store knew it. Code that read a taggregate's tevents through it follows `TeventStream` from before the taggregate publishes them.
- **Breaking: Compze builds every taggregate, and hands it a `TaggregateDependencies` through its constructor.** `Taggregate`'s constructor takes it, and each taggregate class's constructor takes it and passes it on: `public User(TaggregateDependencies dependencies) : base(dependencies) {}`. Only Compze makes one: a store builds each taggregate by the factory or registration it is declared with, and hands it the container's. It holds what Compze gives a taggregate, such as its clock, so that no taggregate's constructor changes again for what Compze needs later.
- **`ITaggregateInstantiator`, resolved from the container, builds a taggregate as its store would,** for one that goes into no store, such as in a test of a taggregate's own logic: `instantiator.Create<User>()`. It touches no database.
- **Breaking: a unit of work creates a taggregate with `ITaggregateStoreUpdater.Create<TTaggregate>()`, and `Add` is gone.** `Create` gives the unit of work a new, empty taggregate, built by its class's declaration, which the unit of work holds from the start; the tevent that creates it gives it its id. Creating a taggregate is a method on the empty instance, and its constructor publishes nothing. To migrate, `var user = User.Register(email); updater.Add(user);` becomes `var user = updater.Create<User>(); user.Register(email);`, with `Register` an instance method that publishes the creation tevent.
- **Breaking: a tevent's `UtcTimeStamp` is a `DateTimeOffset`, at offset zero, stamped when the tevent is published by the clock of the container that built its taggregate:** the `TimeProvider` the container registers, or `TimeProvider.System`. It is cut to whole microseconds, the precision every database a tevent store keeps tevents in stores, so an applier may read it and gets the stamp the store gives back. The static `UtcTimeSource` no longer stamps tevents, and `TaggregateTevent` no longer stamps one when it is constructed. A test controls the time by registering a `FakeTimeProvider` in the container.
- **Breaking: `SnapshotRoundTrip.DifferencesBetweenItAndItsCopy` takes a factory of empty instances handed the `TaggregateDependencies`,** as a memory image state store's declaration does: `DifferencesBetweenItAndItsCopy(vocab, dependencies => new Vocab(dependencies))`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.Tessaging.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.2-alpha

- **Internal, for Compze.Teventive.MemoryImageStateStore: a unit of work whose commit is in doubt tells the taggregate stores that wrote in it,** before it releases their taggregates' locks. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Tessaging.Abstractions 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Documentation: the examples register Compze.Serialization.SystemTextJson's serializers,** since Compze no longer supports Compze.Serialization.Newtonsoft. Internal: no access to its internals for Compze.Serialization.Newtonsoft.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging.Abstractions 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- Taggregate tevents require immediate publication. Scheduling one with `IUnitOfWorkTeventPublisher.PublishAt` or `PublishAtAsync` is refused even when it also implements `IExactlyOnceTevent`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Breaking change.** Await taggregate store calls one at a time in each unit of work. An overlapping call now throws `InvalidOperationException`, and returning with a get for update still pending rolls back the transaction. Inside a synchronous taggregate store callback, including a participation handler, use `GetForUpdate` or `TryGetForUpdate`. The asynchronous forms throw there even for a taggregate already held.

## 0.13.0-alpha

- **Breaking: a taggregate's tevents are published with Tessaging's synchronous `Publish`,** exactly-once tevents too. Before, an exactly-once tevent was published asynchronously and waited for, which needed a free thread-pool thread, and stalled while the pool was busy. Now every participation handler of a taggregate's tevents must be registered in its synchronous form: one registered in its asynchronous form fails the publish with an `InvalidOperationException` before any handler runs. **To upgrade,** register those handlers in their synchronous form. Work that must await can move to a deferred tommand handler, sent with the synchronous `IUnitOfWorkTommandSender.Send`, or to an observer.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.6.1-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- `reference.CurrentIfPresent` reads the same taggregate as `Current` and returns `Option<TTaggregate>.None` if it is gone.
- `references.StillPresent()` reads each reference during enumeration and skips taggregates that have been deleted. It works on the references returned by `ReferencesToAll<TTaggregate>()` and by an index lookup.
- **Breaking:** Only Compze's stores can implement `ITaggregateReference<TTaggregate>` now. Obtain references from a store reader or an index.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.TypeIdentifiers 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **An entity nested in a taggregate or a tomponent is identified by an `EntityId`, as every entity is, where its id was a type parameter of a struct of the consumer's choice, such as a `Guid`:** the id type argument is gone from `Taggregate<…>.Entity<…>` and `.RemovableEntity<…>`, `TeventiveComponent<…>.Entity<…>` and `.RemovableEntity<…>`, `Tentity<…>`, `TeventiveRemovableEntity<…>`, `IReadOnlyEntityCollection<TEntity>` and `IEntityCollectionManager<…>`. Remove it from the type arguments, declare the tentity's id on its tevents as an `EntityId`, and make new ones with `EntityId.New()`. A tevent store that holds tevents in which a nested entity's id was a `Guid` can't read them back as `EntityId`s.
- **`IGetSetTaggregateEntityTeventEntityId<TTeventImplementation, TTevent>` and `IGetTaggregateEntityTeventEntityId<TTevent>` get and set an `EntityId`, and lose their id type parameter.** `GetId` returns null for a tevent its entity hasn't yet published: the class of the tentity's tevents initializes the id property with `null!`, and the entity sets it when it publishes the tevent.
- **`SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>` and `SharedTentityCollection<…>` lose their id type parameter, and `ISharedTentityTevent`, no longer generic, declares `EntityId EntityId`.**
- **`TaggregateId` is gone: a taggregate's id, `ITaggregate.Id`, and a tevent's `ITaggregateTevent.TaggregateId` are `EntityId`s,** as is every id the taggregate stores take and return. Replace `TaggregateId` with `EntityId`, and `TaggregateId.New()` with `EntityId.New()`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **A taggregate class that the tevent store keeps needs no type mapping of its own,** only its tevent types do: the store keeps a taggregate as its tevents, and never stored the class's identity. Until now the store refused, at its first use, a class whose own type wasn't mapped.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Tessaging.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.14.0-internal (was 0.12.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha or newer), Compze.Tessaging.Abstractions 0.9.0-alpha (was 0.7.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **`ITaggregateStoreUpdater.GetForUpdateAsync` and `TryGetForUpdateAsync`,** for a unit of work that awaits while it holds taggregates, such as an asynchronous handler's: they wait while another unit of work holds the taggregate holding no thread. Through `GetForUpdate`, each unit of work waiting held a thread, and one holding the taggregate across an await needed a free thread to resume on: 128 such units of work at once, started on thread-pool threads, timed out waiting for each other after 30 seconds, and through `GetForUpdateAsync` completed in under 4 seconds. `TryGetForUpdateAsync` gives null where `TryGetForUpdate` returns false. With them there, the analyzers CA1849 and VSTHRD103 flag a call of `GetForUpdate` or `TryGetForUpdate` in asynchronous code. A class of a consumer's own that implements `ITaggregateStoreUpdater` must implement the two new methods.

## 0.8.0-alpha

- **Built against `TessageId.New()` of Compze.Tessaging.Abstractions, which replaces `TessageId`'s parameterless constructor:** the released version calls the constructor, which the new Compze.Tessaging.Abstractions no longer has, and would fail beside it with a `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Tessaging.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Built against `LazyCE` in Compze.Threading, where it moved from Compze.Internals.SystemCE:** the released version looks for it in Compze.Internals.SystemCE, and would fail beside the new one with a `TypeLoadException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.9.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Changed without a signature changing, so no compiler error points at it:**
  - **A taggregate's tevents are no longer delivered to other processes unless their hierarchy says so.** `ITaggregateTevent` no longer extends `IExactlyOnceTevent`, so a hierarchy whose root interface declares no delivery guarantee of its own is published and handled within the process only. Nothing fails where it is published: another endpoint that handled or observed its tevents simply receives none. A hierarchy whose tevents other processes need declares its guarantee on its root interface, such as `IExactlyOnceTevent`. Below, under `ITaggregateTevent`.
  - **A taggregate store's updater needs a unit of work that `ExecuteUnitOfWork` began,** and **a publish that fails rolls its unit of work back, even when the code that published catches the exception.** Both are new for a tevent store's taggregates: see Compze.Teventive.TeventStore's changelog.
- **Every teventive class changes: it declares its tevent routing once, for the class,** a taggregate's, its components', its entities' and a shared tomponent's alike, in a `TeventRouting` kept in a static field, and returns it from its override of the protected abstract `TeventAppliers` (and, for a taggregate's tevent handlers, of the protected virtual `TeventHandlers`): `protected override TeventRouting TeventAppliers => Appliers;`. This replaces registering appliers and handlers in every instance's constructor (`RegisterTeventAppliers()`, `RegisterTeventHandlers()`), so an instance holds none of its routing. A class's routing starts with its Compze base class's `DeclareAppliers`, a subclass's extends its base class's with `Extend`, and a tevent reaches the routes it matches one after another, in the order declared, a base class's before a subclass's, as it reached registered appliers and handlers in the order registered. A class that inherits its base class's routing without declaring its own is refused when it is constructed. A taggregate's tevent handlers are declared with `DeclareHandlers`. The constructors no longer take a `TeventDispatcherConfig`. `Taggregate` is abstract. `TeventApplyingRoot<TRoot, TTevent>` and `TeventApplyingPart<TPart, TPartTevent>` are the base classes that apply tevents by a class's routing: the first of a taggregate and of a self-generating query model, the second of their components and entities.
- **Taggregate stores share one programming model:** `ITaggregateStoreReader` (`Get`, `TryGet`, `Reference`) reads the taggregates of whichever store keeps each class, and returns a unit of work's own instance inside it; `ITaggregateStoreUpdater` (`GetForUpdate`, `TryGetForUpdate`, and `Add` for a new taggregate) changes them, one for each unit of work, which must be one that `ExecuteUnitOfWork` began, and which rolls back when a publish has failed, even if the code that published caught the exception; `ITaggregateReference<TTaggregate>` is what code holds across units of work, and only reads: a unit of work gets the taggregate it stands for for update by its `Id`. Compze.Teventive.MemoryImageStateStore and Compze.Teventive.TeventStore both implement them, so one unit of work can change taggregates of both. Asking for a taggregate that no store holds throws an `ArgumentOutOfRangeException`, and asking for one as another class than its own, of the same store, throws. What a read or a get for update costs is each store's own, and its documentation says it.
- **A taggregate is deleted by publishing a tevent that implements `ITaggregateDeletedTevent`,** from a method of its own, as any other change is made; the stores have no delete operation. Inside the unit of work it is then no longer found, by `Get`, `TryGet`, `GetForUpdate` or `ReferencesToAll`, and when the unit of work commits it leaves its store. A taggregate publishes nothing after its deleted tevent: such a publish throws, naming the taggregate and the tevent, and the unit of work rolls back.
- **`ITaggregateStoreBulkReader`,** which extends `ITaggregateStoreReader` with `ReferencesToAll<TTaggregate>()`: a reference to every taggregate of a class, in no particular order, whichever store keeps the class, and inside a unit of work its own view. Reading every taggregate of a class is a scan of all a store holds for most stores, so it has a reader of its own, and code that reads everything says so in what it depends on.
- **`ISnapshotable<TSelf, TSnapshot>`:** a taggregate whose whole state is taken as a snapshot and restored from one, for a store that keeps taggregates as their state. `Taggregate`'s protected `RestoreIdentity` gives an instance being restored its id, and an entity collection's `AddWhileRestoring(id)` adds a restored entity without a tevent, only while the restore lasts.
- A taggregate instance that a store serves to readers is read only: publishing on it throws, saying so.
- **`SnapshotRoundTrip.DifferencesBetweenItAndItsCopy`,** for a consumer's specifications and tools: it makes a copy of a taggregate through a snapshot, as a state store makes each unit of work's copy, and names each difference between the copy and the taggregate, none when the copy holds the state the taggregate holds, in every field of the taggregate's own classes and of its parts. It catches a field the snapshot type has no place for, and one that `TakeSnapshot` or `RestoreFrom` leaves out. A value created on its first read, a `LazyCE` or a `Lazy<T>`, is compared by its value. A specification asserts that the list is empty, and a tool that checks many taggregates reports what it finds.
- **`ITaggregateTevent` is a plain `ITevent`:** it no longer extends `IExactlyOnceTevent`, so a taggregate's tevents are published and handled synchronously within the process, and carry no identity. A hierarchy that a tevent store keeps declares `ITaggregateTeventWithIdentity` on its root interface and derives its root class from `TaggregateTeventWithIdentity`; one whose tevents are delivered to other processes declares its guarantee, such as `IExactlyOnceTevent`. `TaggregateTevent` no longer has an `Id`.
- **`IMutableTaggregateTevent` and `IMutableTaggregateTeventWithIdentity` are internal:** their members, for Compze's internal use, set the values a taggregate gives a tevent when it publishes it, and a tevent store when it reads it back.
- `TaggregateIdentifyingTevent.WrapIn` has an overload for a tevent with identity, returning the wrapped form a tevent migration hands to the tevent store.
- **A `SharedTomponentSlot` belongs to the owner's class:** declared once, in a static field, and shared by every instance, it takes the adopting wrapper tevent implementation and a `Func<TOwner, SharedTomponent<TTomponentTevent>>` that gets the shared tomponent from an owner, and a shared tomponent is constructed with `slot.In(owner)`. The owner keeps no slot object.
- **A `SharedTomponentSlot` refuses an adopting wrapper tevent implementation that doesn't implement its adopting wrapper tevent:** constructing it with another slot's wrapper, such as the billing address's for the shipping address, throws an `ArgumentException` naming the implementation. Before, the slot's tevents were wrapped as the other slot's and applied to that slot's tomponent, with no error.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.7.0-internal), Compze.Tessaging.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.Threading 0.12.0-alpha (was 0.11.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **`IMutableTeventDispatcher` and `ITeventSubscriber` are safe to use from several threads at once:** to dispatch, to register handlers and to dispose subscribers. Before, two dispatches on different threads could corrupt the dispatcher's cache of the handlers each tevent type routes to ("Operations that change non-concurrent collections must have exclusive access"), and a registration or disposal racing a dispatch could corrupt its lists of subscriptions. Handlers still run synchronously on the dispatching thread, outside the dispatcher's lock; each dispatch calls the handlers subscribed when it began. A dispatch of a tevent whose type the dispatcher has already resolved takes no lock at all, and is as fast as before.
- `IMutableTeventDispatcher.Handles` no longer lets a later `Dispatch` of a tevent nothing handles pass silently: asking about such a tevent cached an empty list of handlers for its type, and the dispatch then skipped the `TeventUnhandledException` check.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.7.0-internal (was 0.4.0-internal), Compze.Threading 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **`PublisherTevent`, `PublisherTevent<TTevent>` and `WrapTevent` leave for `Compze.Tessaging.Abstractions`.** Every tevent is wrapped before routing, which makes the wrapper a tessaging routing concept rather than a Teventive one — and they already declared a namespace neither the assembly holding them nor the concept routing them pointed at.
- `TeventDispatcherOptions` is dissolved: a single-flag enum said less than the `IgnoreUnhandled` overloads that now say it directly, including the three- and four-type forms.
- `AllowPublicSettersAttribute` is deleted, and the unreferenced `Email`/`Password` value types with it.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

- Added shared tomponents and tentities: `SharedTomponent`, `SharedTentity`, `SharedTentityCollection`, and `SharedTomponentSlot` - reusable teventive components and entities that any taggregate can own, rather than being nested in one specific taggregate's tevent hierarchy. A shared teventive's tevents are bare `ITevent`s rooted in its own hierarchy; the owner declares, per member slot, an adopting wrapper tevent (an owner tevent that is also an `IPublisherIdentifyingTevent<T>` of the shared teventive's tevents), and the slot wraps every published tevent in it and routes adopted tevents back to the shared teventive's appliers - during live publishing and history replay alike. Two same-typed members (a shipping and a billing address) are told apart by their slots' adopting wrapper types; individual tentities in a collection by the `ISharedTentityTevent<TTentityId>.EntityId` their tevents carry.
- The close-the-wrapper-type-over-the-runtime-tevent-type mechanism has one home: `PublisherIdentifyingTevent.WrapIn` - taggregates wrapping in their declared wrapper implementations and shared-tomponent slots wrapping in their adopting wrapper tevents both close their wrapper type there. `TaggregateIdentifyingTevent.WrapIn` now delegates to it.
- The dispatcher now routes exclusively by the outer (wrapper) tevent type: every tevent is wrapped in an `IPublisherIdentifyingTevent<TTevent>` before routing, a subscription to an inner tevent type is a subscription to `IPublisherIdentifyingTevent<TheInnerTeventType>`, and the wrapper is opened only at delivery to inner-typed handlers. Handlers subscribed to a type the wrapper itself satisfied (such as `ITevent`) previously received the wrapper; they now receive the inner tevent like every other inner-typed subscription.
- A tevent published without a publisher-identifying wrapper is wrapped in `PublisherIdentifyingTevent<TTevent>` closed over its runtime type. The reflection-emit `WrapperTeventImplementationGenerator` is deleted: no runtime-generated tevent type may ever be sent or persisted.
- `PublisherIdentifyingTevent<TTevent>` moved from `Compze.Teventive.Taggregates.Tevents.Public` to `Compze.Teventive.Tevents.Public` - the root wrapper is a teventive-core concept, not a taggregate one - and its type parameter is renamed `TTeventInterface` -> `TTevent` since auto-wrapping closes it over concrete tevent types. The `PublisherTypeIdentifyingTevent` static helper it replaces is deleted.
- `IMutableTeventDispatcher.Handles` now answers for the same type key `Dispatch` uses, so wrapper-typed (`ForWrapped`) subscriptions are counted; previously it keyed on the raw tevent type and under-reported them.
- `BeforeHandlers`/`AfterHandlers` subscriptions now validate their subscription type like every other subscription and match per-type: a before/after handler typed narrower than the dispatched tevent filters instead of throwing `InvalidCastException`.
- Renamed `Taggregate.WrapEvent` -> `WrapTevent` and `Taggregate.WrapperTEventImplementation` -> `WrapperTeventImplementation`; file names `ITaggregateTypeIdentifyingTevent.cs` -> `ITaggregateIdentifyingTevent.cs` and `TaggregateWrapperTevent.cs` -> `TaggregateIdentifyingTevent.cs` now match the types they declare.
- `ITaggregate` now hands wrapped tevents out of every surface: `Commit` and `TeventStream` deliver exactly the wrapped instances publishing created, and `LoadFromHistory` takes the persisted wrapped tevents and applies the stored wrapper - after a migration has rewritten history, the stored wrapper is the truth, not what the taggregate would wrap today. `ITaggregate<TTevent>.TeventStream` gains precision: `IObservable<ITaggregateIdentifyingTevent<TTevent>>`.
- Extracted the taggregate's wrapping mechanism into `TaggregateIdentifyingTevent.WrapIn(wrapperTeventImplementation, tevent)` so a tevent migration author can wrap a replacement tevent in the publisher's wrapper.
- The routing model's one translation rule has one home: `PublisherIdentifyingTevent.WrapperTypeMatchingAllWrappingsOf` - subscribing to, filtering by, or ignoring an inner tevent type means matching every `IPublisherIdentifyingTevent<TTevent>` of it.
- Added `PublisherIdentifyingTevent.Wrapped`: the normalization a boundary uses when it receives a tevent that may or may not already be wrapped - an already-wrapped tevent passes through, anything else is auto-wrapped.
- `PublisherIdentifyingTevent<>`, `TaggregateIdentifyingTevent<>`, and `ITaggregateIdentifyingTevent<>` have type-identifier mappings, so closed wrapper types can be persisted and transmitted by `TypeId`.

## 0.3.2-alpha

- Fixed packaging: the `Taggregates\_docs` markdown files were packed into the NuGet package as contentFiles, so installing the package injected linked `Taggregates\_docs\*.md` items into consuming projects. They no longer ship in the package.

## 0.3.1-alpha

- Dispatcher configuration is now immutable and supplied at creation: `IMutableTeventDispatcher.New` takes a `TeventDispatcherConfig` (option flags plus tevent types ignored when unhandled), replacing the mutating `IgnoreUnhandled`/`IgnoreAllUnhandled` registration methods.
- Renamed `ITeventHandlerRegistrar` to `ITeventSubscriber`: the object through which a party subscribes handlers to a dispatcher's tevents.
- `ITeventSubscriber` is now `IDisposable`: disposing a subscriber removes every subscription made through it from the dispatcher. Disposing twice is harmless; registering through a disposed subscriber throws.

## 0.3.0-alpha

- Initial release of extracted project
