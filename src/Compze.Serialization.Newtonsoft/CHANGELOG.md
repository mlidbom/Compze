# Changelog

All notable changes to Compze.Serialization.Newtonsoft will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.11.0-alpha

- Fixed reading previously stored arrays and read-only lists whose item type has a System.Text.Json converter that Newtonsoft cannot use. The DocumentDb bulk reader can now read those documents. `Get<T>` still refuses them because it serializes the document to track changes. Supply a matching Newtonsoft converter to read and write the document, including through `Get<T>`.
- **Breaking change for members marked with System.Text.Json's `[JsonPropertyName]`.** Compze now writes and reads the JSON property specified by the attribute, including when a constructor restores the member. Earlier releases ignored the attribute. If the stored spelling changes, migrate existing JSON keys to the declared spelling before switching serializers or reading that data with the new release. `[RemovedMembers]` skips the old value and is appropriate only when it can be discarded.
- A constructor parameter without a corresponding CLR member must have a spelling distinct from another member's JSON property, ignoring case. The exception identifies both declarations so the parameter can be renamed.
- If two live JSON properties differ only by case and only one supplies a constructor argument, both Compze serializers refuse the type and identify the two members. Give either property a distinct stored spelling to preserve both values.

## 0.10.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.1-alpha (was 0.8.0-alpha), Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha), Compze.Teventive 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha), Compze.Teventive 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- A typermedia tuery or tommand that declares a base class as its result writes the concrete case's mapped `$type`, so callers receive that case with its data.
- C# union members now store the concrete case's mapped `$type` and its `$value` in the same envelope as Compze.Serialization.SystemTextJson. Writing an uninitialized, unmapped, ambiguous or boxed union fails at the member.
- Store System.Text.Json's `JsonElement`, `JsonDocument`, `JsonNode`, `JsonObject`, `JsonArray` and `JsonValue` inline with their original string values and number precision. Writing an object or array where only a `JsonValue` can be restored fails with the member path. A bidirectional `TypeConverter` reads date-looking text exactly as stored, and writing its value behind `object` fails at the writer.
- **String enums and inline JSON use the same stored format as Compze.Serialization.SystemTextJson.** A member marked with System.Text.Json's `[JsonConverter(typeof(JsonStringEnumConverter<TEnum>))]` stores the enum's name and reads it back. A nullable member can hold JSON null. Mark the enum type itself to apply the converter to list items and dictionary values. A `JsonObject` member stores its keys and values inline, including nested objects and arrays, and reads back from that JSON or null.
- **Breaking change for unsupported System.Text.Json converters.** Writing a member or type whose `[JsonConverter]` Newtonsoft cannot honour now fails and identifies the declaration and converter. Previously Newtonsoft could silently write a different format. A dictionary keyed by a string-converted enum with custom member names also fails when written because Newtonsoft handles keys separately. A consumer can choose the System.Text.Json serializer or supply a matching Newtonsoft converter for the value being stored. A custom converter owns the JSON it handles directly, including any type identifiers for renaming and any checks for unknown members. Nested values it delegates to Compze's configured serializer still follow Compze's rules.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha), Compze.Teventive 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Breaking: a value written as a single value, behind a member declared as `object`, an interface or an abstract class, or as a collection or a dictionary of them, fails when written, saying why:** a number, a text, a `Guid`, one of Compze's ids, or a value its own converter writes so, has no room for the `$type` it needs there. Until now only a value its own converter writes was refused, and only behind an interface or an abstract class. The others were written without a `$type`, and read back as another type, such as an `int` behind `object` as a `long`, or failed when read. So a `Dictionary<string, object>` holding numbers or texts now fails when written.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **A value that a converter of its own writes, behind a member declared as an interface or an abstract class, or as a collection or a dictionary of them, fails when written, saying why:** it has no room for the `$type` it needs there. Until now it was written without one, stored, and failed only when read.
- **Breaking: a stored member that the type doesn't have fails the read, naming it,** where it was skipped without a word, losing what it held: a member the type has dropped, or one it spells otherwise. Name a member removed on purpose with Compze.Abstractions' `[RemovedMembers]` on the type, and it is skipped.
- **Breaking: an id, an `EntityId`, a `TessageId` or an `EndpointId`, is written as the text of its `Guid`, `"Id": "1f0c…"`, as Compze's System.Text.Json serializer writes it, and read only from that text.** Until now it was written as an object holding its `Value`, which no longer reads: what one of Compze's serializers stores, the other reads. Tessages waiting in an exactly-once endpoint's inbox or outbox when it upgrades were stored the old way, so let them be handled first.
- **`NewtonsoftTaggregateSnapshotSerializer()` registers the serializer of taggregate snapshots,** which the memory image state store writes them to its files and rows with: a snapshot is serialized as Compze serializes every consumer's type it keeps.
- **A collection behind one of the BCL's collection interfaces, such as `IReadOnlyList<T>`, is always written with its `$type`, which needs its item types mapped, as any `$type` does:** a `List<T>`, `HashSet<T>` or `Dictionary<,>` too, which Newtonsoft wrote with none when it was the collection it creates for the interface. A list the compiler makes for a collection expression is written as the `List<T>` of its items. A collection stored with no `$type` is read back as a `List<T>`, a `HashSet<T>` or a `Dictionary<,>`: an `IReadOnlyList<T>` as a `List<T>`, where Newtonsoft made a `ReadOnlyCollection<T>`, and an `IReadOnlySet<T>` as a `HashSet<T>`, which Newtonsoft couldn't read at all.
- **A dictionary keyed by an id, an `EntityId`, a `TessageId` or an `EndpointId`, can be read back:** each key is written as the text of its id's `Guid`, and read back through the `TypeConverter` each id type now carries. Until now such a dictionary was written, and reading it threw.
- **A computed property, one with no setter and no field behind it, is never read,** only written. Until now an object with one that returns a collection, such as a LINQ query or a collection expression, couldn't be read: Newtonsoft tried to fill the collection it returned.
- **A member that System.Text.Json's `[JsonIgnore]` marks is left out,** always, or only when it is null or its type's default, as the attribute's `Condition` says. Until now a computed property marked `[JsonIgnore]` was written.
- **Writes and reads polymorphic values faster:** a `$type` is written as the type map's `TypeId` by a Newtonsoft serialization binder, as Newtonsoft writes it, instead of by rewriting every serialized text with a regular expression and resolving each `$type`'s .NET type by name. What is written is unchanged.
- **Internal: built against Compze.Abstractions without `TentityId` and `TaggregateId`,** which this version requires: the previous version fails at runtime beside it, with a `TypeLoadException`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha), Compze.Teventive 0.11.0-alpha (was 0.10.0-alpha or newer), Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **A get-only auto-property, such as `public string Email { get; }`, is restored when deserialized, whatever the constructor it is deserialized through:** through the field the compiler keeps its value in. Until now such a property was restored only through a constructor parameter of its name, so a class whose constructor parameter had another name, or that had a parameterless constructor, lost the value without a word: for a tevent in the tevent store, once its cache of histories no longer held it, as after a restart. Tessages and documents are restored the same way.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive 0.10.0-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.5.2-alpha (was 0.5.1-alpha), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.5.1-alpha (was 0.5.0-alpha), Compze.Tessaging 0.15.2-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Teventive 0.9.1-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.5.0-alpha (not required directly before), Compze.Tessaging 0.15.0-alpha (was 0.11.0-alpha or newer), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.7.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Built against `LazyCE` in Compze.Threading, where it moved from Compze.Internals.SystemCE:** the released version looks for it in Compze.Internals.SystemCE, and would fail beside the new one with a `TypeLoadException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Internal support for Compze.Teventive's tevents with identity; nothing public changes:** the tevent store's serializer reads and writes `ITaggregateTeventWithIdentity` tevents, and still leaves out of a tevent's JSON the properties the tevent store keeps in columns of their own, which `TaggregateTeventWithIdentity` now declares. An application that upgrades Compze.Teventive.TeventStore.Abstractions to 0.7.0-alpha must upgrade this package too: the earlier version fails against it at runtime.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.10.0-alpha (was 0.9.0-alpha), Compze.Teventive 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Teventive 0.6.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **The package sheds the `Internals` label: `Compze.Internals.Serialization.Newtonsoft` is `Compze.Serialization.Newtonsoft`.** The label told consumers not to depend on the package, which was never true of something they compose with deliberately. Previously published as [Compze.Internals.Serialization.Newtonsoft](https://www.nuget.org/packages/Compze.Internals.Serialization.Newtonsoft/) 0.3.0-alpha.
- `NewtonsoftSerializer()`: fills the one serializer parameter an endpoint takes (`EndpointBuilder.Serializer` — registering both wire serializers in one declaration) and the pure client's (`TypermediaClientBuilder.Serializer`).
- The registrars are the package's whole public face — `NewtonsoftEndpointSerializerRegistrar`, `NewtonsoftTypermediaClientSerializerRegistrar`, and the per-store registrars for the document db, the tevent store, tessaging and typermedia. The serializer classes behind them are internal.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-alpha

- `NewtonsoftSerializer()`: fills a feature composition's Tessaging- or Typermedia-serializer slot — e.g. `AddExactlyOnceTessaging(tessaging => tessaging.NewtonsoftSerializer())`.

- The tevent store serializer serializes the whole wrapped tevent - the `ITaggregateIdentifyingTevent<TTeventInterface>` wrapper with its inner tevent inside - as one object graph. The inner tevent's column-backed `TaggregateTevent` properties are still excluded from the json.

## 0.2.0-alpha

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
