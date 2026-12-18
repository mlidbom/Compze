# Serialization samples: what earlier builds stored, read back by a specification

Design, put to Magnus one decision at a time on the topic
[Stored tevents' safety: the round-trip check, and serialization samples?](cloyt:topic?id=f3036d785ce38427232745c11e2b23cd),
in the pow [stored-tevents-read-back-from-samples](pow:bf7fcbfc8d39f50bad845241eee0f7f1).

## The goal

A change that would stop a new build from reading what an earlier build stored fails a specification before it ships.
The means Magnus approved: **serialization samples**, checked-in JSON of each stored type as earlier builds wrote it,
read back by a specification.

## What is stored today, and how it is read (2026-12-18)

- **Neither consumer uses the tevent store.** Cloyt's hub and JAStudio keep their taggregates in the memory image state
  store, as snapshots: Cloyt in tables, JAStudio in JSON files, its corpus. Cloyt's endpoints also keep tessages in
  their inboxes and outboxes, which an upgrade may find waiting.
- **Every kind of stored value is read by a strict reader of Compze.Serialization.SystemTextJson:**

  | Stored value | Written as | Read |
  |---|---|---|
  | taggregate snapshot | the snapshot type of its taggregate's class | strictly |
  | tevent in the tevent store | the wrapper `TaggregateTevent<TTevent>`, without what `TaggregateTevent` and `TaggregateTeventWithIdentity` declare, which the store keeps in columns | strictly |
  | document | its own type | strictly |
  | tessage in an inbox or outbox | its own type | strictly, but a subscriber reads a tevent from another endpoint skipping members it doesn't know |

  The readers of snapshots, documents and tessages have the same rules today; the tevent store's reader adds its own.
  See `which-readers-skip-unknown-members.md` beside this document.
- **So samples cover every kind of stored value, not only tevents,** snapshots first by what is stored today. The goal
  is what an earlier build stored, whatever its kind.

## What already stops a bad read, and what doesn't

- **A strict read refuses a stored member the type has no member for,** naming the member and
  `Compze.Abstractions.Serialization.RemovedMembersAttribute`. A stored member renamed without keeping its stored name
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

## The design, one decision at a time

Each decision goes to Magnus on the topic as a recommendation he can answer yes or no. Its state is recorded here.

### 1. Whose stored types get samples: consumers' too, through a public testing surface

**Recommended; put to Magnus 2026-12-18, and again beside the surface's code (decision 5), which he asked to see
first.**

- **Consumers' types are where stored members are renamed:** Cloyt's and JAStudio's taggregates, their snapshots and
  their tessages. Compze's own stored formats change seldom, and the same surface covers them, from Compze's own
  specifications (decision 6).
- **It has to be public:** a consumer can't read a sample as Compze's stores read it without Compze's internal
  serializers. The alternative, samples of Compze's own types only, needs no public API and protects no consumer's data.
- **A consumer's samples also check each Compze upgrade:** they were written by its earlier builds, with the Compze it
  had then, and are read by the Compze it upgrades to. A change in Compze that breaks its stored data fails its own
  specifications.

### 2. How a sample is made (to come)

Recommendation, not yet put:

- **From values a specification lists,** such as a snapshot of each taggregate class, filled as a realistic one is: the
  consumer knows its domain, and builds such values in its specifications already.
- **Written once:** for each value, the surface writes what the store would write of it, and keeps it as a new sample
  when no sample of that type has its shape: the same members, nested the same way, with the same `$type`s. A type that
  gains a member gets a new sample beside its old ones; a value whose shape a sample has adds nothing.
- **Never written over:** an old sample is changed only by deleting it, by hand, which shows in the commit.
- **The run that writes a sample fails,** listing what it wrote, so that no sample is left uncommitted: the next run
  passes. CI, with a fresh checkout, fails for any sample a change didn't commit.

Weighed and not recommended:

- **Taken from real stored data,** such as a row of each type from a database or a file of JAStudio's corpus. Realistic,
  but it may hold private data, and it needs a way to read a real store, which is the closed check of topic
  [A check that a new build reads everything an endpoint stores](cloyt:topic?id=a463da1523f24081bec1942f6cc649f2).
- **Generated from each type's members,** with a made-up value for each. Nothing for the consumer to write, but
  constructors that check their arguments, polymorphic members and ids make it brittle, and made-up values check little.

### 3. What the specification checks (to come)

Recommendation, not yet put. For each sample:

1. Its type, named by its type id, still resolves through the consumer's type map.
2. Its stored JSON reads, with the reader of its kind, strictly.
3. What was read, written again, holds everything the sample held: each member the sample holds with a value comes back
   with an equal value, nested members and the items of arrays included, arrays in order, numbers by their value and
   `$type`s by the type they resolve to.

**No difference:** member order, formatting, members the sample doesn't hold or holds as null, members only the new
build writes, and members the type names as removed with `[RemovedMembers]`. Every sample is checked, and the failure
lists every sample that failed, each with the member, what was stored and what came back.

The same check, run over every row of a real database instead of over samples, is the check of the closed topic
[A check that a new build reads everything an endpoint stores](cloyt:topic?id=a463da1523f24081bec1942f6cc649f2). Building
it for the samples makes that one cheap later; not recommended now, as Magnus closed it.

### 4. Where samples live (to come)

Recommendation, shown in decision 5's code: in the consumer's specification project, in a folder beside the
specification that checks them, found from its source file, and checked in. One file for each sample, named by what it
is stored as and a short hash of its shape, so that two branches adding samples of the same type don't collide. The
file holds the kind of value, what it is stored as (a snapshot's class name, or a type id), the type's name when it was
written, for whoever reads it, and the stored JSON.

### 5. The public surface

**Proposed to Magnus 2026-12-18, at his request, as code with decision 1:** `ISerializationSamples`, in
`src/Compze.Serialization.SystemTextJson/Testing/ISerializationSamples.cs`, and a consumer's specification using it in
`test/Compze.Tests.Integration/CQRS/SerializationSamples/What_earlier_builds_stored_reads_back.cs`. Not built: its
factory throws. The calls in it:

- **Where:** proposed as a `Testing` namespace in Compze.Serialization.SystemTextJson, as
  `Compze.Teventive.MemoryImageStateStore.Testing` is in its package. To be recommended with the next decision instead, on
  compze-owner-rep's point: a package of its own, Compze.Serialization.SystemTextJson.Testing, as Compze.Tessaging.Hosting.Testing
  and Compze.Sql.Testing are, so that no production consumer of the serializer ships a testing API. It reaches the
  serializers through `InternalsVisibleTo`, which Compze uses between its libraries. The memory image state store's
  namespace has a reason this lacks: its file system in memory is a part of the store.
- **The consumer's types:** declared to a `TypeMapBuilder`, as its endpoint declares them; Compze's own assemblies are
  added as the serializers' registrars add them.
- **A snapshot's samples are known by the name its class is stored under,** `TaggregateFilesBuilder.FolderOf` or
  `TaggregateRowsBuilder.ClassNamed`, as the store knows its files and rows, and are read as the class's snapshot type of
  the day. A snapshot type needs no type id: they have none today, as the store writes no `$type` at a snapshot's root.
  The other kinds are known by their type id, as their rows are.

### 6. Compze's own stored formats (to come)

Recommendation, not yet put: Compze's specifications use the same surface, with values of test types built on Compze's
base classes and values: the tevent store's wrapper, the tessage and tevent base classes, `EntityId` and the collections
of Compze.SystemBX. A change to how Compze stores them then fails before it ships, and a deliberate one is made by
deleting the sample, with a changelog entry telling consumers that their stored data no longer reads. Compze's internal
stored tessages, such as `ScheduledTeventPublication`, can't be built through the public API: open whether they get
samples, in an `*.InternalSpecifications` project.

## compze-owner-rep's changes to the surface, weighed (2026-12-18)

compze-owner-rep recommended the surface to Magnus with three changes and a smaller one (the topic's entry 14). Each goes
to Magnus after his answer to decision 1, where it isn't already settled:

1. **A package of its own:** agreed. See decision 5.
2. **Fail for a stored type with no sample:** agreed, and wider than the type map's tessages and tevents. Coverage is
   checked on the values listed, as a type with a value listed has a sample after its first run. Every concrete class
   in the assemblies the consumer declares needs a value listed when it is:
   - an `ISnapshotable<,>` taggregate: a snapshot. Snapshots are most of what consumers store today, and their types
     are in no type map;
   - an `IExactlyOnceTessage`: a tessage, as an inbox and an outbox keep it;
   - an `ITaggregateTeventWithIdentity`: a tevent, as a tevent store keeps it, or a tessage. Its documentation says a
     tevent store and Tessaging's delivery guarantees require it, so each such class is stored somewhere.

   Documents can't be told from other types, so they aren't covered. Cost: a value of each class, about 30 exactly-once
   tessage classes in Cloyt besides its snapshots.
3. **NCrunch's copy of the source:** agreed that a sample written there is lost. NCrunch gives the original project's
   path in the environment variable `NCrunch.OriginalProjectPath`, so the surface can read and write the samples in the
   real checkout. But NCrunch runs the specification at each compile while a member is being typed, so it would write a
   sample of each half-typed shape: each fails at once, as the finished code can't read it, and must be deleted by hand.
   To recommend: under NCrunch, read the samples from the real checkout and write none, failing with what is missing and
   that a run outside NCrunch writes it. The strongest reason for writing anyway: no second runner is needed.
4. **No `TaggregateIdentifyingTevent.WrapIn` for the consumer:** the wrapping is the taggregate's, through its
   `Taggregate.WrapperTeventImplementation`, which a derived taggregate class overrides (Cloyt and JAStudio don't use the
   tevent store; JAStudio's notes override it). A sample wrapped otherwise has a type id no store holds. The ways to
   hide it:
   - `Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent)`: the surface finds the wrapper from the class, but the
     property is an instance's, so it would read it from an instance built without its constructor: a hack;
   - `TeventsOf(ITaggregate taggregate)`: every tevent a taggregate built in the specification has published, wrapped as
     it wrapped them. Correct by construction, and one taggregate taken through its life covers all its tevent classes;
     the consumer builds it with its container's `ITaggregateInstantiator`, as Compze's own specifications do.

   To recommend: `TeventsOf`. `WrapIn` stays public for tevent migrations, which is what it is documented for.

## Not part of this

- **`[SerializedAs]`,** Magnus's decision of 2026-11-16 to declare a stored name on the tevent interface's property:
  samples don't need it. A failing sample's message names what keeps a stored name today, `[JsonPropertyName]` on the
  class's property, and `[RemovedMembers]`.
- **The check against a real database** of topic
  [A check that a new build reads everything an endpoint stores](cloyt:topic?id=a463da1523f24081bec1942f6cc649f2), closed:
  see decision 3.
