# Changelog

All notable changes to Compze.DependencyInjection.Microsoft will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.69.0-alpha

- **No longer depends on Compze.Internals.Logging or Compze.Internals.SystemBX.** It used nothing of the first, and has a
  copy of the one helper it used of the second. Code that used either package through this one references it directly.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- **Breaking.** `MicrosoftContainer.Dispose` and synchronous disposal of its scopes now call
  `IDisposable.Dispose` on the caller's thread. An owned async-only Compze component causes
  `System.InvalidOperationException` before disposal. Use `await using` or `IAsyncDisposable.DisposeAsync`.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.16.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Underscore 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.30.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.24.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **A registration of a lifestyle the adapter doesn't know fails with an `ArgumentOutOfRangeException` that names the `registrations` argument,** where it named `Lifestyle`, which is no parameter.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **The service provider no longer disposes the `MicrosoftContainer` that owns it:** the container's own services are registered as instances, so disposing the container disposes the provider, never the other way around, as in Compze.DependencyInjection.Autofac. A host that disposes the provider it got from `MicrosoftServiceProviderFactory` so leaves the container undisposed, and a resolve through it fails with the provider's `ObjectDisposedException`.
- **Implements Compze.DependencyInjection's `DisposeComponents()` and `DisposeComponentsAsync()`,** so that disposing the container first stops the singletons whose stop needs it.
- **Breaking: `IMicrosoftContainerInternals.ServiceProvider` is an `IKeyedServiceProvider`,** which the service provider it returns always was. Code that read it as an `IServiceProvider` compiles as before.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.16.0-alpha), Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.21.1-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Breaking: `MicrosoftContainerBuilder` takes no registrar:** create it with `new MicrosoftContainerBuilder()`. It creates its own, as Compze.DependencyInjection no longer lets a consumer supply a registrar of its own, nor ask it for a testing registrar.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.1-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.19.0-internal (was 0.17.0-internal), Compze.Threading 0.17.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Fixed: resolving a singleton through multiple service types preserves its disposal ownership.** The container disposes a factory-created singleton once and leaves a supplied instance for its owner to dispose. Requires Microsoft.Extensions.DependencyInjection 11.0.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.17.0-internal, which no longer has `caf()` and its awaitables:** they moved to Compze.Threading. The previous version fails at runtime beside it, with a `TypeLoadException` or `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.1-alpha (was 0.9.0-alpha), Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.8.0-internal), Compze.Threading 0.14.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- No longer references Microsoft.Extensions.DependencyInjection.Abstractions, which .NET 11's shared framework includes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- `MicrosoftContainer.CreateCloneContainerBuilder` is `protected`: only the base class calls it, so it leaves the public surface. Breaking for anyone who called it directly, which the narrowing established nobody does.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.5.0-alpha

### Added

- **Native support for component sets**, added to [Compze.DependencyInjection](https://www.nuget.org/packages/Compze.DependencyInjection/) 0.6.0-alpha: a `ForSet<TService>()` registration is added as an additional `ServiceDescriptor` under its service type, resolved back via `IServiceProvider.GetServices` — no adapter-specific workaround was needed, `IServiceCollection` already supports multiple descriptors sharing a service type natively.

## 0.4.0-alpha

- Compatible with the deferred `IServiceResolver<TService>` resolution added in [Compze.DependencyInjection](https://www.nuget.org/packages/Compze.DependencyInjection/) 0.4.0-alpha; no adapter changes were required. Version bumped in lockstep with the Compze.DependencyInjection package family.

## 0.3.0-alpha

### Changed

- Adapter rewritten for the new [Closure Composition Model](https://www.nuget.org/packages/Compze.DependencyInjection/) in Compze.DependencyInjection 0.3.0-alpha. The Microsoft adapter is now a thin wrapper around `Microsoft.Extensions.DependencyInjection` — no `AsyncLocal` scope tracking, no scope push/pop, no event subscriptions. Scope lifetime is owned by the caller via `IScope`.
- Hosting integration moved to the new [Compze.DependencyInjection.Microsoft.Extensions.Hosting](https://www.nuget.org/packages/Compze.DependencyInjection.Microsoft.Extensions.Hosting/) package.

### Renamed

- Package renamed from [Compze.Utilities.DependencyInjection.Microsoft](https://www.nuget.org/packages/Compze.Utilities.DependencyInjection.Microsoft/). Previous releases under the old name: up to 0.2.0-alpha.1.

## 0.2.0-alpha.1 *(as Compze.Utilities.DependencyInjection.Microsoft)*

Refactoring.

## 0.1.0-alpha.4 *(as Compze.Utilities.DependencyInjection.Microsoft)*

- Initial pre-release
