# Changelog

All notable changes to Compze.Abstractions will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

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

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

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

- **Breaking: `RemovedMembersAttribute` moved to Compze.Internals.Serialization,** in the namespace
  `Compze.Internals.Serialization`, with the serializer that honours it. Change your `using Compze.Abstractions.Serialization;`
  to `using Compze.Internals.Serialization;`.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- **Breaking.** `IConfigurationParameterProvider` is gone. The SQL domain database declarations by a connection string's
  name, such as `PgSqlDomainDatabase("Accounts")`, read .NET's `IConfiguration` instead.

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

- **No longer depends on Compze.DependencyInjection,** which it never used. A project that got Compze.DependencyInjection
  only through Compze.Abstractions references it directly.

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

## 0.18.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.30.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha), Compze.TypeIdentifiers 0.12.2-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.19.0-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.22.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha), Compze.TypeIdentifiers 0.11.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.17.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.0-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Breaking: the time source is gone:** `IUtcTimeTimeSource`, `DateTimeNowTimeSource`, the static `UtcTimeSource` with its testing override, and `ManualUtcTimeSource`. Compze reads and waits on time through .NET's `TimeProvider`, which a container registers, `TimeProvider.System` when it registers none. A test registers a `FakeTimeProvider`, from Microsoft.Extensions.TimeProvider.Testing, so that its code and Compze's see the same time.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **`Option.FromNullable(value)` turns a value that may be null into an `Option<T>`:** `None` for null, and `Some` holding the value otherwise. It takes a reference that may be null, such as `string?` or an interface, and a `Nullable<T>`, such as `int?`. Where your own code produces the null, returning an `Option<T>` from there is usually the better fix.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Internal: no access to its internals for Compze.Serialization.Newtonsoft,** which Compze no longer supports, and the documentation of internal types no longer refers to it. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- Setting `ManualUtcTimeSource.UtcNow` wakes a Tessaging inbox configured to use that clock, so a test can advance directly to a scheduled publication or retry.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.6.1-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- `ManualUtcTimeSource` in `Compze.Abstractions.Time.Testing` supplies a UTC clock tests can set and workers can read across threads, with microsecond precision.
- `Option<T>` represents a value with `Some.Value` and absence with `None`. Return a value or `Option.None`, and match both cases in an exhaustive switch. Both serializers use the built-in type mappings for the cases.
- **`EntityId.Parse` and `EntityId.TryParse` read a non-empty `Guid` from text.** `EntityId` implements `IParsable<EntityId>`, so ASP.NET Core minimal APIs can bind it from route and query strings.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.TypeIdentifiers 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Internal: the reason Compze's serializers give when they refuse to write a single value, such as a number, a text or an id, behind a member declared as `object`, an interface or an abstract class,** which Compze.Serialization.Newtonsoft and Compze.Serialization.SystemTextJson of this release require. Nothing public changes.

## 0.6.0-alpha

