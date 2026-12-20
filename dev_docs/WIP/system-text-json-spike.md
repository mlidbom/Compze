# Spike: Compze's serializer on System.Text.Json

Magnus asked, 2026-11-29, how feasible it is to support .NET's built-in JSON serialization, per serializer interface. His bar:
"can Text.Json work mostly equivalently, as to how you can use the different parts of compze, for a greenfield project?" Not
hot-swap compatibility with what Newtonsoft writes. The spike is the branch `spike-system-text-json`, never merged as it is.

## Result

The whole suite passes on System.Text.Json. The two serializers write the same text, so what one stores the other reads: since
2026-12-01, when Newtonsoft began writing ids as System.Text.Json does, as the text of their `Guid`, on Magnus's decision. Run with Microsoft's DI container on SqliteMemory with both transports, and on PostgreSQL,
MySQL and SQL Server over ASP.NET Core and Sqlite files over named pipes; with Autofac and DryIoc on SqliteMemory (2026-11-30).
The rest of the suite passes on Newtonsoft as before.

| Interface | Implementation | What it needed beyond the shared rules |
|---|---|---|
| `IDocumentDbSerializer` | `SystemTextJsonDocumentDbSerializer` | nothing |
| `ITaggregateSnapshotSerializer` | `SystemTextJsonTaggregateSnapshotSerializer` | nothing |
| `ITeventStoreSerializer` | `SystemTextJsonTeventStoreSerializer` | leaving out what `TaggregateTevent` declares, as Newtonsoft's does |
| `ITessagingSerializer` | `SystemTextJsonTessagingSerializer` | nothing |
| `ITypermediaSerializer` | `SystemTextJsonTypermediaSerializer` | nothing of its own; it is where the generic wrapper tevents showed up |

## The shared rules, in `Compze.Internals.Serialization._private`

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
  gives it. Without it, System.Text.Json rejects the documented tevent pattern
  `Registered(TaggregateId userId, string email) : UserTevent(userId)`.
- `HonourIgnoreDataMember` and `HonourSerializationCallbacks`: the BCL attributes Newtonsoft honours, `[IgnoreDataMember]` and
  `[OnSerializing]` with the rest. System.Text.Json honours its own `[JsonIgnore]` by itself.
- `CompzesJsonSerializerOptions`: indented, public fields, named floating point literals, and `EntityIdJsonConverter` for
  every id type, a consumer's own included.
- `EscapingOnlyWhatJsonRequiresAndLineBreaks`: text escaped only where Newtonsoft escapes it. System.Text.Json's most lenient encoder
  still escapes space separators such as U+3000, and every character outside the Basic Multilingual Plane, such as rarer
  kanji. `When_serializing_text` specifies it, for both serializers.

## What a consumer sees differently

- **Ids are stored as the text of their `Guid`,** by both serializers: System.Text.Json through the converter each id type
  carries, Newtonsoft through `WriteIdsAsTheirGuids`. Newtonsoft wrote them as an object holding `Value` until then, which
  neither reads now. Magnus, 2026-12-01: "If we are already that close to complete compatibility I would prefer to achieve
  it, and to have the smaller and cleaner json". The only stored ids of the old form known were in Cloyt's hub's inbox,
  which drains before it upgrades.
- **Each serializer honours its own library's attributes:** a type naming its constructor needs System.Text.Json's
  `[JsonConstructor]`. The sample and two specification types carry both now.
- **Members declared `object` (2026-12-01, topic 8):** a value behind one is written with its `$type` and read back as its own type,
  on both serializers. A value written as a single value, such as a number or a text, fails when written, on both: Newtonsoft read
  an `int` behind `object` back as a `long`, and System.Text.Json read any value there back as a `JsonElement`.
- **A constructed generic type behind a declared class that has instances of its own** fails when written on System.Text.Json,
  saying to declare the member as an interface or an abstract class. Newtonsoft writes it with its `$type`.
- **Collections behind the BCL's collection interfaces (2026-12-01, topic 13, corrected the same day by compze-owner-rep on Magnus's
  words, "Compze will NEVER write a collection declared as an interface without `$type`"):** every one is written with its
  `$type`, which needs its item types mapped. A list the compiler makes for a collection expression, recognized exactly
  (`CollectionExpressionLists`), is written as the `List<T>` of its items. A collection stored with no `$type` reads back as a
  `List<T>`, `HashSet<T>` or `Dictionary<,>`. The type map rejects every other compiler-made type, and .NET's non-public ones
  such as LINQ's iterators, so a computed property returning a LINQ query fails when written.
