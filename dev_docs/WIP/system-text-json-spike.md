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
- **Property names are matched case-sensitively when reading,** as System.Text.Json does by default; Newtonsoft matches them
  case-insensitively when no exact match is found. JAStudio's try met it: a camelCase note file read by the System.Text.Json
  serializer loaded with every property skipped, caught only by its id's assertion. `PropertyNameCaseInsensitive` would match
  Newtonsoft, at some cost in reading, not measured.

## What else the spike changed

- The test matrix has `Serializer.SystemTextJson`; `[PCTSerializer]` specifications run on it always.
- The endpoint host process speaks the serializer its specification runs on.
- The memory image state store specifications' `SnapshotTexts` give the exact text per serializer.
- Three memory image state store specifications waited for good when a unit of work on another thread failed:
  `SignalFromAnotherThread` ends that, on main's terms too.

## Speed

Two benchmarks in Compze.Tests.Benchmarks, 5,000 notes shaped like JAStudio's, with no conditions or three, values declared as an
interface. Run on threadripper alone, 2026-11-30; means. Threadripper's runs of the same code have differed by up to 10%, so compare
within a run.

`SnapshotSerializerAloneBenchmarks`: the serializers alone, through `ITaggregateSnapshotSerializer`. Warm, and reading every note once
with a serializer composed for the iteration, as in a cold load of the store. At `3885801ed`, with Newtonsoft's serialization binder
(below).

| | Newtonsoft | System.Text.Json | System.Text.Json is |
|---|---|---|---|
| Write, no conditions | 23.6 ms, 26.9 MB | 16.1 ms, 11.0 MB | 1.5× as fast, 2.4× less memory |
| Read, no conditions | 39.3 ms, 34.9 MB | 28.7 ms, 13.2 MB | 1.4× as fast, 2.6× less memory |
| Read once in a fresh container, no conditions | 45.0 ms, 34.9 MB | 36.5 ms, 13.3 MB | 1.2× as fast |
| Write, 3 conditions | 33.7 ms, 47.0 MB | 36.3 ms, 31.6 MB | 0.93× as fast, 1.5× less memory |
| Read, 3 conditions | 52.6 ms, 44.1 MB | 47.2 ms, 17.6 MB | 1.1× as fast, 2.5× less memory |
| Read once in a fresh container, 3 conditions | 59.0 ms, 44.1 MB | 55.6 ms, 17.8 MB | 1.06× as fast |

**Newtonsoft's serialization binder,** `TypeMapSerializationBinder` (branch `newtonsoft-serialization-binder`, merged here), writes
`$type` as the type map's `TypeId` where `RenamingDecorator` rewrote every text with a regular expression and `Type.GetType`. In the
same run, before it (`505fa7e0b`): writing notes with conditions took 75.2 ms and 87.4 MB, now 33.7 ms and 47.0 MB; reading them
65.5 ms and 74.6 MB, now 52.6 ms and 44.1 MB. Notes with no conditions have no `$type`, and barely changed. System.Text.Json, which
the binder doesn't touch, measured within 1.5% of its own before. The profiles had put a quarter to a third of writing in the
renaming pass: this time they understated it.

`SnapshotSerializationThroughTheStoreBenchmarks`: through the memory image state store's public API, on Compze's file system in
memory. Each cold load composes a fresh store. At `5e034076b`, before the binder.

| | Newtonsoft | System.Text.Json |
|---|---|---|
| Write every note anew, no conditions | 101.5 ms, 58 MB | 101.6 ms, 41 MB |
| Write every note anew, 3 conditions | 173.0 ms, 121 MB | 117.7 ms, 65 MB |
| Cold load, no conditions | 104.5 ms, 93 MB | 88.7 ms, 71 MB |
| Cold load, 3 conditions | 139.6 ms, 138 MB | 112.6 ms, 81 MB |

- **The store's own work is most of it,** whichever serializer: 76–95 ms of a write of 5,000 notes, and 52–67 ms of a cold load,
  beyond what reading in a fresh container costs. About 10–19 µs a note.
- **A serializer composed fresh reads only 6–8 ms slower than a warm one,** Newtonsoft's static settings or not: building
  System.Text.Json's contracts for each store doesn't explain the cold load. An earlier run's even plain cold load, with a spread
  of ±30 ms, was noise.
- **A dotTrace profile of the store benchmark** (local, sampling) puts about half of writing in the store: the file system in memory
  writing, stamping and renaming the temporary files, and the commit journal, with full and relative paths computed for every file.
  For a cold load it showed most of the time in deserializing, which the benchmark doesn't leave room for. The cold load allocates
  58 MB beyond the read's, about 12 KB a note; the garbage collections that costs, triggered while deserializing, may be counted
  there. Not followed up.
- **Not what JAStudio's start costs:** JAStudio's store starts from its MemoryPack cache (`StartingFromAMemoryPackCache`), reading
  only the note files changed since, and its files are on a disk, not in memory.

**What profiling found** (dotTrace, sampling, of the serializers alone):

- **Fixed:** the encoder's search, character by character (vectorized, about 5% of a write), and values declared as an
  interface read through a `JsonNode` (now straight from the reader: that read 18% faster, half the memory).
- **System.Text.Json, left:** converting between .NET strings and UTF-8 both ways, which the string-based serializer interfaces
  impose: their passing UTF-8 bytes would end it, as files are bytes anyway. The interface converter's writing still goes through
  a `JsonNode`. Contracts are built once per container.
- **Newtonsoft, fixed:** Compze's renaming pass, a regex over every text and `Type.GetType` for every `$type`, by the serialization
  binder above. System.Text.Json now writes notes with conditions slower than Newtonsoft: its interface converter's `JsonNode` is
  the likely cost.

**Private members** (`Shape` `PrivateMembers` in `SnapshotSerializerAloneBenchmarks`: notes read through non-public default
constructors, private setters and the fields behind get-only auto-properties, as domain types often keep state). `DomainTypesAsTheyAre`
called each private setter and non-public constructor through reflection; delegates compiled from expression trees now call them
(`be4b826a`). Threadripper alone, before and after in one run:

| System.Text.Json, private members | Before | After |
|---|---|---|
| Read, no conditions | 31.4 ms, 12.6 MB | 26.9 ms, 10.6 MB |
| Read, 3 conditions | 50.2 ms, 16.0 MB | 44.2 ms, 13.6 MB |

- **12–15% faster reading, 15% less memory.** The same notes read through constructor parameters, Newtonsoft throughout, and every
  write measured as before. Reading private members is now faster than reading through constructor parameters (29.9 and 48.4 ms),
  where it was slower; and faster than Newtonsoft's reading of them (35.5 and 49.9 ms).
- **Left on reflection, measured not to matter: the fields behind get-only auto-properties, and read-only fields,** through
  `FieldInfo.SetValue`, about ten a note here. An expression tree can't assign a read-only field, so every member went through IL
  emitted per member (`5c1a72205`), as Newtonsoft does: in one run against the expression trees, reading measured the same, within
  the 2% the untouched cases moved by. Reverted, for the plainer code. A struct's private setters stay on reflection too: a delegate
  compiled from an expression tree would set a copy of the box. `When_serializing_a_struct_kept_in_private_members` covers them.
- **dotTrace couldn't show this cost:** a sampling profile folds System.Text.Json's frames, and the reflection under them, into
  `JsonSerializer.ReadFromSpanAsObject`.

## Not done

- Expected text for System.Text.Json in the serializer specifications, and a decision on the id difference.
- The optimizations profiling found and left, above.
- CI's matrix has `serializer: [Newtonsoft]` only.
