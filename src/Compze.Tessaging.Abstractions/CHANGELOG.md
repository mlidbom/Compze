# Changelog

All notable changes to Compze.Tessaging.Abstractions will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

## 0.113.0-alpha

- The documentation of `IRemotableTuery<TResult>` says that a tuery's handler can run twice for one call, and must therefore only read:
  see Compze.Tessaging's changelog.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  their code unchanged. Compze.Tessaging's changelog says how to raise them.
- **.NET's warning CA1040 (avoid empty interfaces) is suppressed on tevent interfaces,** in code that turns it on. A tevent interface may
  say all there is to say by its type. Since 0.108.0-alpha, when `ITevent` lost its one internal member, each one without members got
  the warning. A suppression of your own can go.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- **`TessageTypeDesignRules.AssertValidForSubscription(teventType)` asserts that a handler can subscribe to a tevent type:** it is an
  `ITevent`, it is an interface, and it satisfies every tessage-type design rule. It is what subscribing to the bus asserts, now
  public, for code that registers tevent handlers of its own.
- **Tessaging no longer rejects a taggregate's tevent.** `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` threw an
  `ArgumentException` for one, as did `TommandHandlerResult`. They now publish or schedule it like any other tevent, and its
  subscribers are told of a change that no taggregate made. Compze.Teventive's build warning CompzeTeventive0007 (a taggregate's tevent
  is published from outside the taggregate) still warns of it, except of a tevent held as an `ITevent`, or in code built without the
  analyzer.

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

- **A tuery or typermedia tommand can be addressed to one particular endpoint.** For an API that several endpoints serve,
  such as each running instance of an application. The tessage carries the endpoint it goes to, set when it is created, so
  the code that navigates the API takes it from a resource like any other and never names an endpoint.
  - The interfaces `IEndpointAddressedTuery<TResult>`, `IEndpointAddressedTypermediaTommand` and
    `IEndpointAddressedTypermediaTommand<TResult>`, and what they share, `IEndpointAddressedTypermediaTessage`, whose
    `Endpoint` is the endpoint's id.
  - The base classes `Remotable.NonTransactional.Tueries.EndpointAddressedTuery<TResult>`,
    `Remotable.AtMostOnce.EndpointAddressedTypermediaTommand` and
    `Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand`, each tommand also with a `TResult`.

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

- **Breaking change for compiled consumers: `PublisherTeventCE` is `PublisherTeventMI`.** Rebuild against this version. Code
  that calls `SelectTevents()` as a member needs no change. `MI` marks a mixin: extension members that are part of the
  main API of a type of ours.

## 0.95.0-alpha

- **Requires Compze.TypeIdentifiers at 0.73.0-alpha, a breaking release of its.** An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`:
  `[assembly: AssemblyTypeMapper(typeof(TheMapper), IsExhaustive = true)]`. The analyzer and its code fix check the same
  types as before. Stored type ids are unchanged.
  See the [Compze.TypeIdentifiers changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.TypeIdentifiers/v0.73.0-alpha/src/Compze.TypeIdentifiers/CHANGELOG.md#0730-alpha).

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TessageTypes.ICreateMyOwnResultTuery<TResult>` → `IResultCreatingTuery<TResult>`
  - `TessageTypes.IRemotableCreateMyOwnResultTuery<TResult>` → `IRemotableResultCreatingTuery<TResult>`
  - `PublisherTevent.WrapperTypeMatchingAllWrappingsOf` → `GetWrapperInterfaceType`
  - `PublisherTeventCE.Tevents()` → `SelectTevents()`
- Corrected the wording of the tevent interface subscription error. Diagnostics for a remote send
  of a strictly local tessage now identify `TessageValidator.StrictlyLocalTessageRemoteSendException`.

## 0.91.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.90.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

## 0.27.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.26.1-alpha

- **The documentation of the tevent publishers and the tommand senders says when the durable rows are written:** as the
  caller's unit of work commits, not as the tessage is published or sent, and that the cancellation token covers the
  participating handlers and the wait for a receiver, not the write. Compze.Tessaging made that change.

