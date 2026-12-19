# Compze.DependencyInjection

Pluggable dependency injection abstractions for [Compze](https://github.com/mlidbom/Compze).

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

A container-agnostic dependency injection abstraction with a fluent registration API, lifestyle validation, scoped service resolution, and running work in a scope of its own.

### Registration API

```csharp
// Singleton with dependency injection
Singleton.For<IUserRepository>()
    .CreatedBy<IDbConnectionFactory>(factory => new UserRepository(factory));

// Scoped with multiple dependencies
Scoped.For<IOrderService>()
    .CreatedBy<IUserRepository, IEventBus>((repo, bus) => new OrderService(repo, bus));

// Pre-created singleton instance
Singleton.For<IConfiguration>()
    .Instance(myConfig);
```

Every chain ends with its instantiation spec — `CreatedBy(...)` or `Instance(...)`. All modifiers
(`AllowSingletonDependent()`, `WithServiceResolver()`, `WithAssociatedRegistrations()`, ...) come before it,
and the terminal call returns a finished, immutable registration.

### Breaking a circular dependency

When two components need each other, neither can be constructed first. Expose one side through an
`IServiceResolver<TService>` with `.WithServiceResolver()`, and have the other side depend on that resolver
instead of the service — it is constructed immediately holding only the resolver, and resolves the real
service later, on demand:

```csharp
Singleton.For<IServiceA>()
    .CreatedBy<ServiceA, IServiceResolver<IServiceB>>(serviceB => new ServiceA(serviceB));

Singleton.For<IServiceB>()
    .WithServiceResolver()
    .CreatedBy<ServiceB, IServiceA>(serviceA => new ServiceB(serviceA));

// class ServiceA(IServiceResolver<IServiceB> serviceB) : IServiceA
// {
//    // Resolve AFTER construction, never in the constructor — that would re-form the cycle.
//    public void DoWork() => serviceB.Resolve().Handle(this);
// }
```

A resolver is exposed for **each** service type the component is registered under (so a component registered
as `For<IServiceB, IServiceB2>()` is resolvable through both `IServiceResolver<IServiceB>` and
`IServiceResolver<IServiceB2>`). Each is registered at the target's own `Lifestyle` and carries the target's
`AllowSingletonDependent()`/`AllowScopedDependent()` opt-ins, so a dependency on `IServiceResolver<TService>`
is subject to exactly the same lifestyle validation as a direct dependency: a `Singleton` still may not take
an `IServiceResolver<TScoped>`.

`WithServiceResolver()` is not a core special case — it is an ordinary extension built on
`WithAssociatedRegistrations()`, the general mechanism by which a registration spec can attach extra
registrations that are added to the container alongside it. Consumers can write their own such helpers the
same way.

### Core abstractions

- **`IComponentRegistrar`** — Register components with lifestyle and factory methods
- **`IContainerBuilder`** — Registrar plus `Build()`; the configure phase
- **`IDependencyInjectionContainer`** — The built container: composes `IRootResolver`, `IScopeFactory`, and cloning
- **`IRootResolver`** — Root-level resolution (singletons, transients)
- **`IScopeFactory`** / **`IScope`** / **`IScopeResolver`** — Create scopes, own their lifetime, resolve within them
- **`IServiceResolver<TService>`** — Typed, deferred resolver for a single service; the supported way to break a constructor-injection cycle
- **`Lifestyle`** — `Singleton`, `Scoped`, or `TrackedTransient`

### Safety features

- **Lifestyle validation** — Rejects captive dependencies at `Build()`: a `Singleton` may not depend on a `Scoped` component, and depending on a `TrackedTransient` from a `Singleton` or `Scoped` component requires the transient's explicit `AllowSingletonDependent()`/`AllowScopedDependent()` opt-in
- **Duplicate detection** — Catches double-registered service types
- **Container cloning** — Create isolated container copies for testing

### Running work in a scope of its own

```csharp
container.ExecuteInIsolatedScope(scope => scope.Resolve<IUserReader>().Find(userId)); // Scope disposed
```

For a scope paired with a transaction, a unit of work, see [Compze.UnitOfWork](https://www.nuget.org/packages/Compze.UnitOfWork).

### Disposing containers and scopes

Use `await using` for containers and scopes that may own components implementing only `System.IAsyncDisposable`.
For work in a scope of its own that might resolve such a component, use `IScopeFactoryCE.ExecuteInIsolatedScopeAsync`.
It awaits disposal after the work ends, even if it fails.

The synchronous `ExecuteInIsolatedScope` checks its scope when the work returns. If the scope needs asynchronous
disposal, the runner throws. Work that must be refused earlier, such as before it commits a transaction, requires that
of its scope itself with `IScopeResolverCE.RequireSynchronousDisposeMethodOfAllResolvedComponents`: from then on, a
request for an async-only component fails at resolution. A factory result rejected then is disposed at once. However the
scope is ended, its disposal finishes disposing rejected components before its others and reports their failures; its
`Dispose` throws while one is still disposing. A runner whose scope needs asynchronous disposal leaves that disposal to
the container, which awaits it when disposed asynchronously, refuses synchronous disposal while it is pending and
reports its failures on disposal.

Synchronous disposal calls `IDisposable.Dispose` in reverse creation order on the calling thread, including for
components implementing both interfaces. If an owned Compze component needs asynchronous disposal, the call throws
`System.InvalidOperationException` before releasing anything. You can still call `IAsyncDisposable.DisposeAsync`.
It prefers asynchronous disposal and can continue on a different thread.

The check covers components created through `Abstractions.IComponentRegistrar`. Services registered directly with
the underlying provider follow that provider's disposal rules. Use asynchronous disposal if they can require it.

## Installation

```shell
dotnet add package Compze.DependencyInjection
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.DependencyInjection.Microsoft](https://www.nuget.org/packages/Compze.DependencyInjection.Microsoft) | Microsoft DI integration |
| [Compze.DependencyInjection.Autofac](https://www.nuget.org/packages/Compze.DependencyInjection.Autofac) | Autofac integration |
| [Compze.Utilities](https://www.nuget.org/packages/Compze.Utilities) | Core utilities |

## License

Apache-2.0
