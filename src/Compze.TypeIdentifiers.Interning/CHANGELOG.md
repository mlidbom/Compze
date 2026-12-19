# Changelog

All notable changes to Compze.TypeIdentifiers.Interning will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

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

## 0.5.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.12.2-alpha (was 0.12.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.12.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.8.1-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Breaking:** Replace `TryGetInternedId(TypeId, out int)` with `IReadOnlyCollection<int> InternedIdsOf(TypeId)`. It returns all known database ids read as that type, including merged types, and an empty collection when none match. `GetOrInternId` always writes with the surviving type’s own spelling. `LoadedInternedIdsOf(TypeId)` returns the possibly incomplete in-memory set without querying, even for an unknown type. `InternedIdsOf` reloads the type and spelling tables on every miss, including repeated lookups of a never-stored type. A retired id first stored by another deployment appears after a lookup of an unknown type or id reloads the interner, or after restart.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.6.1-alpha (was 0.6.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Breaking for persistence providers.** Implement `InternerSnapshot IInternerWriteSession.LoadAll()` on the connection holding the write lock. Before minting a new id the interner checks whether another deployment has already stored the same type under another spelling, and links the current spelling to its original id. Upgrade every writer before overlapping deployments that use different spellings.
- If spellings of one stored id resolve to different types, loading stops and reports the id, spellings and types. An unresolved stored identity with the same current name also prevents minting.
- Type-filtered reads now find rows another deployment wrote under a different spelling after this deployment started. A missing current spelling triggers a read of all stored ids and spellings.
- Loading a stored type spelling now propagates type-map and assembly-load failures before a new database id can be minted. After the failure is repaired, the type keeps its original id and data stored under it remains readable.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Breaking for interner implementations:** implement `ITypeIdInterner.TryGetTypeId(internedId, out typeId)`. It returns false for an unknown ID or a stored spelling this deployment cannot resolve.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.5.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.1-alpha

- Members that only the interner's own machinery reads leave the public surface: `TypeIdInterner`'s constructor (it is resolved, never constructed by hand) and `InternerSnapshot`'s `Types` and `Spellings` projections.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.1.0-alpha

- Initial pre-release
