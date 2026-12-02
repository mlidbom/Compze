# Compze.Serialization.Newtonsoft

Newtonsoft.Json serialization support for the [Compze](https://github.com/mlidbom/Compze) framework.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

This package provides JSON serialization using [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json), configured for Compze's needs:

- **Preconfigured serialization settings** — handles non-public members, and type renaming for tevent versioning
- **Text representations** — a consumer type whose `TypeConverter` converts to and from strings is stored as its invariant text, including dictionary keys. Declare a member holding it as its own type.
- **Tessage serialization** — serializes and deserializes tevents, tommands, tueries and their results
- **The registrars** — `NewtonsoftSerializer()` fills the one serializer parameter an endpoint takes and the pure
  client's; the per-store registrars fill the tevent store's and the document db's

## C# union members

Declare a member or collection item as its C# union type. Both Compze serializers write the active value's canonical `TypeId` in `$type` and serialize the value itself in `$value`. For example, a `Destination(StreetAddress, CollectAtDepot)` has these representations.

```json
{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab01, 0","$value":{"Street":"High Street"}}
```

```json
{"$type":"61757900-fd80-45c1-8c31-e33e1db5ab02, 0","$value":{}}
```

Map the concrete case type as usual. Keeping its mapping preserves stored data across a rename. A statically declared union needs no mapping of its own unless it is itself another union's active value or part of a mapped generic identity. The same envelope holds primitive, collection and nested union cases. Consumer types need no JSON attributes.

A member declared as a custom `[Union]` class can also hold JSON `null`, which reads back as a null reference. Reading a required union member fails if the member is missing, including when a constructor restores it.

The write fails at the member if a union instance has no active case, its active type has no identity, two cases accept that type, or the member holds the union behind `object` or an interface. Reading a union instance requires the envelope and a payload that matches its identified case.

## Installation

```shell
dotnet add package Compze.Serialization.Newtonsoft
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Tessaging](https://www.nuget.org/packages/Compze.Tessaging/) | The endpoints whose serializer parameter this package fills |
| [Compze.Teventive.TeventStore](https://www.nuget.org/packages/Compze.Teventive.TeventStore/) | The tevent store whose serializer this package provides |
| [Compze.DocumentDb](https://www.nuget.org/packages/Compze.DocumentDb/) | The document db whose serializer this package provides |

## License

Apache-2.0
