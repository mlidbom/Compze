# Compze.Serialization.SystemTextJson

System.Text.Json serialization support for the [Compze](https://github.com/mlidbom/Compze) framework.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

This package provides Compze's serializer, on System.Text.Json. It writes and reads everything Compze keeps or sends of a
consumer's types, under these rules:

- **Type renaming without broken data** — a value's type is stored as its type map identity, never its .NET name
- **Typermedia results and received tevents** — the reader skips members it doesn't know, including in nested values.
  A type that declares `[JsonExtensionData]` still collects them.
- **Tommands, tueries and stored values** — an unknown member fails the read unless the type takes it in with
  `[JsonExtensionData]` or explicitly discards it with `[RemovedMembers("…")]`. This includes the publisher reading
  a tevent it stored or scheduled for publication.
- **Plain collections behind collection interfaces** — a `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>` behind the BCL's collection interface of the same kind, such as `IReadOnlyList<T>`, and the list a collection expression makes for the list interface it is declared as, are written as System.Text.Json writes them, with no type identity, so their item types need no mapping. Any other collection behind an interface, an array included, is written with its type identity and read back as its own type
- **Immutable value equality lists** — Compze.SystemBX's `ImmutableValueEqualityList<T>` is written as the JSON array of its items and read back as itself. Declare a member as the type itself, never as an interface, such as `IReadOnlyList<T>`, which hides the equality the member relies on. One stored behind an interface anyway keeps its type identity, which every type map knows, and reads back as itself, so that nothing is lost
- **Collections that can't be built by adding their items one by one** — the BCL's read-only wrappers, `ReadOnlyCollection<T>`, which `List<T>.AsReadOnly()` returns, `ReadOnlyObservableCollection<T>`, `ReadOnlySet<T>` and `ReadOnlyDictionary<TKey, TValue>`, and `ConcurrentBag<T>` are written as System.Text.Json writes them and read back as themselves, which System.Text.Json alone refuses to do. The stacks, `Stack<T>`, `ImmutableStack<T>` and `ConcurrentStack<T>`, are written top first, as they enumerate, and read back with the same item on top, where System.Text.Json alone reads them back upside down. The frozen collections, `FrozenSet<T>` and `FrozenDictionary<TKey, TValue>`, are refused at write, as is every value of a type that nothing reading stored data could build, with a message naming the path of the member that holds it: store their items instead, such as in a `HashSet<T>` or a `Dictionary<TKey, TValue>`
- **Inline JSON** — members declared as `JsonElement`, `JsonDocument`, `JsonNode`, `JsonObject`, `JsonArray` or `JsonValue` store the JSON they hold. Declare a member as `JsonNode` when its CLR value can produce an object or an array. A `JsonValue` member must produce a scalar.
- **Value types with a text representation** — a consumer type whose `TypeConverter` converts to and from strings is stored as its invariant text, including dictionary keys. Declare a member holding such a value as its own type so the reader knows which converter restores it.
- **Custom JSON converters** — System.Text.Json's string-enum converter is honoured. A consumer's own JSON converter defines the JSON it handles directly, including type identifiers and checks for unknown members.
- **The registrars** — `SystemTextJsonSerializer()` fills the one serializer parameter an endpoint takes and the pure
  client's; the per-component registrars fill Tessaging's, Typermedia's, the tevent store's, the document db's and the
  taggregate snapshots' serializers

## C# union members

Declare a member or collection item as its C# union type. Compze's serializer writes the active value's canonical `TypeId` in `$type` and serialize the value itself in `$value`. For example, a `Destination(StreetAddress, CollectAtDepot)` has these representations.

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
dotnet add package Compze.Serialization.SystemTextJson
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Tessaging](https://www.nuget.org/packages/Compze.Tessaging/) | The endpoints whose serializer parameter this package fills |
| [Compze.Teventive.TeventStore](https://www.nuget.org/packages/Compze.Teventive.TeventStore/) | The tevent store whose serializer this package provides |
| [Compze.DocumentDb](https://www.nuget.org/packages/Compze.DocumentDb/) | The document db whose serializer this package provides |
| [Compze.Serialization.SystemTextJson.Testing](https://www.nuget.org/packages/Compze.Serialization.SystemTextJson.Testing/) | Serialization samples: what your stores wrote, kept in files and read back by every later build, so that a change that would keep a new build from reading it fails a specification |

## License

Apache-2.0
