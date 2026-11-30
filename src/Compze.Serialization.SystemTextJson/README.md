# Compze.Serialization.SystemTextJson

System.Text.Json serialization support for the [Compze](https://github.com/mlidbom/Compze) framework: a spike, written to measure how much of Compze works on System.Text.Json.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

Compze's serializer on [System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/overview), by the same rules as Compze.Serialization.Newtonsoft:

- **Type renaming for free:** a polymorphic value's `$type` holds the type map's `TypeId` for its type, never its .NET name
- **Domain types as they are:** non-public constructors, private setters and get-only auto-properties, with no attributes needed
- **The registrars:** `SystemTextJsonSerializer()` fills the one serializer parameter an endpoint takes and the pure client's; the per-store registrars fill the tevent store's, the document db's and the memory image state store's

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Serialization.Newtonsoft](https://www.nuget.org/packages/Compze.Serialization.Newtonsoft/) | Compze's serializer on Newtonsoft.Json |
| [Compze.Tessaging](https://www.nuget.org/packages/Compze.Tessaging/) | The endpoints whose serializer parameter this package fills |
| [Compze.Teventive.MemoryImageStateStore](https://www.nuget.org/packages/Compze.Teventive.MemoryImageStateStore/) | The memory image state store whose snapshot serializer this package provides |

## License

Apache-2.0