- **`EntityId` carries a `TypeConverter`, to and from the text of its `Guid`,** so what reads types through `TypeDescriptor` reads one from that text, such as Newtonsoft reading a dictionary keyed by ids, or ASP.NET Core binding a route value.
- **`[RemovedMembers("Discount")]` names the members a type no longer has,** which what Compze's serializers stored of it may still hold: they skip a stored member of such a name, where they refuse any other member the type doesn't have. A type also skips the members its base types name.
- **`TentityId` and `TaggregateId` are gone: every entity, tentity and taggregate is identified by an `EntityId`.** Replace both with `EntityId`, and `TaggregateId.New()` with `EntityId.New()`. Identity belongs to the entity: what a tentity or a taggregate adds says nothing about it.
- **`EntityId` is sealed, and derives from nothing: Compze's three id types, `EntityId`, `TessageId` and `EndpointId`, are unrelated,** so an id of one kind can't be passed, compared or stored as one of another, and `entityId == tessageId` doesn't compile. Ids that derived from `EntityId`, `TentityId` or `TaggregateId` become `EntityId`s.
- **`EntityId<TPrimitive>`, `ValueWrapper<TValue>`, `IEntity<TKeyType>` and `Entity<TEntity, TKey>` are gone:** an entity's id is an `EntityId`, of a `Guid`. `IEntity.Id` is an `EntityId`, and `Entity<TEntity>` is the one base class.
- **`EntityIdJsonConverter` is internal:** `EntityId` still carries it, and System.Text.Json writes an `EntityId` as before, but no id type of your own derives from `EntityId` to carry it.
- **Two ids are equal only when they are of the same type and value.** They were equal when the type of one derived from the other's, so ids of three types could each equal the next and not the last, and a `HashSet` held one or two of them depending on the order they were added in.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.17.0-internal, which no longer has `caf()` and its awaitables:** they moved to Compze.Threading. The previous version fails at runtime beside it, with a `TypeLoadException` or `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.1-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.12.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **`EntityId`, `TentityId` and `TaggregateId` lose their parameterless constructors, which made a new random id: `EntityId.New()`, `TentityId.New()` and `TaggregateId.New()` make one now.** A serializer that found such a constructor built the id with it, and one that couldn't set `Value` afterwards, as System.Text.Json can't, read every id back as a new random one, with nothing failing. Replace `new TaggregateId()` with `TaggregateId.New()`. A `New()` that an id type of your own derived from them declares now hides theirs: declare it `new`.
- **System.Text.Json writes an `EntityId<TPrimitive>`, `EntityId`, `TentityId` or `TaggregateId` as the primitive value it wraps, such as a `Guid` string, and reads it back as the same id, also as the key of a dictionary, with no converter of your own:** each carries the new `EntityIdJsonConverter` as its `[JsonConverter]`. Where it read them at all, it wrote them as an object holding their `Value`. System.Text.Json doesn't inherit the attribute, so an id type of your own derived from them carries it too: `[JsonConverter(typeof(EntityIdJsonConverter))]`. The converter reads an id through its type's constructor that takes the primitive value alone, and an id type without one fails the first time System.Text.Json serializes it. A converter of your own for these types, in your `JsonSerializerOptions`, still takes precedence, and can be deleted.
- **Their constructors' parameter is named `value`, as the `Value` it sets,** where it was `id`, and `primitiveValue` for `EntityId<TPrimitive>`: Newtonsoft.Json, with no parameterless constructor to use, reads the ids through the constructor, matching its parameter to `Value` by name. A call that names the argument, such as `new TaggregateId(id: guid)`, names it `value` now.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Built against the renamed `SyncOrAsyncCE.ToCompletedTaskFunc` of Compze.Internals.SystemCE, which was `AsAsync`:** the released version calls the old name, which the new Compze.Internals.SystemCE no longer has, and would fail beside it with a `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.10.0-internal (was 0.8.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **The tessaging content leaves: this package is the identity, time and serialization primitives now.** The tessage type system (the `ITessage` hierarchy, the `TessageTypes` families, `TessageId`, the publisher-identifying tevent wrapper, the publisher/sender contracts, and the tessage validation) moved to the new `Compze.Tessaging.Abstractions`. The endpoint contracts — `IEndpoint`, `IEndpointHost`, `EndpointId`, `EndpointConfiguration`, `ReadinessTypes`, `EndpointNotReadyWithinPatienceException`, and the discovery trio `EndpointAddress`/`IEndpointRegistry`/`IEndpointAddressAnnouncer` — moved into `Compze.Tessaging` itself (`Compze.Tessaging.Endpoints` and `Compze.Tessaging.Endpoints.Discovery`), as did `ITessagingSerializer` and `ITypermediaSerializer`. An endpoint is a tessaging concept — the immediate-consistency boundary of the consistency law — so `Compze.Abstractions` was never its truthful home. What remains here is what the rest of the framework genuinely shares: `EntityId` and its branches, the `Entity<>` base classes, `ValueWrapper<>`, `IUtcTimeTimeSource` with its testing overrides, and `IConfigurationParameterProvider`.
- **The serializer ports go internal.** `IJsonSerializer`, `IDocumentDbSerializer` and their kin are machinery: a consumer picks a serializer package, never an implementation of a port. The packages that implement them reach them through `InternalsVisibleTo`.
- `IConfigurationParameterProvider` moves from `Compze.Abstractions.Configuration.Internal` to `Compze.Abstractions.Configuration`. It is a genuine extension point every real host composes against, so a namespace saying internal was a lie about it.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `IEndpointRegistryAndAnnouncer` — a registry with both faces of endpoint discovery: the `IEndpointRegistry` read side and the `IEndpointAddressAnnouncer` write side — what an endpoint participates in (`ParticipateIn(...)`). `ITestingEndpointHost.EndpointRegistry` exposes the testing host's own such registry, which every endpoint in the host participates in.
- `IEndpointRegistry.AwaitPossibleMembershipChange(timeout, cancellationToken)`: how a router waits between reconciliation passes. A registry that can observe its own changes wakes its waiters at signal latency, so topology changes propagate nearly instantly; the default implementation waits out the timeout — right for a registry whose membership never changes on its own initiative. The timeout is not merely a fallback: no signal can announce a crashed process, and a failed connection needs a retry no membership change will trigger, so the periodic pass it drives must exist regardless.
- Declaring no `IEndpointRegistry` now means the endpoint discovers nothing and only serves that communication style — the configuration fallback (`AppConfigEndpointRegistry`, a never-implemented placeholder that crashed the endpoint at start) is deleted. Tessaging keeps one nuance: the router still maintains the connection to the endpoint's own inbox, an address that needs no discovery, so self-sent exactly-once tommands route normally.
- `ITransactionIgnoringTeventPublisher` — the publish escape hatch: publishes immediately and unconditionally, with the ambient transaction suppressed, so the tevent is emitted even if the caller's transaction rolls back. For tracing/monitoring infrastructure that must emit now; a separate interface deliberately, so depending on it makes "this code emits out-of-band" visible in a constructor signature. Rejects any tevent implementing `IMustBeSentTransactionally` — immediate, unconditional delivery structurally cannot back a transactional send. See `src/Compze.Tessaging/dev_docs/tevent-delivery-model.md`.
- `ITeventPublisher` — the one way to publish a tevent, for anything that publishes (the tevent store forwarding committed taggregate tevents is just its most common client). It routes each tevent by the delivery contract the tevent's type declares: synchronous in-process delivery within the caller's transaction always (plus observation, outside it); durable remote delivery for an `IExactlyOnceTevent` and best-effort transient remote delivery for any other `IRemotableTevent` when the endpoint's composition wires the legs. See `src/Compze.Tessaging/dev_docs/tevent-delivery-model.md`.
- Typed endpoint composition: `ComposeEndpoint(it => it.NamedPipeEndpointTransport().SqliteEndpointDatabase(...))` returns an `EndpointFoundation` whose type carries the endpoint's declared database engine — the features added on it (e.g. `AddExactlyOnceTessaging`) bind their engine pairings through the compiler, and a mismatched pairing does not compile. Includes the serializer-slot interfaces (`ITessagingSerializerSlot`, `ITypermediaSerializerSlot`) through which serializer packages offer their implementations inside a feature's compose lambda.
- `IEndpointComponent`/`IEndpoint`: announcement is its own host-wide lifecycle phase — listening, then announcing (`AnnounceAddressAsync`), then sending, with retraction (`RetractAddressAsync`) mirroring on stop before any sending stops. Every endpoint's listening completes before any announcement, and every announcement before any sending — so an announced address is always one that is actually listening, and a router's first look at an `IEndpointRegistry` when sending starts sees every endpoint its host announced, never a partial membership decided by start-up racing.
- `IEndpointAddressAnnouncer`: the announcement timing contract is host-ready rather than endpoint-local — the announced address is the endpoint's one transport-server address, serving every distributed capability the endpoint speaks, announced in the host's announcing phase (above).
- Added the `Tevents()` projection: a sequence of `IPublisherIdentifyingTevent<TTevent>` wrappers projects to the wrapped inner tevents.
- The delivery-tier interfaces now document their settled contracts: `IAtMostOnceTessage` (kept for best-effort send + receiver dedup — the UI double-click case) and `IExactlyOnceTessage` (the durable tier) point at the tevent delivery model (`src/Compze.Tessaging/dev_docs/tevent-delivery-model.md`), replacing the stale open-question comments that document answered.
- The publisher-identifying wrapper carries only publisher identity, not delivery-guarantee markers: `IPublisherIdentifyingTevent<out TTevent>` is the sole wrapper interface, and it has a type-identifier mapping so closed generics over it can travel in persisted and transmitted type references. A tevent's delivery guarantee lives on the tevent itself and is read via covariance (`IPublisherIdentifyingTevent<IExactlyOnceTevent>`); the earlier `IRemotablePublisherIdentifyingTevent<>`/`IExactlyOncePublisherIdentifyingTevent<>` tiers, which re-declared the inner's guarantee interfaces onto the wrapper, are removed.

## 0.1.0-alpha

- Initial pre-release
