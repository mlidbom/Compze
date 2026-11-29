# A consumer's types serialize through Compze's serializer

Design for Magnus's decision of 2026-11-29, forwarded by compze-owner-rep (its topic 27): every Compze component that
stores or sends a consumer's types serializes them through Compze's serializer.

**Compze's serializer**, in this document: the serializers Compze.Serialization.Newtonsoft registers behind Compze's
internal serializer interfaces (`ITessagingSerializer`, `ITypermediaSerializer`, `ITeventStoreSerializer`,
`IDocumentDbSerializer`). What it gives that a consumer's own serializer doesn't:

- **Renames are free.** A polymorphic value is written with `$type`, and `$type` holds the type's `TypeId` from the
  `ITypeMap`, a GUID, never its .NET name. The cost is one line in the assembly's `IAssemblyTypeMapper` for each such type.
- **Domain types serialize as they are:** private setters, get-only auto-properties and non-public default
  constructors, with no attributes on the consumer's types.
- **One set of rules** for everything Compze keeps or sends of a consumer's.

## What breaks the rule today

A survey of every sproj under `src/`, by every call to a serializer:

| Where | What it serializes | Verdict |
|---|---|---|
| Compze.Teventive.MemoryImageStateStore (`SnapshotJson`) | taggregate snapshots, in files and rows, with the consumer's `JsonSerializerOptions` | **breaks the rule:** moves to Compze's serializer |
| Compze.Teventive.MemoryImageStateStore.MemoryPack | the same snapshots, in a cache under `.state-store` | a cache, rebuilt from the files: **keep** (below) |
| The tevent store, Tessaging, Typermedia, the document db | tevents, tessages, results, documents | already Compze's serializer |
| DbPool, Compze.Threading.Interprocess, the endpoint advertisement, `InterprocessEndpointRegistry`, the store's own commit journal | Compze's own plumbing | outside the rule, as Magnus decided |
| Compze.Must | anything, for an assertion's message | neither stores nor sends: outside the rule |

The published guidance says the opposite of the rule today: `the-memory-image-state-store.md` says snapshots are
serialized "with `System.Text.Json`, with options of the consumer's own", and `taggregate-stores.cs` composes the store
with `JsonSerializerOptions`.

## The design

### 1. Compze's serializer writes what snapshots hold, cleanly

A probe of Newtonsoft with Compze's settings (2026-11-29) showed two defects. Both hit tevents and tessages today, and
would hit every snapshot:

- **An id as a dictionary key can't be read back.** `Dictionary<TaggregateId, …>` writes, and reading it throws
  "Could not convert string … to dictionary key type". An id as a value is written as an object, `{"Value": "…"}`.
  **Fix:** an internal Newtonsoft converter writes every `EntityId<TPrimitive>` as its primitive value, as a value and as
  a key, as `EntityIdJsonConverter` does for System.Text.Json.
- **A collection behind an interface gets `$type`.** A `List<Part>` in an `IReadOnlyList<Part>` property is written as
  `{"$type": "System.Collections.Generic.List`1[[Part…]]…", "$values": […]}`. Through the renaming, that `$type` also
  demands a type mapping for `Part`, which isn't polymorphic at all. **Fix:** the contract resolver creates the BCL
  collection the interface implies (`List<T>` for the list and collection interfaces, `Dictionary<,>`, `HashSet<T>`), so
  `TypeNameHandling.Auto` writes no `$type` for it. A collection of another type still gets its `$type`.

Greenfield: what Compze's serializer writes changes for tevents and tessages too, and nothing is migrated.

### 2. The memory image state store serializes through Compze's serializer

- **An internal seam,** `ITaggregateSnapshotSerializer` in Compze.Teventive's `Taggregates._internal`, beside
  `ISnapshotable`, which owns the concept: serialize a snapshot as its class's snapshot type, and read it back.
  Compze.Serialization.Newtonsoft implements it, as it implements the other seams, and needs no reference to the store.
- **Public registrar:** `registrar.NewtonsoftMemoryImageStateStoreSerializer()`, as `NewtonsoftTeventStoreSerializer()`
  and `NewtonsoftDocumentDbSerializer()` are. Compze.Hosting.Testing's serializer registrar adds it, so the store's
  specifications run on every pluggable serializer.
