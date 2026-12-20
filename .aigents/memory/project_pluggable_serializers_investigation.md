---
name: project-pluggable-serializers-investigation
description: "2026-11-29 look at consumer-supplied serializers and a System.Text.Json Compze serializer, per internal serializer seam; what a probe on .NET 11 proved System.Text.Json can and can't do of Compze's serializer rules."
metadata:
  node_type: memory
  type: project
  originSessionId: d7de920f-244c-43d2-a951-9a0fab6c0ea8
  modified: 2026-12-01T10:14:33.342Z
---

Magnus asked (2026-11-29, branch `pluggable-serializers`) how hard it would be to (a) let consumers plug in their own
serializers and (b) support System.Text.Json, per serializer seam (`ITessagingSerializer`, `ITypermediaSerializer`,
`ITeventStoreSerializer`, `IDocumentDbSerializer`, `ITaggregateSnapshotSerializer`). No code changed; answer given in chat.

Probe (`$TEMP/stj-probe/probe.cs`, SDK 11.0.100), System.Text.Json with reflection and resolver modifiers:

- **Works:** `$type` holding a type-map id via `JsonPolymorphismOptions` built from a type list (interfaces and class
  hierarchies, nested); private setters and get-only auto-property backing fields via `JsonPropertyInfo.Set`; a non-public
  default constructor via `JsonTypeInfo.CreateObject`, even when a public constructor with parameters exists; computed
  properties written and not read (the default); dictionary keys through `ReadAsPropertyName`/`WriteAsPropertyName`.
- **Doesn't:** polymorphism on `object` (throws "Invalid JsonTypeInfo operation for JsonTypeInfoKind 'None'"; an
  object member reads back as `JsonElement`); a derived type not listed up front, such as a constructed generic, throws;
  `$type` not first throws unless `AllowOutOfOrderMetadataProperties`. I first judged the custom converter unneeded since
  `PublisherTevent.WrapIn` closes wrappers over runtime types; wrong: `ITeventStoreReader.GetHistory` returns them behind
  `ITaggregateTevent<ITaggregateTevent>`, so the spike has the converter for interfaces and abstract classes.