- **Collections behind the BCL's collection interfaces, again (2026-12-09, topic fbe8bf8b0cd94b06b792f804cdf2ea06, Magnus's
  "Yes" to treating a collection as System.Text.Json does "only if the underlying collection is one of the built in ones, or a
  collection expression"):** one that reads back as a value of its very type is written with no `$type`, so its item types
  need no mapping: the `List<T>`, `HashSet<T>` or `Dictionary<,>` the interface reads back as, a collection expression's list
  holding items of the declared item type, and `Array.Empty<T>()`, which the compiler makes for `[]`. Every other collection
  retains its `$type`, a collection expression of a type derived from the declared item type included. Newtonsoft was dropped
  before this, so only System.Text.Json has the rule.
- **Behind an interface or an abstract class (2026-12-01, topic 9):** a collection is written as `{"$type": …, "$values": […]}`,
  Newtonsoft's form, by both serializers. A value whose own converter writes it as a single value fails when written, on both:
  Newtonsoft can't write its `$type`, and supporting it there would cost a reader of our own for every such member. Magnus:
  "We are probably not spend effort on trying to support that unless it is proven to be really important".
- **Both serializers read strictly (2026-12-01, Magnus: "strict by default is my preference. Silent data loss is a much nastier
  problem then an exception in testing"):** a stored member the type doesn't have fails the read, naming it, unless the type
  names it with `[RemovedMembers]`. So a member stored in another letter case fails on System.Text.Json, which matches names
  case-sensitively, and Newtonsoft, which matches them case-insensitively when no exact match is found, reads it. Before,
  System.Text.Json skipped it: JAStudio's trial loaded a camelCase note file with every property skipped, caught only by its id's
  assertion.

## What else the spike changed

- The test matrix has `Serializer.SystemTextJson`; `[PCTSerializer]` specifications run on it always.
- The endpoint host process speaks the serializer its specification runs on.
- The memory image state store specifications' `SnapshotTexts` give the exact text per serializer.
- Three memory image state store specifications waited for good when a unit of work on another thread failed:
  `MemoryImageStateStore.CrossThreadSignal` ends that, on main's terms too.

## Speed

Two benchmarks in Compze.Tests.Benchmarks, 5,000 notes shaped like JAStudio's, with no conditions or three, values declared as an
interface. Run on threadripper alone, 2026-11-30; means. Threadripper's runs of the same code have differed by up to 10%, so compare
within a run.

`SnapshotSerializerAloneBenchmarks`: the serializers alone, through `ITaggregateSnapshotSerializer`. Warm, and reading every note once
with a serializer composed for the iteration, as in a cold load of the store; notes read through constructor parameters, and the
reading of notes stored in private members. At `e48344824`, with every optimization below.

| | Newtonsoft | System.Text.Json | System.Text.Json is |
|---|---|---|---|
| Write, no conditions | 23.3 ms, 26.9 MB | 16.3 ms, 11.0 MB | 1.4× as fast, 2.4× less memory |
| Read, no conditions | 37.7 ms, 34.9 MB | 29.5 ms, 13.2 MB | 1.3× as fast, 2.6× less memory |
| Read once in a fresh container, no conditions | 44.2 ms, 34.9 MB | 38.6 ms, 13.4 MB | 1.15× as fast |
| Write, 3 conditions | 33.4 ms, 47.0 MB | 22.4 ms, 14.5 MB | 1.5× as fast, 3.2× less memory |
| Read, 3 conditions | 52.4 ms, 44.1 MB | 41.9 ms, 17.3 MB | 1.25× as fast, 2.5× less memory |
| Read once in a fresh container, 3 conditions | 58.2 ms, 44.1 MB | 50.5 ms, 17.5 MB | 1.15× as fast |
| Read private members, no conditions | 35.3 ms, 23.2 MB | 27.5 ms, 10.6 MB | 1.3× as fast, 2.2× less memory |
| Read private members, 3 conditions | 49.5 ms, 29.4 MB | 39.7 ms, 13.2 MB | 1.25× as fast, 2.2× less memory |

**System.Text.Json's own polymorphism for interfaces** (`e48344824`): a value declared as an interface or an abstract class went
through `PolymorphismOfInterfacesAndAbstractClasses`, which wrote it through a `JsonNode` tree copied into a second `JsonObject` to put
`$type` first. Now `PolymorphismThroughTheTypeMap` gives every declared type whose value types `TypesTheTypeMapLists` lists System.Text.
Json's own polymorphism; the converter still handles those a mapped generic type definition's constructed types may be, such as the tevent
interfaces wrapper tevents implement. In the same run, before it (`8785a37ce`), notes with conditions:

| System.Text.Json, 3 conditions | Before | After |
|---|---|---|
| Write | 36.3 ms, 31.6 MB | 22.4 ms, 14.5 MB |
| Read | 50.0 ms, 17.6 MB | 41.9 ms, 17.3 MB |
| Read once in a fresh container | 56.3 ms, 17.8 MB | 50.5 ms, 17.5 MB |
| Read private members | 45.9 ms, 13.6 MB | 39.7 ms, 13.2 MB |

Three conditions a note now add 6.1 ms to writing, where they added 20.2 ms, and Newtonsoft's add 10.1 ms. Notes with no conditions,
and Newtonsoft throughout, measured as before, within 4%.

**Newtonsoft's serialization binder,** `TypeMapSerializationBinder` (branch `newtonsoft-serialization-binder`, merged here), writes
`$type` as the type map's `TypeId` where `RenamingDecorator` rewrote every text with a regular expression and `Type.GetType`. In the
same run, before it (`505fa7e0b`): writing notes with conditions took 75.2 ms and 87.4 MB, now 33.7 ms and 47.0 MB; reading them
65.5 ms and 74.6 MB, now 52.6 ms and 44.1 MB. Notes with no conditions have no `$type`, and barely changed. System.Text.Json, which
the binder doesn't touch, measured within 1.5% of its own before. The profiles had put a quarter to a third of writing in the
renaming pass: this time they understated it.

`Serialization.MemoryImageStateStoreSnapshotSerializationBenchmarks`: through the memory image state store's public API, on Compze's in-memory
file system. Each cold load composes a fresh store. At `93810d336`, with every optimization; in brackets, at `5e034076b`, before them.

| | Newtonsoft | System.Text.Json |
|---|---|---|
| Write every note anew, no conditions | 97.5 ms, 57 MB (101.5 ms) | 98.2 ms, 41 MB (101.6 ms) |
| Write every note anew, 3 conditions | 122.9 ms, 81 MB (173.0 ms, 121 MB) | 106.8 ms, 48 MB (117.7 ms, 65 MB) |
| Cold load, no conditions | 101.5 ms, 93 MB (104.5 ms) | 86.4 ms, 71 MB (88.7 ms) |
| Cold load, 3 conditions | 120.8 ms, 107 MB (139.6 ms, 138 MB) | 104.8 ms, 80 MB (112.6 ms, 81 MB) |

- **The store's own work is most of it,** whichever serializer: 76–95 ms of a write of 5,000 notes, and 52–67 ms of a cold load,
  beyond what reading in a fresh container costs. About 10–19 µs a note.
- **A serializer composed fresh reads only 6–8 ms slower than a warm one,** Newtonsoft's static settings or not: building
  System.Text.Json's contracts for each store doesn't explain the cold load. An earlier run's even plain cold load, with a spread
  of ±30 ms, was noise.
- **A dotTrace profile of the store benchmark** (local, sampling) puts about half of writing in the store: the in-memory file system
  writing, stamping and renaming the temporary files, and the commit journal, with full and relative paths computed for every file.
  For a cold load it showed most of the time in deserializing, which the benchmark doesn't leave room for. The cold load allocates
  58 MB beyond the read's, about 12 KB a note; the garbage collections that costs, triggered while deserializing, may be counted
  there. Not followed up.
- **Not what JAStudio's start costs:** JAStudio's store starts from its MemoryPack cache (`UseMemoryPackCache`), reading
  only the note files changed since, and its files are on a disk, not in memory.

**UTF-8 instead of text where the medium is bytes** (`SystemTextJsonTextVersusUtf8Benchmarks`, threadripper alone at `d3daa514`): a
snapshot file is written today as the serializer's text, then encoded as UTF-8, and read the other way. System.Text.Json writing and
reading UTF-8 directly, with Compze's options:

| System.Text.Json, 5,000 notes | Via text, as today | UTF-8 directly |
|---|---|---|
| Write, no conditions | 18.5 ms, 16.1 MB | 13.1 ms, 7.0 MB |
| Write, 3 conditions | 24.8 ms, 21.2 MB | 18.9 ms, 8.9 MB |
| Read, no conditions | 32.2 ms, 22.6 MB | 26.7 ms, 13.5 MB |
| Read, 3 conditions | 45.0 ms, 29.9 MB | 38.0 ms, 17.6 MB |

15–30% less time and 40–58% less memory; reading through text is a lower bound, as the store reads through a `StreamReader`.

**Done for the store's files** (`5e4eba2fe`): `ITaggregateSnapshotSerializer` has `SerializeToUtf8` and `DeserializeFromUtf8` beside its
text members. System.Text.Json implements them natively; Newtonsoft still uses text, through default implementations that encode and
decode. The files are written and read as bytes, past a byte order mark another program may have written; the tables store text.
`Serialization.MemoryImageStateStoreSnapshotSerializationBenchmarks`, threadripper alone, in the same run, before it (`5eb2b9544`) and after:

| | Newtonsoft before | after | System.Text.Json before | after |
|---|---|---|---|---|
| Write every note anew, no conditions | 96.8 ms, 57 MB | 93.8 ms, 57 MB | 100.9 ms, 41 MB | 95.5 ms, 32 MB |
| Write every note anew, 3 conditions | 118.9 ms, 81 MB | 117.8 ms, 81 MB | 107.6 ms, 48 MB | 100.9 ms, 36 MB |
| Cold load, no conditions | 108.2 ms, 93 MB | 94.4 ms, 58 MB | 89.2 ms, 71 MB | 78.0 ms, 28 MB |
| Cold load, 3 conditions | 123.7 ms, 107 MB | 118.0 ms, 73 MB | 108.2 ms, 80 MB | 91.0 ms, 33 MB |

- **System.Text.Json's cold load is 13–16% faster with 2.4–2.6× less memory,** its writes 5–6% faster with a quarter less memory.
- **Newtonsoft's cold load gained too,** 5–13% and 35 MB: the store no longer reads each file through a `StreamReader`, whose buffers
  cost more than decoding the bytes. Its writes are unchanged, as they should be.
- **Through the store, System.Text.Json now** loads 1.2–1.3× as fast as Newtonsoft with 2.1–2.2× less memory, and writes as fast with
  no conditions, 1.17× as fast with three.

**Tessaging's transports stay on text** (Magnus, 2026-11-30, on my recommendation). UTF-8 saved about 1 µs a note each way above, where a
remote tuery's budget in the performance specifications is 1.7 ms: about a thousandth of a tessage's cost, for a change to the
transport request, both transports' framing, the server's controller, the responses, and bodies held as text or UTF-8. The
exactly-once tiers persist the body as text in the inbox and the outbox, so they would transcode once anyway.

**What profiling found** (dotTrace, sampling, of the serializers alone):

- **Fixed:** the encoder's search, character by character (vectorized, about 5% of a write), and values declared as an
  interface read through a `JsonNode` (now straight from the reader: that read 18% faster, half the memory).
- **System.Text.Json, fixed since:** the interface converter's writing through a `JsonNode`, by System.Text.Json's own polymorphism
  wherever the type map lists the types (above). The converter still writes so for the declared types it still handles.
- **System.Text.Json, left:** converting between .NET strings and UTF-8 both ways, which the string-based serializer interfaces
  impose: their passing UTF-8 bytes would end it, as files are bytes anyway. Contracts are built once per container.
- **Newtonsoft, fixed:** Compze's renaming pass, a regex over every text and `Type.GetType` for every `$type`, by the serialization
  binder above.

**Private members** (`Shape` `PrivateMembers` in `SnapshotSerializerAloneBenchmarks`: notes read through non-public default
constructors, private setters and the fields behind get-only auto-properties, as domain types often hold state). `DomainTypesAsTheyAre`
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

- The optimizations profiling found and left, above.

From Magnus's go on 2026-12-01, CI ran every combination with System.Text.Json, and Newtonsoft with SqliteMemory, and the
default combinations of the test configuration were System.Text.Json's. Newtonsoft and SQLite have been removed since: System.Text.Json
is Compze's one serializer.