- **The builder loses its options:** `StoredInJsonFiles(folder, files => …)`,
  `StoredInJsonFiles<TService>(folderWith, files => …)` and `StoredInTheDomainDatabase(rows => …)`. A store composed
  without the serializer is refused when the container is built, with a message naming the registrar.
- **What a consumer maps:** the types of polymorphic values in its snapshots, one line each, as for tevents. The snapshot
  type itself needs none: the store knows it from the class.
- **Unchanged:** the files' layout, `ITaggregateJsonFiles`, the journal, the lock, reloads comparing serialized text,
  `WriteAllToStorage()`. The files stay indented JSON that diffs well; the rows hold the same JSON.

### 3. The rows name their class by its `TypeId` (recommended, separable)

`rows.ClassNamed<User>("user")` is a rename-safe name for a class, chosen by the consumer. That is what the type map
already is, and the code standards ask that one concept be implemented once. So a row holds its class's `TypeId`, and
`ClassNamed` goes: a consumer maps each taggregate class, as the tevent store already asks of tevents. The files keep
`FolderOf<User>("users")`: a folder is part of the files' layout, which people read, not a serialization.

### 4. The MemoryPack cache stays

It holds the same snapshots, but only as a cache: the files are the truth, and a cache that no longer fits the snapshot
type costs one start that reads every file. Magnus accepted its `[MemoryPackable]` requirement when
it was built. The rule says so: a cache rebuilt from what Compze's serializer stored is plumbing.

### 5. `EntityIdJsonConverter` stays

No Compze component will serialize a consumer's ids with System.Text.Json any more. It stays for consumers' own
System.Text.Json, such as a web API answering with a `TaggregateId`, and for the endpoint advertisement's `EndpointId`.

### 6. The rule, written down

- `.claude/rules/02-universal-compze/01-strategy/`: a rule that a component serializing a consumer's types uses Compze's
  serializer, why (free renames, domain types as they are), and what is outside it (plumbing, caches).
- The published pages: `the-memory-image-state-store.md` and the examples in `taggregate-stores.cs`.

## What it costs consumers

Each moves once, at the version bump that takes it. Compze is greenfield, so the store offers no migration.

- **JAStudio** (jastudio-agent-rep, 2026-11-29): its corpus, tens of thousands of note files in a repository of their own,
  changes format, so JAStudio rewrites it once and commits it with the source. It loses control of the bytes: camelCase
  names become Compze's PascalCase, its string enums become numbers, and its strict check of unknown members
  (`JsonUnmappedMemberHandling.Disallow`) goes. `VocabMatchingDto.Condition`, a System.Text.Json `JsonObject`, must
  become a type of its own: Newtonsoft can't serialize a `JsonObject` (the probe fails on its `Parent` loop). The
  MemoryPack cache costs it one cold start.
- **The tooling:** its hub's rows change format (camelCase, string enums and omitted nulls today), and with part 3 their
  class names too. Native AOT isn't touched: the store is used only by the hub, which isn't AOT-published.
- **Speed:** Newtonsoft is slower than System.Text.Json, unmeasured here. A cold load of a large store reads every file
  with it; the MemoryPack cache spares the warm starts. I'll measure a cold load before and after in part 2.

## Not in this design

- **A Compze serializer on System.Text.Json,** for speed or Native AOT. The renames could be had through a
  `JsonTypeInfo` modifier that takes the polymorphism from the type map. Under AOT, though, the consumer would supply a
  source-generated context for every type, and private setters can't be reached without attributes or reflection. So
  "domain types as they are" under AOT is unverified, and probably partial. Nothing asks for it now.
- **Options for Compze's format,** such as camelCase: a format for every consumer, not one per store.

## Increments

Each builds, passes C-Test, and is committed and pushed on the branch `harmonize-serialization`:

1. The rule and this design.
2. Compze's serializer: ids as primitives, collections behind interfaces without `$type` (part 1).
3. The store through Compze's serializer, the public builder changed, the published pages (parts 2, 4, 5).
4. The rows by `TypeId` (part 3), if Magnus wants it.
5. Merge through compze-agent-rep; a release on Magnus's go-ahead; a note to jastudio-agent-rep before it publishes.
