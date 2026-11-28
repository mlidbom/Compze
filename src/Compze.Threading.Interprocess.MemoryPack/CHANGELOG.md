# Changelog

All notable changes to Compze.Threading.Interprocess.MemoryPack will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## Retired after 0.7.0-alpha

- **Compze.Threading.Interprocess.MemoryPack is retired, with no successor:** no code we know of used it, and the JSON serializer that comes with Compze.Threading.Interprocess, `IInterprocessObjectSerializer.Json<T>()`, keeps an interprocess object too, and needs no attributes or source generator. To upgrade, replace `MemoryPackInterprocessObject.NewGlobal(name, createDefault, …)` with `IInterprocessObject.NewGlobal(name, IInterprocessObjectSerializer.Json<T>(), createDefault, …)`, and the same for `NewLocal`; an object one serializer kept can't be read by the other, so `Delete()` the old object's file before the new code first opens it. For MemoryPack's smaller and faster binary form, implement `IInterprocessObjectSerializer<T>` with `MemoryPackSerializer.Serialize` and `Deserialize`, as this package did. There are no versions of this package after 0.7.0-alpha.

## 0.7.0-alpha

- **The package follows `IInterprocessObject<T>` into Compze.Threading.Interprocess: `Compze.InterprocessObject.MemoryPack` is `Compze.Threading.Interprocess.MemoryPack`,** and depends on Compze.Threading.Interprocess instead of the retired Compze.InterprocessObject. `MemoryPackInterprocessObject` is unchanged but for its namespace, which was `Compze.InterprocessObject.MemoryPack`. To upgrade, replace a reference to Compze.InterprocessObject.MemoryPack with one to this package, and `using Compze.InterprocessObject.MemoryPack;` with `using Compze.Threading.Interprocess.MemoryPack;`. Its earlier versions, up to 0.6.0-alpha, were published as [Compze.InterprocessObject.MemoryPack](https://www.nuget.org/packages/Compze.InterprocessObject.MemoryPack/).

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.InterprocessObject 0.9.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.5.0-alpha

- Initial pre-release. [MemoryPack](https://github.com/Cysharp/MemoryPack)-based implementation of `IInterprocessObjectSerializer<T>` for use with Compze.InterprocessObject.
