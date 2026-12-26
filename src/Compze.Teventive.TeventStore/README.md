# Compze.Teventive.TeventStore

The tevent store: event-sourcing persistence for [Compze](https://github.com/mlidbom/Compze) taggregates.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

This package provides the tevent store that powers Compze's teventive (type-routed event) programming model:

- **Tevent persistence** — `TeventStore` for storing and retrieving taggregate tevent streams
- **Taggregate updates** — through Compze.Teventive's `ITaggregateStoreUpdater`, one for each unit of work, which serves every taggregate store of a container; the store declares the taggregate classes it persists
- **Tevent caching** — `ITeventCache` for in-memory tevent stream caching
- **Query model generation** — Self-generating query models that automatically stay in sync with tevent streams
- **Tevent migration** — Support for tevent schema evolution and migration
- **Taggregate history validation** — Built-in validation of taggregate tevent stream consistency

### Teventive programming

Tevents use the .NET type system to declare their meaning:

```csharp
interface IUserTevent : ITaggregateTeventWithIdentity;
interface IUserRegistered : IUserTevent, ITaggregateCreatedTevent;
interface IUserImported : IUserRegistered;
```

The tevent store routes and stores these tevents based on type compatibility, enabling expressive domain modeling without manual routing.

A tevent store persists a taggregate's tevents by their identity, so their root interface declares `ITaggregateTeventWithIdentity`, and it persists only the taggregate classes declared for it, where it's composed: `TeventStore(store => store.Taggregate(dependencies => new User(dependencies)))`. A class whose instances need services of the container is declared with a registration instead, which can take as many as the constructor does: `store.Taggregate(TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies dependencies, TaxRates taxRates) => new Invoice(dependencies, taxRates)))`. The tevents are published within the process only, unless their root interface also declares a delivery guarantee, such as `IExactlyOnceTevent`, for other processes to receive them.

## Installation

```shell
dotnet add package Compze.Teventive.TeventStore
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Teventive](https://www.nuget.org/packages/Compze.Teventive) | The Teventive programming model: taggregates, tevents and tevent dispatching |
| [Compze.Tessaging](https://www.nuget.org/packages/Compze.Tessaging) | Messaging infrastructure |
| [Compze.Tessaging.Hosting.Testing](https://www.nuget.org/packages/Compze.Tessaging.Hosting.Testing) | Testing support |

## License

Apache-2.0
