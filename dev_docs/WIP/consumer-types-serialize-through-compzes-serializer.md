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

A probe of Newtonsoft with Compze's settings (2026-11-29) showed three defects. All hit tevents and tessages today, and
would hit every snapshot:

- **An id as a dictionary key can't be read back.** `Dictionary<EntityId, …>` writes, and reading it throws
  "Could not convert string … to dictionary key type". An id as a value is written as an object, `{"Value": "…"}`.
  **Fix:** a dictionary keyed by one of Compze's ids, `EntityId`, `TessageId` or `EndpointId`, writes each key as the
  `Guid` it holds and reads it back as an id of the key type (the `TypeConverter` each id type carries, since 2026-12-01). (Built for `ValueWrapper<TValue>`
  at first; the sealed ids, merged 2026-11-30, replaced it.) Since the System.Text.Json spike, an id as a value is written as
  that text too, by both serializers, and its object form no longer reads (Magnus, 2026-12-01).
- **A collection behind an interface gets `$type`.** A `List<Part>` in an `IReadOnlyList<Part>` property is written as
  `{"$type": "System.Collections.Generic.List`1[[Part…]]…", "$values": […]}`. Through the renaming, that `$type` also
  demands a type mapping for `Part`, which isn't polymorphic at all. **Fix:** the contract resolver creates the BCL
  collection the interface implies (`List<T>` for the list and collection interfaces, `Dictionary<,>`, `HashSet<T>`), so
  `TypeNameHandling.Auto` writes no `$type` for it. A collection of another type still gets its `$type`. Superseded
  2026-12-01: every collection behind an interface gets its `$type`, and a collection expression's list is written as the
  `List<T>` of its items (Magnus: "Compze will NEVER write a collection declared as an interface without `$type`"). Reading a
  collection with no `$type` as the interface's list, set or dictionary stays. Reversed 2026-12-09 (topic
  fbe8bf8b0cd94b06b792f804cdf2ea06, Magnus's "Yes" to treating a collection as System.Text.Json does "only if the underlying
  collection is one of the built in ones, or a collection expression"): a `List<T>`, `HashSet<T>` or `Dictionary<,>` that is
  what the interface reads back as, or a collection expression's list, `[]` included, is written with no `$type` again. Any
  other collection keeps its `$type`.
- **A member marked to be left out is written anyway.** Newtonsoft ignores System.Text.Json's `[JsonIgnore]`, so a
  computed property, such as the tooling's `ProcessInItsFile.RunInIt`, is written. It honours the BCL's
  `[IgnoreDataMember]`. **Fix:** Compze's serializer honours `[JsonIgnore]` too. Both are the BCL's, so a consumer marks
  what isn't state with no reference to Newtonsoft.

Greenfield: what Compze's serializer writes changes for tevents and tessages too, and nothing is migrated.

### 2. The memory image state store serializes through Compze's serializer

- **An internal seam,** `ITaggregateSnapshotSerializer` in Compze.Teventive's `Taggregates._internal`, beside
  `ISnapshotable`, which owns the concept: serialize a snapshot as its class's snapshot type, and read it back.
  Compze.Serialization.Newtonsoft implements it, as it implements the other seams, and needs no reference to the store.
- **Public registrar:** `registrar.NewtonsoftTaggregateSnapshotSerializer()`, as `NewtonsoftTeventStoreSerializer()`
  and `NewtonsoftDocumentDbSerializer()` are. Compze.Hosting.Testing's serializer registrar adds it, so the store's
  specifications run on every pluggable serializer.
- **The builder loses its options:** `StoredInJsonFiles(folder, files => …)`,
  `StoredInJsonFiles<TService>(folderWith, files => …)` and `StoredInTheDomainDatabase(rows => …)`. A store composed
  without the serializer is refused when the container is built, with a message naming the registrar.
- **What a consumer maps:** the types of polymorphic values in its snapshots, one line each, as for tevents. The snapshot
  type itself needs none: the store knows it from the class.
- **Unchanged:** the files' layout, `ITaggregateJsonFiles`, the journal, the lock, reloads comparing serialized text,
  `WriteAllToStorage()`. The files stay indented JSON that diffs well; the rows hold the same JSON.