**The spike (2026-11-30):** branch `spike-system-text-json`, never merged as it is; findings in
`dev_docs/WIP/system-text-json-spike.md`, deleted on 2026-12-20 once the serializer had moved onto System.Text.Json. The whole suite passes on System.Text.Json (SqliteMemory, the three
database servers, all three DI containers) except four id specifications, by design. What it took beyond the probe:
defaults for constructor parameters no property matches (an added never-written property of the parameter's name),
the BCL serialization callbacks, and the converter. Magnus will review the code. Speed (threadripper, 2026-11-30, benchmarks in Compze.Tests.Benchmarks):
warm and alone, after Newtonsoft's binder and three spike optimizations (vectorized encoder, compiled private setters,
System.Text.Json's own polymorphism for listable interfaces; emitted IL measured no faster and was reverted), System.Text.Json
writes 1.4–1.5× and reads 1.15–1.3× as fast, with 2.2–3.2× less memory (spike doc, `e48344824`); through the memory image
state store, whose own work dominates (10–19 µs a note, confirmed by reading in a fresh container, which costs only 6–8 ms more
than warm), 1.1–1.4×. Profiles misled three times: one overstated a hotspot sixfold, one put most of a cold load in deserializing,
one understated Newtonsoft's renaming pass (a quarter–third of writing; the fix halved it). Check by benchmark, not by a
profile's share. Newtonsoft's `TypeMapSerializationBinder` (branch `newtonsoft-serialization-binder`, off main, Magnus's go
2026-11-30) replaced `RenamingDecorator`; not yet on main when written. JAStudio's store starts from its MemoryPack cache, so its usual start skips the JSON path. `SignalFromAnotherThread` there fixes
three memory image specifications that hung on a failed unit of work: worth main whatever becomes of the spike.

**UTF-8 seams (2026-11-30, Magnus's go):** done for the memory image store's files (`5e4eba2fe`): `ITaggregateSnapshotSerializer`
has `SerializeToUtf8`/`DeserializeFromUtf8`, System.Text.Json native, Newtonsoft by converting defaults; files skip a byte order
mark. System.Text.Json's cold load 13–16% faster, 2.4–2.6× less memory. Tessaging's transports: stay on text, his decision on my recommendation
(about a thousandth of a tessage's cost).

**JAStudio's try (2026-11-30):** Magnus wants JAStudio run on the System.Text.Json serializer against its real corpus
(forwarded by serializing-changes, which does JAStudio's side). Branch `spike-system-text-json-jastudio-build` (the spike
plus harmonize-serialization-migration, for `ReadingOnceWhatAnEarlierSerializerWrote`) put 47 packages at
`<last release>-0.stj-spike.1` on `~/.nuget/compze-pending-release-feed`. Over on 2026-12-01 (stj-serializer-spike, for
serializing-changes): the serializer is in Compze's prepared release instead. The nupkgs were already gone from the feed;
I removed the worktree and the local branch (`origin/spike-system-text-json-jastudio-build` stays, never to be merged or
released) and the 10 cached copies in `~/.nuget/packages`.

**Magnus's bar (2026-11-29):** System.Text.Json working mostly equivalently for a greenfield consumer. Not hot-swap
compatibility with Newtonsoft's bytes or data: I had aimed there unasked, and it was what made the design expensive.
The serializer specifications keep exact expected text, one per serializer: "Roundtrip will not catch us accidentally
breaking compatibility with stored data."

**Ids (2026-12-01):** main sealed them (`EntityId`, `TessageId`, `EndpointId`, no hierarchy), merged into the spike at
8bf2c094b. Magnus then wanted "complete compatibility" and "the smaller and cleaner json": both serializers write and read an
id only as its `Guid`'s text (5668af33f); the old `{"Value": …}` form no longer reads. Since then both serializers write the
same text everywhere, so the serializer specifications keep ONE expected text (this supersedes "one per serializer" above).

**On main (2026-12-01):** spike-system-text-json merged at 9c6919151 (CI green). Both serializers write the same text:
strict reading + `[RemovedMembers]` (topic 7), ids as Guid text (12), converter/single values behind declared types refused
(9), compiler-made and .NET non-public types refused by the type map (13). Magnus later (topic 44, via compze-owner-rep):
"Compze will NEVER write a collection declared as an interface without `$type`": correction on branch
collections-behind-interfaces-keep-their-type (cd2bf0db2; collection-expression lists written as List<T>; ids got
TypeConverters), merged at ff4ad7ce2 and released 2026-12-01 (Compze.Serialization.SystemTextJson 0.1.0-alpha). **Reversed 2026-12-09** (topic fbe8bf8b0cd94b06b792f804cdf2ea06, Magnus's "Yes"): a List/HashSet/Dictionary that is what its collection interface reads back as, or a collection expression's list (`[]` included), is written without `$type` again; Compze.Serialization.SystemTextJson 0.5.0-alpha. After the
release: topic 8 (a value behind `object` keeps its `$type`; single values there refused) merged at 008da96b7. It broke a consumer's
own `[JsonExtensionData] Dictionary<string, object>` on System.Text.Json (values went through the object converter), which I found
after merging. Fixed by `ExtensionDataOfObjectsHoldsTheStoredJson`, a JsonElement view of the dictionary, merged at d3054f878. This
pluggable-serializers hsession then ended. Left on topics 3 and 5: unmeasured leftovers (Newtonsoft builds a serializer per
`JsonConvert` call; the converter's `JsonNode` for wrapper tevents' interfaces; cold-load allocations not followed up).

**Why it matters:** the decision of the same day that consumer types go through Compze's serializer (see
[[project-harmonize-serialization]]) leaves room for a second implementation of Compze's serializer, not for consumer
serializers in the transport or the tevent store.

**How to apply:** if System.Text.Json work starts, start from these facts rather than re-probing; Compze's ids carry
`[JsonConverter(typeof(EntityIdJsonConverter))]`, which an options-level converter overrides.