## 0.26.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.25.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- **New: `INonTransactionalTypermediaTommand` and `INonTransactionalTypermediaTommand<TResult>`, with the base classes `Remotable.NonTransactional.Tommands.TypermediaTommand` and `TypermediaTommand<TResult>`: a typermedia tommand whose handler runs outside any transaction or unit of work,** for a tommand that acts outside the database, such as starting a process or running Git. Compze.Tessaging serves it.
- **New: `IRemotableTypermediaTommand` and `IRemotableTypermediaTommand<TResult>`, the common base of `IAtMostOnceTypermediaTommand` and `INonTransactionalTypermediaTommand`:** what a typermedia navigator posts.
- **Breaking: `NavigationSpecification.Post` and `NavigationSpecification<TResult>.Post` take an `IRemotableTypermediaTommand`,** instead of an `IAtMostOnceTypermediaTommand`, so that a navigation can post either kind. Code that posts compiles unchanged; code compiled against an earlier version that calls them must be compiled again.

## 0.22.1-alpha

- **Its documentation says *tapi* where it said "contracts assembly":** the assembly of a subsystem's tessages and the values they carry, which the code that converses with the subsystem compiles against, as [compze.net's Concepts](https://compze.net/docs/concepts.html#tapi) defines it. That is the package description, the README, and the doc comments of `NavigationSpecification`, `NavigationSpecification<TResult>` and `IEndpointIdentity`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal), Compze.TypeIdentifiers 0.12.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **New here: `EndpointId` and `IEndpointIdentity`, which moved from the assembly Compze.Tessaging to the assembly Compze.Tessaging.Abstractions, in their namespace `Compze.Tessaging.Endpoints`,** so that a contracts assembly that the processes of an application share can name an endpoint with this package alone, such as the publisher a subscriber names to `OnDeliveryStartedOrResumedFrom`. Code that names them compiles unchanged, and compiled code keeps working: Compze.Tessaging depends on this package, and forwards both types here with `[TypeForwardedTo]`. Their assembly-qualified names changed, which a consumer that stores such a name would notice.
- **New here: `NavigationSpecification` and `NavigationSpecification<TResult>`, which moved from the assembly Compze.Tessaging to the assembly Compze.Tessaging.Abstractions, in their namespace `Compze.Tessaging.Typermedia`,** so that an API can publish its navigations from the contracts assembly it shares with its clients, with this package alone. They start and compose navigations as before, and Compze.Tessaging navigates them, forwarding both types here with `[TypeForwardedTo]`. Their `NavigateOn` is now Compze.Tessaging's extension member: code compiled against an earlier Compze.Tessaging that calls it must be compiled again, as Compze.Tessaging's changelog says. Their assembly-qualified names changed too.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal), Compze.TypeIdentifiers 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **`IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` document that they refuse a taggregate's tevent,** wrapped in its wrapper tevent or not, with an `ArgumentException`: the refusal is Compze.Tessaging's, and its changelog says why. Internal: the publisher through which Compze.Teventive's taggregate stores publish their taggregates' tevents.

## 0.19.0-alpha

