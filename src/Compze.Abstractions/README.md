# Compze.Abstractions

Foundational abstractions for the [Compze](https://github.com/mlidbom/Compze) framework.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

- **Entity and identity types** — `EntityId` and the `Entity<>` base class
- **`Option<T>`** — a value that may be absent: `Some` holding the value, or `None`. Return a value or `Option.None`,
  turn a value that may be null into one with `Option.FromNullable`, and match both cases in an exhaustive switch
- **Time abstractions** — `IUtcTimeTimeSource`, and the testing time source that overrides it
- **Configuration** — `IConfigurationParameterProvider`, the extension point a host fills to answer connection-string
  and parameter lookups

The tessage type system (`ITessage`, `ITevent`, `ITommand`, `ITuery` and the full hierarchy) is **not** here —
it lives in `Compze.Tessaging.Abstractions`.

## Installation

```shell
dotnet add package Compze.Abstractions
```

## License

Apache-2.0
