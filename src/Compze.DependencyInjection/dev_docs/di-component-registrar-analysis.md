# IComponentRegistrar — Role & Design Analysis

## What It Is

`IComponentRegistrar` is the registration face of a container builder: `IContainerBuilder.Registrar`. Wiring code takes
it, registers components through it, and never needs the builder's `Build()`.

## Interface

```csharp
interface IComponentRegistrar
{
   IComponentRegistrar Register(params ComponentRegistration[] registrations);
   IComponentRegistrar Register(params Action<IComponentRegistrar>[] registrationMethods);  // default impl
   bool IsClone { get; }
   bool IsRegistered<TComponent>() where TComponent : class;
}
```

## Core Responsibilities

### 1. Fluent registration API

All methods return `IComponentRegistrar` for chaining:
```csharp
containerBuilder.Registrar
   .PgSqlDomainDatabase(connectionStringName)
   .TeventStore()
   .NamedPipeEndpointTransport();
```

The registration extension methods across Compze's libraries each extend `IComponentRegistrar`, call
`registrar.Register(...)`, and return the registrar.

### 2. Wiring delegation pattern

Two-layer API:
- **Extension method** (public, fluent) → **static `RegisterWith()`** (internal, does actual registration)

### 3. Asking what is already registered

`IsRegistered<T>()` lets a registration that several features need register it once, such as
`MsSqlDatabaseProcessLocks`, and lets a registration choose by what the container already holds: a domain database takes
its connection strings from a test database pool registered on the root, and from configuration otherwise.

`IsClone` tells a registration that it runs in a clone of a container, which got its source's registrations.

## The registrar is the builder's own

`ContainerBuilder` creates its registrar, the internal `ComponentRegistrar`, which registers in that builder alone. A
consumer can't supply a registrar of its own.

Until 2026-12-06 it could: the builders took an `IComponentRegistrar`, and `IComponentRegistrar` had
`TryGetTestingRegistrar<T>()` and `Clone()`, so that a testing registrar subclass could answer production wiring with a
testing substitute. Compze's own suite stopped using that on 2026-12-01: a test now composes its components explicitly
on the root container, by calling their published registrations, such as `PgSqlTestDatabases()`, before the production
registrations run. "Testing hosting" in `src/Compze.Hosting/dev_docs/hosting.md` says how. The hook, and what existed
only so a consumer could supply its own registrar, were then removed.

## Registration Flow

```
Extension method call (fluent API)
  → static RegisterWith() (internal wiring)
    → registrar.Register(ComponentRegistration[])
      → _builder.Register(ComponentRegistration[])     // ContainerBuilder
        → _registeredComponents.Add(...)
Build()
  → RegisterInContainer(...)                           // abstract, per DI backend
    → Autofac/Microsoft DI actual registration
```

## Relationship to IContainerBuilder

`IContainerBuilder` composes the registrar — it doesn't replace it:
- `IContainerBuilder.Registrar` exposes `IComponentRegistrar` for wiring code
- The registration extension methods target `IComponentRegistrar`, not the builder
- Wiring code takes `IComponentRegistrar` as parameter — it doesn't need `Build()` or any builder-level concept
- A clone or child container builder is a new builder of the same kind, with its own registrar, given its source's
  registrations

The registrar is a **registration-phase concern** that the builder owns.