### 3. Existing storage moves once, read with the consumer's earlier reader

The tooling's hub holds Magnus's topic lists, about 2,300 topics with their threads, and JAStudio's corpus is its data:
starting afresh is no option for either (tooling-with-magnus, 2026-11-29). Neither can read its old snapshots with
Compze's serializer: the tooling's are written by System.Text.Json converters of its own, such as `SessionId`'s. Only the
consumer can read what its own options wrote, and only the store can write its storage.

**A migration build, never released** (Magnus, 2026-11-29: "a temporary hack we put that on the local feed for tooling
to use before we make the clean cut"). The public release is the clean cut, with nothing of this in it. The migration
build is:

- **A branch of its own on top of the clean cut,** never merged, packed at a version that sorts below the public release,
  so that moving on to it is an upgrade, and published only to this machine's pending-release feed. It leaves the feed
  once JAStudio and the tooling have both moved.
- **`ReadingOnceWhatAnEarlierSerializerWrote((snapshotType, text) => …)`** on `MemoryImageStateStoreBuilder` declares the
  consumer's earlier reader, such as `JsonSerializer.Deserialize(text, snapshotType, AsTheRowsHoldThem)`.
- **At the first load,** the store reads every file or row with the earlier reader, writes them all anew with Compze's
  serializer as one commit, and records that it did: in a row of a class name no consumer declares, and in a file under
  `.state-store`. The public release ignores both, so it needs no schema change. A start that runs again, such as after
  the tooling's hand-over, finds the record and reads with Compze's serializer.
- **What the consumer does:** makes its snapshot types readable by its earlier reader and serializable by Compze's, takes
  the migration build, starts once, then takes the public release, deletes the declaration, and deletes the record: the
  row, or the file. JAStudio commits its rewritten corpus.
- **No trace in a public release** (Magnus, 2026-11-29): not in its code, its API, its documentation, its changelogs, nor
  its versions on nuget.org. The public store has no code for the record either: it reads only the class names declared,
  and deletes only its own temporary files under `.state-store`. Once both consumers have moved, the branch goes, and
  this part of the design is cut down to a line.
- **The cost:** the public release doesn't notice storage that was never moved. It reads it as Compze's serializer can,
  which may lose data silently. As far as I know, only JAStudio and the tooling hold such storage, and both will be told.
- **As built** (2026-11-29): the branch `harmonize-serialization-migration`. The record is the file
  `written-by-compzes-serializer.txt` beside the classes' folders, which version control keeps with the files, or a row of
  the class name `compze:written-by-compzes-serializer`, each written in the commit that rewrites everything. (It lay in
  `.state-store` at first, which version control ignores, so a fresh clone of a moved corpus would have been moved again:
  found on JAStudio's real corpus, 2026-11-30.) The load cache a move writes is of the files before the rewrite, so the
  start after a move reads every file once more: about 24 s for JAStudio, once, left as it is. Its 17 packages, those whose sources differ from main's and every
  package that depends on one, are at `<the last released version's numbers>-0.migration.1`, such as Compze.Teventive
  `0.10.0-0.migration.1`. That sorts below the last released version, so that Compze's own builds, which take the
  highest version of a package outside their solution, never take it, and below the next public release, which
  C-Prepare-Release prepares once the clean cut is merged.

### 4. The MemoryPack cache stays

It holds the same snapshots, but only as a cache: the files are the truth, and a cache that no longer fits the snapshot
type costs one start that reads every file. Magnus accepted its `[MemoryPackable]` requirement when
it was built. The rule says so: a cache rebuilt from what Compze's serializer stored is plumbing.

### 5. `EntityIdJsonConverter` stays

No Compze component will serialize a consumer's ids with System.Text.Json any more. It stays for consumers' own
System.Text.Json, such as a web API answering with an `EntityId`, and for the endpoint advertisement's `EndpointId`. The
sealed ids, merged 2026-11-30, made it private: each id type carries its converter as its attribute.

### 6. The rule, written down

- `.claude/rules/02-universal-compze/01-strategy/`: a rule that a component serializing a consumer's types uses Compze's
  serializer, why (free renames, domain types as they are), and what is outside it (plumbing, caches).
- The published pages: `the-memory-image-state-store.md` and the examples in `taggregate-stores.cs`.

## What it costs consumers

Each moves once, at the version bump that takes it, through part 3.

- **JAStudio** (jastudio-agent-rep, 2026-11-29): its corpus, tens of thousands of note files in a repository of their own,
  is rewritten once, at the first start, and committed with the source. It loses control of the bytes: camelCase
  names become Compze's PascalCase, its string enums become numbers, and its strict check of unknown members
  (`JsonUnmappedMemberHandling.Disallow`) goes. `VocabMatchingDto.Condition`, a System.Text.Json `JsonObject`, must
  become a type of its own: Newtonsoft can't serialize a `JsonObject` (the probe fails on its `Parent` loop). The
  MemoryPack cache costs it one cold start.
- **The tooling:** its hub's rows are rewritten once, at the first start (camelCase, string enums and omitted nulls
  today). A snapshot that holds a value object its own System.Text.Json converter writes, such as `SessionId`, holds the
  primitive instead, since Compze's serializer runs no converters of a consumer's. Native AOT isn't touched: the store is
  used only by the hub, which isn't AOT-published.
- **Speed:** Newtonsoft is slower than System.Text.Json, unmeasured here. A cold load of a large store reads every file
  with it; the MemoryPack cache spares the warm starts. I'll measure a cold load before and after in part 2.

## Found on the tooling's real data

state-on-compzes-serializer moved a copy of the tooling's hub database with the migration build, 2026-11-29: 845
taggregates on PostgreSQL, nothing lost, each rewritten row byte-identical to what Compze's serializer writes of the old
reading. Loading took 377 ms with Compze's serializer, against 395 ms with System.Text.Json. It found:

- **A computed property returning a collection couldn't be read:** Newtonsoft fills the collection a read-only property
  returns. **Fixed** on this branch: Compze's serializer writes a computed property and never reads it
  (`LeaveComputedPropertiesUnread`). The migration build doesn't have the fix: there, mark such a property `[JsonIgnore]`.
- **A value object whose one constructor is private can't be read,** such as the tooling's `SessionId`. The tooling gave its
  ids a BCL `TypeConverter`. Magnus decided on 2026-12-02 that both serializers store a consumer type whose converter
  converts to and from strings as its invariant text, including dictionary keys. This behaviour is specified and documented.
  **Open, for Magnus:** whether Compze's serializer honours System.Text.Json's `[JsonConstructor]` too, as it does `[JsonIgnore]`.
- **Compze.Must's `DeepEqual` writes a `$type` for a collection behind an interface,** so a snapshot read back fails against
  the original, an array against a `ReadOnlyCollection`, unless `WithoutTypeNames()` is set. **Open:** whether Must should
  compare such collections as Compze's serializer writes them, without the type.

## Not in this design

- **A Compze serializer on System.Text.Json,** for speed or Native AOT. The renames could be had through a
  `JsonTypeInfo` modifier that takes the polymorphism from the type map. Under AOT, though, the consumer would supply a
  source-generated context for every type, and private setters can't be reached without attributes or reflection. So
  "domain types as they are" under AOT is unverified, and probably partial. Nothing asks for it now.
- **Options for Compze's format,** such as camelCase: a format for every consumer, not one per store.
- **Rows naming their class by its `TypeId`.** `rows.ClassNamed<User>("user")` is a rename-safe name for a class, which is
  the type map's job too. I first recommended replacing it, but a row's class name is how part 3 finds what the earlier
  reader reads, so it stays. Worth another look once JAStudio and the tooling have moved.

## Increments

Each builds, passes C-Test, and is committed and pushed on the branch `harmonize-serialization`:

1. The rule and this design.
2. Compze's serializer: dictionaries keyed by value wrappers read back, collections behind interfaces without `$type`,
   `[JsonIgnore]` honoured (part 1).
3. The store through Compze's serializer, the public builder changed, the published pages (parts 2, 4, 5).
4. The migration build (part 3), on a branch of its own, to the pending-release feed only.
5. Merge increments 1 to 3 through compze-agent-rep. JAStudio and the tooling move through the migration build, then the
   public release goes out on Magnus's go-ahead.
