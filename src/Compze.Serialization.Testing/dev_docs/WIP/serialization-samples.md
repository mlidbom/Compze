# Serialization samples: what earlier builds stored, read back by a specification

Design, put to Magnus one decision at a time on the topic
[Stored tevents' safety: the round-trip check, and serialization samples?](cloyt:topic?id=f3036d785ce38427232745c11e2b23cd),
in the pow [stored-tevents-read-back-from-samples](pow:bf7fcbfc8d39f50bad845241eee0f7f1).

## The goal

A change that would stop a new build from reading what an earlier build stored fails a specification before it ships.
The means Magnus approved: **serialization samples**, checked-in JSON of each stored type as earlier builds wrote it,
read back by a specification.

## What is stored today, and how it is read (2026-12-18)

- **Neither consumer uses the tevent store.** Cloyt's hub and JAStudio store their taggregates in the memory image state
  store, as snapshots: Cloyt in tables, JAStudio in JSON files, its corpus. Cloyt's endpoints also store tessages in
  their inboxes and outboxes, which an upgrade may find waiting.
- **Every kind of stored value is read by a strict reader of Compze's serializer, then Compze.Serialization.SystemTextJson:**

  | Stored value | Written as | Read |
  |---|---|---|
  | taggregate snapshot | the snapshot type of its taggregate's class | strictly |
  | tevent in the tevent store | the wrapper `TaggregateTevent<TTevent>`, without what `TaggregateTevent` and `TaggregateTeventWithIdentity` declare, which the store persists in columns | strictly |
  | document | its own type | strictly |
  | tessage in an inbox or outbox | its own type | strictly, but a subscriber reads a tevent from another endpoint skipping members it doesn't know |

  The readers of snapshots, documents and tessages have the same rules today; the tevent store's reader adds its own.
  See [which-readers-skip-unknown-members.md](../../../Compze.Tessaging/dev_docs/which-readers-skip-unknown-members.md).
- **So samples cover every kind of stored value, not only tevents,** snapshots first by what is stored today. The goal
  is what an earlier build stored, whatever its kind.

## What already stops a bad read, and what doesn't

- **A strict read rejects a stored member the type has no member for,** naming the member and
  `Compze.Internals.Serialization.RemovedMembersAttribute`. A stored member renamed without preserving its stored name
  (`[JsonPropertyName]` today) is therefore no longer lost without a word: it fails the first read of old data, in
  production. A sample moves that failure to a specification.
- **The same holds for type ids.** A stored `$type`, or the type of a row, whose mapping was removed or given another
  GUID, no longer resolves. A sample that names its type by its type id catches it.
- **The analyzer sees only today's code, and only tevent classes:** CompzeTeventive0016 reports a tevent class's
  property that Compze's serializer writes and can't read back, being computed, or not written, being implemented
  explicitly. It can't know what an earlier build stored.
- **What a strict read lets through, losing data:**
  - a stored member that is now a computed property: Compze's serializer writes it and never reads it
    (`DomainTypesAsTheyAre`), so the stored value is dropped without a word;
  - a setter or a constructor that changes or drops what it is given;
  - a converter that no longer reads what an earlier one wrote as it was.

  Only writing back what was read, and comparing it with what was stored, catches these.
- **A subscriber skips members it doesn't know** in a tevent from another endpoint, so a publisher's rename is lost
  there without a word. A sample is always read strictly, so the publisher's own samples catch it.

## Decided, and built

Magnus approved on the topic, 2026-12-18: consumers get the surface (entry 15, "OK" to compze-owner-rep's
recommendation of entry 14, with its three changes), and `Tevent<TTaggregate>` (entry 17, "LGTM").

- **The surface:** `ISerializationSamples`, in a package of its own, Compze.Serialization.Testing, so that
  no production consumer of the serializer ships a testing API. Its `StoredValues` writes and reads each kind of value
  with the store's own serializer, which each store grants it through `InternalsVisibleTo`, and finds what a read loses
  through `IStoredJson`, the public API of Compze.Internals.Serialization. Until 0.76.0-alpha `StoredValues` was
  `_internal` in Compze.Serialization.SystemTextJson, and the stores' serializers were its own.
- **How a sample is made:** from values a specification lists. A value whose shape no sample of its type has is stored as
  a new sample, and the run that stores one fails, listing it, so that it is committed. A sample is never written over.
  - The shape is the paths of the members holding a value, with the `$type`s: a member holding null guards nothing.
  - A file is named by what it is stored as, or its type's sname, and a hash of its kind, what it is stored as and its
    shape. A file changed by hand retains its name, so a sample of its old shape takes the next free number.
- **What the check counts as a loss:** a member the sample holds with a value that doesn't come back equal when read and
  written again; numbers by value, `$type`s by the type they resolve to. Member order, formatting, members held as null,
  members only today's build writes and members the type names as removed are no loss.
- **Snapshots are known by their class's TypeId, or by a name of the class's own,** such as the folder `UseFolder`
  gives it, and read as the snapshot type listed under it: a snapshot type needs no type id. The other kinds are known
  by their type id. A snapshot known by its class's TypeId is stored in a file named by the class's sname.
- **A tevent is wrapped as its taggregate class publishes it,** `Tevent<TTaggregate>`. The class declares its wrapper
  with the protected virtual instance property `Taggregate.WrapperTeventImplementation`, so Teventive reads it from an
  instance made without running a constructor (`_internal.TaggregateTeventWrapper`, marked `hack:`). That gives
  what publishing uses for every override that returns a type, as every override in Compze, Cloyt and JAStudio does.
- **A class the stores persist with no value listed fails the check,** compze-owner-rep's change 2, widened, my call:
  every concrete class, in the assemblies the consumer declares, that is an `ISnapshotable<,>` taggregate (snapshots
  are most of what consumers store, and their types are in no type map), an `IExactlyOnceTessage`, or an
  `ITaggregateTeventWithIdentity`, which a tevent store and Tessaging's delivery guarantees require. Documents can't be
  distinguished from other types, so they aren't covered.
- **Under NCrunch,** compze-owner-rep's change 3: the samples are read and written in the checkout NCrunch copied, found
  through its environment variable `NCrunch.OriginalProjectPath`. A risk, to watch: NCrunch runs the specification at
  each compile, so a member half typed can leave a sample of its shape, which the finished code fails to read and which
  is deleted by hand. Not seen yet; if it bites, NCrunch could read the samples and write none.
- **Specifications:** `test/Compze.Serialization.Testing.Specifications`, through the public surface alone,
  with a small consumer domain of its own, a cat. The NCrunch path isn't specified: it reads a process-wide environment
  variable.

## After the first release: two changes (0.68.0-alpha)

Magnus's word on the topics [Compze wish: serialization samples without a type map](cloyt:topic?id=6508a0f9475944a1aa4ff3b9b5e7779b)
and [Compze wish: serialization samples of a whole endpoint, from its own declarations](cloyt:topic?id=7108f821f7374fefa55f8f910922da77),
2026-12-18, from JAStudio's and Cloyt's adoption:

- **`In` takes the assemblies of the stored classes,** and the type declarations only of what the samples hold with a
  type id. The type map no longer decides where the check looks for the stored classes: doing both jobs made a consumer
  that stores only snapshots declare a type id strategy its production doesn't make. The old `In(folder, declareTypes)`
  is removed, at compze-owner-rep's recommendation.
- **A stored member no sample of its class holds a value in fails the check,** named: null, `Option<T>.None` and an
  array with no items hold no value. Across the samples of a class, not per sample. It found, at once, a tevent listed
  without its order id in Compze's own samples.
- **No value generator, in Compze or in a consumer's specifications.** Magnus: "There is nothing wrong with 800 lines of
  trivial code that is trivial to maintain that gives us good reliable test coverage." Values are set by hand.

## Compze's own stored formats

Magnus approved on the topic, 2026-12-18 (entry 22, "yes"): Compze's own specifications store samples of what Compze decides of
its consumers' stored data. `test/Compze.StoredFormats.Specifications` lists, through the same surface, values of an order
built on Compze's base classes and values: the tevent store's wrapper, the members of `TaggregateTevent`,
`TaggregateTeventWithIdentity` and `Remotable.ExactlyOnce.Tommand`, `EntityId`, `Option<T>` both ways, Compze.SystemBX's
`ImmutableValueEqualityList<T>`, a dictionary keyed by `EntityId`, values behind an interface and behind `object`, and an
array behind a collection interface. Its samples are checked in beside it.

- **A change to one of these forms on purpose** deletes the samples it no longer reads, with a changelog entry warning
  consumers that the new build can no longer read their stored data.
- **Left out:** Compze's internal stored tessages, such as `ScheduledTeventPublication`, which the public API can't build.

## Serialized data versions: step 5 of the data migrations (2026-12-20)

The design of topic [Automated data-upgrade migrations](cloyt:topic?id=52f340630065403485558b65c688653a) ignores the
declarations of Compze.SerializedData at run time: only a migration applies them. A build past a rename could then no
longer read a sample stored before it. Step 5,
[Data migrations step 5: serialization samples say which versions they were stored at](cloyt:topic?id=9c2581f71c754d9c838bfb447b953042),
in the pow [data-migrations-samples-and-page](pow:5f099d8e1aa1d25cf10c5892a3b3e705):

- **A sample's file records the versions it was stored at.** Like a domain database, it records the versions declared by
  the assemblies in `ITypeMap.Assemblies`, including an assembly whose mapper maps no types. When every assembly is at
  version 0, the file omits `Compze.SerializedData.SerializedDataVersions` so existing samples stay unchanged.
- **A sample is read as a migration reads a stored value:** with each store's serializer at the sample's versions, its
  `At(versions, typeMap)`, and written with the store's own serializer. It is compared through `IStoredJson.At` at the
  sample's versions, so that a renamed member under its new name is no loss. The stores' migrators, step 4, use the same
  `At` forms. No sample reads a tessage skipping unknown members, so `SkippingUnknownMembersAt` is used only in
  `TessagingSerializer.At`, for the inbox's migrator.
- **The coverage of members** lists a sample's members through `IStoredJson.At` at its versions too, so a member renamed
  since a sample was stored holds a value in it under its current name.
- **A sample below an assembly's `MinimumSupportedVersion`, or above the build's version, fails the check** in a section of
  its own, without being read. Below the minimum, the message says to delete it with the declarations only it needed.
- **What a failing sample's message recommends** stayed `[JsonPropertyName]` and `[RemovedMembers]`, as did the README,
  until the stores' migrators were released: `[RenamedFrom]` alone would have left a consumer with containers that reject
  their old rows and nothing to run (serialized-data-migration-tooling, 2026-12-20). Step 6,
  [Data migrations step 6: the published page and the changelogs](cloyt:topic?id=730d5d15ff8c43478d3d4fdca86baa70),
  released after them, has both recommend `[RenamedFrom("…", version: n)]` and `[RemovedMember("…", version: n)]`,
  raising the assembly's `SerializedDataVersion`, and running the migration, for what a domain database stores. A memory
  image state store in JSON files is outside the migrations, so a snapshot whose sample doesn't read back gets
  `[JsonPropertyName]` and `[RemovedMembers]` recommended too: the samples can't determine where a snapshot is stored, while
  tevents, tessages and documents are only ever in a domain database (compze-head's review, 2026-12-20).
- **The specifications' domain** declares version 2, with `MinimumSupportedVersion = 1`: renames on a tessage and on a
  tevent interface's property, and a member removed from a document. The cat's snapshot retains `[JsonPropertyName]` and
  `[RemovedMembers]`: `Specifications.When_the_stored_classes_are_named_by_their_assembly_and_no_type_ids_are_declared` lists it with no type map of the domain's
  assembly, which a type with declarations would be rejected in, and those attributes must go on working until they are
  removed.

## Weighed and not chosen

- **Samples taken from real stored data,** a row of each type from a database or a file of JAStudio's corpus: realistic,
  but it may hold private data, and needs a way to read a real store.
- **Samples generated from each type's members,** with made-up values: constructors that check their arguments,
  polymorphic members and ids make it brittle, and made-up values check little.
- **`TeventsOf(ITaggregate)`,** every tevent a taggregate built in the specification published: correct by construction,
  but a taggregate retains none of the tevents it has delivered, and building one needs a container.

## Not part of this

- **`[SerializedAs]`,** Magnus's decision of 2026-11-16 to declare a stored name on the tevent interface's property:
  samples don't need it. A failing sample's message names Compze.SerializedData's declarations, `[RenamedFrom]` on the
  class's property, and `[RemovedMember]`.
- **The check against a real database** of topic
  [A check that a new build reads everything an endpoint stores](cloyt:topic?id=a463da1523f24081bec1942f6cc649f2), closed.
  `StoredValues.GetRoundTripLosses` is the check it would run over every row: building it would be cheap now.
