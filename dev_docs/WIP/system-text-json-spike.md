# Spike: Compze's serializer on System.Text.Json

Magnus asked, 2026-11-29, how feasible it is to support .NET's built-in JSON serialization, per serializer interface. His bar:
"can Text.Json work mostly equivalently, as to how you can use the different parts of compze, for a greenfield project?" Not
hot-swap compatibility with what Newtonsoft writes. The spike is the branch `spike-system-text-json`, never merged as it is.

## Result

The whole suite passes on System.Text.Json, except four serializer specifications that pin the one difference by design: ids
are written as their values (below). Run with Microsoft's DI container on SqliteMemory with both transports, and on PostgreSQL,
MySQL and SQL Server over ASP.NET Core and Sqlite files over named pipes; with Autofac and DryIoc on SqliteMemory (2026-11-30).
The rest of the suite passes on Newtonsoft as before.

| Interface | Implementation | What it needed beyond the shared rules |
|---|---|---|
| `IDocumentDbSerializer` | `SystemTextJsonDocumentDbSerializer` | nothing |
| `ITaggregateSnapshotSerializer` | `SystemTextJsonTaggregateSnapshotSerializer` | nothing |
| `ITeventStoreSerializer` | `SystemTextJsonTeventStoreSerializer` | leaving out what `TaggregateTevent` declares, as Newtonsoft's does |
| `ITessagingSerializer` | `SystemTextJsonTessagingSerializer` | nothing |
| `ITypermediaSerializer` | `SystemTextJsonTypermediaSerializer` | nothing of its own; it is where the generic wrapper tevents showed up |

## The shared rules, in `Compze.Serialization.SystemTextJson._private`

The package is about the size of the Newtonsoft one. Each rule is one class:

- `PolymorphismThroughTheTypeMap`: System.Text.Json's own polymorphism for a class that has instances of its own, its derived
  types listed from the type map, `$type` holding their `TypeId`. Needs the type map to list its mapped types:
  `ITypeMapListingItsMappedTypes`, `_internal` in Compze.TypeIdentifiers.
- `PolymorphismOfInterfacesAndAbstractClasses`: a converter for values declared as an interface or an abstract class, resolving
  `$type` through the type map, which identifies constructed generic types too. Needed for the history
  `ITeventStoreReader.GetHistory` returns: wrapper tevents are generic types closed over the tevent they wrap, which can't be
  listed in advance. It writes each value through a `JsonNode`, a cost not measured.
- `DomainTypesAsTheyAre`: non-public default constructors, private setters, get-only auto-properties, read-only fields.
- `DefaultsForConstructorParametersNoPropertyHolds`: a constructor parameter no property matches gets its default, as Newtonsoft
  gives it. Without it, System.Text.Json refuses the documented tevent pattern
  `Registered(TaggregateId userId, string email) : UserTevent(userId)`.
- `HonourIgnoreDataMember` and `HonourSerializationCallbacks`: the BCL attributes Newtonsoft honours, `[IgnoreDataMember]` and
  `[OnSerializing]` with the rest. System.Text.Json honours its own `[JsonIgnore]` by itself.
- `CompzesJsonSerializerOptions`: indented, public fields, named floating point literals, and `EntityIdJsonConverter` for
  every id type, a consumer's own included.
- `EscapingOnlyWhatNewtonsoftEscapes`: text escaped only where Newtonsoft escapes it. System.Text.Json's most lenient encoder
  still escapes space separators such as U+3000, and every character outside the Basic Multilingual Plane, such as rarer
  kanji. `When_serializing_text` specifies it, for both serializers.

## What a consumer sees differently

- **Ids are written as their values,** by `EntityIdJsonConverter`, not as an object holding `Value`. So a member declared as a
  base id type, such as a `List<TentityId>` holding `TaggregateId`s, reads back as the base type. The four failing
  specifications pin Newtonsoft's behaviour there.
- **Each serializer honours its own library's attributes:** a type naming its constructor needs System.Text.Json's
  `[JsonConstructor]`. The sample and two specification types carry both now.
- **Members declared `object`,** and a constructed generic type behind a declared class that has instances of its own, aren't
  supported. Nothing in the suite hits them.

## What else the spike changed

- The test matrix has `Serializer.SystemTextJson`; `[PCTSerializer]` specifications run on it always.
- The endpoint host process speaks the serializer its specification runs on.
- The memory image state store specifications' `SnapshotTexts` give the exact text per serializer.
- Three memory image state store specifications waited for good when a unit of work on another thread failed:
  `SignalFromAnotherThread` ends that, on main's terms too.

## Speed

`SnapshotSerializationBenchmarks` in Compze.Tests.Benchmarks, through the memory image state store's public API on a file system in
memory: 5,000 notes shaped like JAStudio's, run 2026-11-30 on this machine, 30 iterations, medians.

| | Newtonsoft | System.Text.Json |
|---|---|---|
| Write every note anew, no interface members | 44 ms, 56 MB | 28 ms, 40 MB |
| Write every note anew, 3 interface members each | 63 ms, 120 MB | 47 ms, 64 MB |
| Cold load, no interface members | 44 ms, 93 MB | 58 ms, 71 MB |
| Cold load, 3 interface members each | 58 ms, 137 MB | 47 ms, 95 MB |

Writing is about a third faster on System.Text.Json; loading is even within the noise, the first row's spread being wide. Each
cold load composes a fresh store, so System.Text.Json builds its contracts anew each time, while Newtonsoft's settings are
static and keep theirs across stores: a cost a real process pays once. System.Text.Json allocates a quarter to a half less.

## Not done

- Expected text for System.Text.Json in the serializer specifications, and a decision on the id difference.
- The serializers' cost apart from the store's, such as a warm load in a process that already built its contracts.
- CI's matrix has `serializer: [Newtonsoft]` only.
