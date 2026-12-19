# Changelog

All notable changes to Compze.TypeIdentifiers will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.70.0-alpha

- Depends on nothing of Compze.Internals: it takes Compze.SystemBX and Compze.Threading from the utilities directly, where it had them
  through Compze.Internals.SystemBX.
- `ITypeMap` lists the types it can list in advance: `TypesMappedToAGuidOfTheirOwn`, `TypesOfTheAssembliesDeclaredStableNamed` and
  `OpenGenericTypesMappedToAGuidOfTheirOwn`, and says with `KeepsTheNameOf` which types' ids are their .NET names. A serializer that must
  know beforehand every type a value may have, such as one built on System.Text.Json's polymorphism, needs them.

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

## 0.14.0-alpha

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

## 0.13.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.SystemCE 0.35.0-internal (was 0.33.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.2-alpha

- **A type map gives an array or a constructed generic type of a plugin's types the id it has in the default context:** for an
  assembly loaded into an `AssemblyLoadContext` of its own, such as a plugin's, `ITypeMap.TryGetId` threw for an array or a
  constructed generic type of its types, rather than returning false, and `GetId` threw, unless the caller first entered that
  context with `EnterContextualReflection`. Such an id is now built from the type itself, whichever context is current. No id
  changes: what was stored reads back as before.
- **`TryGetId` returns false wherever `GetId` throws:** both are now one computation. A generic type constructed with a generic
  type's or method's parameter, such as `List<TKey>` with `Dictionary<,>`'s `TKey`, has no id: `GetId` throws an
  `InvalidOperationException` saying why, where it threw a `NullReferenceException`, and `TryGetId` returns false, where for some
  it returned true.

## 0.12.1-alpha

- **`AssemblyTypeMapperAttribute.MapsEveryTypeThatCanBeAValue`'s doc comment says *tapi* where it said "the contract of an API":** the assembly of a subsystem's tessages and the values they carry. Nothing else changed.

## 0.12.0-alpha

- **An assembly can have every type that can be a value checked for a type id as it is written:** with
  `[assembly: AssemblyTypeMapper(typeof(TypeIds), MapsEveryTypeThatCanBeAValue = true)]`, the package's analyzer warns of each such
  type the mapper doesn't map, CompzeTypeIdentifiers0001, and its code fix maps it to a new GUID, in Rider, Visual Studio or with
  `dotnet format analyzers --diagnostics CompzeTypeIdentifiers0001`. The fix only adds to the mapper: no existing mapping is
  removed or changed. Where the analyzer can't tell what the mapper maps, such as a registrar passed on to another method, it
  warns there, CompzeTypeIdentifiers0002, and of no type. See [Type ids](https://compze.net/Compze/TypeIdentifiers/_docs/type-ids.html).
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.29.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Every type map identifies Compze.SystemCE's `ImmutableValueEqualityList<T>`, where Compze.Internals.SystemCE's moved, by the GUID it identified it by before,** so what was stored with its `$type` reads back as the moved type.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.27.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Every type map identifies Compze.Internals.SystemCE's `ImmutableValueEqualityList<T>`, as `ListWithValueEquality<T>` is now named, by the GUID it identified it by before,** so what was stored with its `$type` reads back as the renamed type.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.27.0-internal (was 0.25.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Every type map identifies Compze.Internals.SystemCE's `ListWithValueEquality<T>`,** mapped to a GUID of its own, with no declaration of the consumer's: Compze's serializer writes one behind an interface, such as `IReadOnlyList<T>`, with its `$type`. Compze.Internals.SystemCE can't declare its own mappings, as Compze.TypeIdentifiers is built on it, so each `TypeMapBuilder` starts with them. Declaring that assembly stable-named throws, as declaring any assembly both mapped and stable-named does.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.25.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.21.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **`TypeMapBuilder.Build()` gives one map for equal declarations:** where a map whose mappings, retired GUIDs and stable-named assemblies all equal the builder's is in use in the process, `Build()` returns that map rather than a new one. Maps of equal declarations answer every question alike, so what is built for a map, such as Compze's serializer's System.Text.Json options, is built once for every container that declares the same. The maps are held weakly: one that nothing uses any longer is collected, and lets go of the types it maps, so that an assembly loaded to be unloaded again, such as a plugin's, still can be. A stable spelling read in a contextual reflection context (`AssemblyLoadContext.EnterContextualReflection`) now resolves in that context, also where the map read it before in another: as a plugin's context loads its own copy of an assembly, or fails to load it.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.21.1-internal (was 0.20.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.20.0-internal (was 0.18.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- The interner can distinguish a retired GUID inside an array or generic argument from an earlier spelling of the same type. When another deployment first stores a retired type under a new id, bulk document filters that already know the surviving type see the new rows after the interner reloads on an unknown type or id, or after restart.

## 0.6.0-alpha

- Looking up a stable type whose assembly is present but whose dependencies cannot load now reports the loader failure. A genuinely absent assembly or type still gives `false` from `TryGetId`.

## 0.5.0-alpha

- Both `ITypeMap.TryGetId` overloads now recognize constructed stable generic types such as `List<int>` when all type arguments have identities, as `GetId` does.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **`ITypeMap.TryGetId(string, out TypeId)` resolves a type-id string without throwing:** it returns false where `GetId(string)` throws because the string names a type the map can't resolve, such as a GUID it has no mapping for. A string that isn't a type-id string at all still throws a `FormatException`.
- **A type that nothing reading stored data could build back is refused an identity:** `GetId` throws, saying why, and `TryGetId` returns false. That is a type the compiler makes, such as an anonymous type, a closure, the sequence of a `yield` method or the list a collection expression builds, and a non-public type of .NET's own, such as the sequence of a LINQ query: its `$type` would have been stored, and failed only when read.
- **`IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs<T>(retiredTypeId)` reads a persisted `$type` holding the GUID of a type that no longer exists as a `T`,** alone or as a generic argument: for when a mapped type is merged into another, as a renamed type keeps its GUID. `T` is still written with the GUID of its own mapping, which the same assembly must declare with `Map<T>`, and a retired GUID can't be mapped again.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.17.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **`ITypeMapper`/`TypeMapper` give way to `TypeMapBuilder` and an immutable `ITypeMap`.** A map is built once from every component's declared requirements and never mutated afterwards, so what a container persists a type as no longer depends on which component registered first. Composing the map from those declarations is `Compze.TypeIdentifiers.DependencyInjection`.
- `UseStableNameStrategyForPublicKeyToken` is deleted: nothing declares publisher-wide type-name stability by signature.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.1.0-alpha

- Initial pre-release