- **New warnings of the nesting of every tevent hierarchy, a taggregate's or a plain one, on by default:** CompzeTeventive0013, a tevent interface nested in a type that is no tevent interface, such as a class; and CompzeTeventive0014, an interface that is no tevent nested in a tevent interface. A line in your `.editorconfig`'s `[*.cs]` section turns one off, such as `dotnet_diagnostic.CompzeTeventive0013.severity = none`. [Tessage types](https://compze.net/Compze/Tessaging/_docs/tessage-types.html#tevents-nest-only-in-tevents) says why.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal), Compze.TypeIdentifiers 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.1-alpha

- **The compiler gets the package's suppressor once, not twice,** in a project that reaches the package through another package or project. NuGet gives such a project the suppressor itself, so the `buildTransitive` targets that 0.18.0-alpha added gave it a second time. The targets are gone; every project that reaches the package, itself or through another package or project, still gets the suppressor.

## 0.18.0-alpha

- **New: the package suppresses the .NET SDK's warnings that the structure of every tevent hierarchy breaks on purpose, where it does, and nowhere else:** CA1715, that an interface's name starts with `I`, and CA1034, that a nested type isn't visible, on the levels of every tevent hierarchy, plain ones included, and on the tevent classes nested in the tevent classes they derive from. It gives its suppressor to every C# project that reaches it, itself or through another package or project. A tevent file needs no `#pragma` or `.editorconfig` section for them. Compze.Teventive 0.21.0-alpha brought the suppression, but only to projects that referenced Compze.Teventive themselves, so a project that declares only plain tevents never had it.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.22.0-internal), Compze.TypeIdentifiers 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.0-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Breaking: `IUnitOfWorkTeventPublisher.PublishAt` and `PublishAtAsync` take the time a tevent is due at as a `DateTimeOffset`, `earliestHandlingTime`,** as .NET's `TimeProvider` gives it, instead of a `DateTime` whose `Kind` had to be `Utc`. It is due by the publishing endpoint's clock, the `TimeProvider` in its container.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.18.3-internal), Compze.Threading 0.20.0-alpha (was 0.16.3-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Internal: the documentation of an internal type no longer refers to Compze.Serialization.Newtonsoft,** which Compze no longer supports. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- `IAtLeastOnceTommand` declares durable sending with a handler whose outside work can repeat. `IExactlyOnceTommand` inherits it and retains transactional handling. The independent and unit-of-work tommand senders take the wider type. Implementers must update those parameter types.
- `IUnitOfWorkTeventPublisher` exposes `PublishAt` and `PublishAtAsync` for scheduling plain exactly-once tevents within a unit of work. Implementers must supply both members.

## 0.13.0-alpha

- **`IUnitOfWorkTommandSender.Send` and `IIndependentTommandSender.Send`:** the synchronous form of `SendAsync`, which sends an exactly-once tommand on the calling thread, by the same paths: see Compze.Tessaging's changelog. **Breaking for implementers:** a class implementing either interface must implement `Send`.
- `IUnitOfWorkTeventPublisher.Publish` and `IIndependentTeventPublisher.Publish` document that they publish every kind of tevent, exactly-once tevents included, and run only participation handlers registered in their synchronous form.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.6.1-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- Documents when cancellation rolls back an exactly-once send or publication and when delivery becomes independent of the token.
- **Breaking:** the result type of a typermedia tuery or tommand must satisfy `where TResult : class`. Value types are refused at compile time. Nullable analysis warns on nullable reference types.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.TypeIdentifiers 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **`TessageId` carries a `TypeConverter`, to and from the text of its `Guid`,** so what reads types through `TypeDescriptor` reads one from that text, such as Newtonsoft reading a dictionary keyed by ids, or ASP.NET Core binding a route value.
- **`TessageId` is sealed, and no longer an `EntityId`:** Compze's three id types are unrelated, so a `TessageId` equals only another `TessageId` of the same value. It carries a System.Text.Json converter of its own, which writes it as its `Guid`'s string, as before.
- **`StrictlyLocal.Tueries.EntityLink<TResult>` requires an `IEntity`,** as `IEntity<Guid>` is gone.
- **`TaggregateLink.TaggregateId` is an `EntityId`,** as `TaggregateId` is gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **`IAtMostOnceTessage` and `IExactlyOnceTessage` say that what commits at most once, or exactly once, is the handler's transactional effects.** `IAtMostOnceTessage` said the tessage was handled at most once, through deduplication, which only exactly-once tessages have. A handler that throws is run again, in a new transaction, so what it does outside its transaction can happen more than once.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.17.0-internal (was 0.14.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **The TessageBus senders and publishers take a `CancellationToken`, last and defaulted:** `SendAsync` on `IUnitOfWorkTommandSender` and `IIndependentTommandSender`, and `PublishAsync` on `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher`. The handlers a send or a publish runs in the caller's execution are handed it, and cancelling it fails the send or publish with an `OperationCanceledException`, rolling back its unit of work. A class of a consumer's own that implements one of them must take the token.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **The documentation of `IAtLeastOnceTessage` and `IExactlyOnceTessage` says what the guarantee is:** handled in order, the handling retried while it fails for as long as the receiving endpoint's retry policy allows, and then marked failed, giving up its place in the order. It said only that the infrastructure guarantees it through retries.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.13.0-internal (was 0.12.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **`TessageId` loses its parameterless constructor, which made a new version 7 id: `TessageId.New()` makes one now.** System.Text.Json, finding the constructor, read every `TessageId` back as a new one, with nothing failing. It now writes and reads a `TessageId` as its `Guid` string, with the `EntityIdJsonConverter` of Compze.Abstractions, which `TessageId` carries. Its constructor's parameter is named `value`, where it was `id`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.0-alpha), Compze.Internals.SystemCE 0.12.0-internal (was 0.8.0-internal), Compze.Threading 0.14.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **The namespaces drop the `.Abstractions` segment: the type system is `Compze.Tessaging` itself.** The
  `ITessage` hierarchy, `TessageId` and the base-class families now declare `namespace Compze.Tessaging`; the
  send/publish contracts are `Compze.Tessaging.TessageBus`; the inspectors are `Compze.Tessaging.Validation`.
  Declaring a tessage is the most common consumer act in the framework, and it deserves the paradigm's root
  namespace — the package name stays `Compze.Tessaging.Abstractions` only while the project topology settles.
- **The package exists: the tessage type system leaves `Compze.Abstractions` and gets its own home.** The `ITessage` hierarchy, the delivery-guarantee and transactional markers, the `TessageTypes` base-class families, `TessageId`, the publisher-identifying tevent wrapper, the publisher/sender contracts, and the `Validation/` inspectors all moved here from `Compze.Abstractions.Tessaging.Public` and `.Validation`, into the namespaces `Compze.Tessaging.Public` and `Compze.Tessaging.Validation`. What earns the split is that declaring tessages must not mean depending on the engine that delivers them: an application's shared contracts assembly needs the type system alone, and `Compze.Teventive` — which raises tevents with no endpoint anywhere — is the same case inside the framework.
- **`PublisherTevent` and `PublisherTevent<TTevent>` now live in the assembly whose namespace they claim.** They declared `namespace Compze.Teventive.Tevents.Public` while shipping in `Compze.Abstractions`, and were the only declarers of that namespace — a name that pointed at neither the assembly holding them nor the concept routing them. They are `Compze.Tessaging.Public` now: every tevent is wrapped before routing, which makes the wrapper a tessaging routing concept.
- **`PublisherIdentifyingTeventCE` is `PublisherTeventCE`.** The concept was renamed `IPublisherTevent`/`PublisherTevent` earlier; the extension class kept the retired synonym.
- **The tessage-type design rules become a first-class testing surface.** `TessageTypeDesignRules` is public — what a consumer runs their own tessage types through — while `TessageTypeInspector` and `TessageValidator` go internal: the rules are the surface, the inspector is machinery.
- **The handler-registration interfaces leave for `Compze.Tessaging`.** `ITessageHandlerRegistrar` and `ITransactionIgnoringTeventHandlerRegistrar` (with their extension classes) are registration surfaces of the engine, not of the type system; each communication style declares its own registrar there now.
- `ITyperMediaTessage<TResult>` is `ITypermediaTessage<TResult>`: one casing for one concept.
- The result-bearing strictly-local tommand kind exists again — `IStrictlyLocalTommand<TResult>` and `StrictlyLocalTommand<TResult>`. Strictly-local tessages never cross a process boundary, so they are exempt from the rule that forbids requiring and forbidding a transactional sender at once.
- `IExactlyOneReceiverTessage`: the marker the single-handler kinds share, and what peer memory answers the single-handler question for.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-alpha

- `ITransactionIgnoringTeventHandlerRegistrar` — registers transaction-ignoring tevent handlers: observation, the one subscription-side opt-down from a tevent type's declared delivery guarantee (see `src/Compze.Tessaging/dev_docs/tevent-delivery-model.md`). A separate registrar from `ITessageHandlerRegistrar`, deliberately: opting out of every delivery guarantee is visible and off the common surface. `TransactionIgnoringTeventHandlerRegistrarCE` gives it the same resolved-dependency convenience overloads the ordinary registrar has.
- `TessageHandlerRegistrarWithDependencyInjectionSupport` is removed: it added literally nothing to a raw `ITessageHandlerRegistrar`. The resolved-dependency `ForTevent`/`ForTommand` convenience overloads now extend `ITessageHandlerRegistrar` itself (`TessageHandlerRegistrarCE`), and every surface that handed out the wrapper hands out the interface.

## 0.2.0-alpha

- Initial pre-release
