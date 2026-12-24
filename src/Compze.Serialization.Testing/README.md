# Compze.Serialization.Testing

Serialization samples for your specifications: the JSON your stores wrote of your types, each stored in a file
checked in with your code, and read back by every later build. A change that would prevent a new build from reading what an
earlier build stored then fails a specification, not the first read in production: a stored member renamed without its
stored name declared, a type id mapping removed, or a member that no longer gets back what it stored.

## Reference the testing package of each store you use

This package knows no store. Each store's testing package adds the method that declares the store, and the methods that list
its values:

| Package | Declares | Lists |
|---------|----------|-------|
| Compze.Teventive.MemoryImageStateStore.Testing | `MemoryImageStateStore()` | `Snapshot` |
| Compze.Teventive.TeventStore.Testing | `TeventStore()` | `Tevent` |
| Compze.Tessaging.Testing | `Tessaging()` | `Tessage` |
| Compze.Teventive.Tessaging.Testing | none: it adds to Compze.Tessaging.Testing's | `Tessage<TTaggregate>`, for a taggregate's exactly-once tevents |
| Compze.DocumentDb.Testing | `DocumentDb()` | `Document` |

An application with a store of its own implements `ISampledStore` for it, and declares it with `ISampledStoresBuilder.Add`.

## List a value of each shape your stores persist

```csharp
public class What_earlier_builds_stored_reads_back
{
   [Fact] public void Every_sample_reads_back_with_nothing_lost() =>
      ISerializationSamples.FromFolder("SerializationSamples",
                                       types => types.MapTypesFromAssemblyContaining<VocabNote>(),
                                       stores => stores.MemoryImageStateStore().TeventStore().Tessaging().DocumentDb())
                           .Snapshot<VocabNote, VocabSnapshot>(AVocabWithEveryMemberSet())
                           .Tevent<User>(new UserRegistered(userId, "someone@example.com"))
                           .Tessage(new RenameVocab(vocabId, "to eat"))
                           .Document(new ReadingSettings(fontSize: 14))
                           .AssertEachReadsBack();
}
```

- **The type mappings:** declare, as your endpoint declares them to its type map, the assemblies of what your stores
  persist with a type id: tevents, tessages, documents, values behind an interface, and taggregate classes whose
  snapshots are known by their type ids. The check fails for each class your stores persist in those assemblies with no
  value listed.
  - **Pass the method that the migration of your domain database declares its types with,** if you have one. The
    migration refuses to run while a tessage is stored whose type isn't mapped, so an assembly missing there is noticed,
    and none it reads can be missing here.
  - **The assemblies your stores require are declared for you,** and no value of their classes is required.
  - Also declare each assembly whose serialized data version the samples need to record, even when its mapper maps no
    types.
- **Without type mappings:** if your stores persist only snapshots known by a name of their class's own, as a memory
  image state store that persists them in JSON files does, name the assemblies of the classes instead:
  `ISerializationSamples.FromFolder("SerializationSamples", [typeof(VocabNote).Assembly], stores => stores.MemoryImageStateStore())`.
- **The stores:** declare every store that persists your types. The check requires a value of each class a declared store
  persists, and a class that two of them persist needs one listed for each, since each writes it in its own way. Listing a
  value for a store that isn't declared throws, and a stored sample of one fails the check.
- **`Snapshot<TTaggregate, TSnapshot>`:** a taggregate's snapshot, as a memory image state store persists it. Its class's
  samples are known by the class's TypeId, `Snapshot<VocabNote, VocabSnapshot>(aVocab)`, which needs the class mapped
  in an assembly declared to the samples, or by a name of the class's own that outlives renaming it, such as the folder
  `UseFolder` gives it: `Snapshot<VocabNote, VocabSnapshot>("vocab", aVocab)`.
- **`Tevent<TTaggregate>`:** a tevent, as the tevent store persists it, wrapped as that taggregate class wraps the tevents it
  publishes.
- **`Tessage`:** an at-least-once or exactly-once tommand, or an exactly-once tevent, as an endpoint's inbox and outbox store it.
- **`Tessage<TTaggregate>`:** a taggregate's exactly-once tevent, as an endpoint's inbox and outbox store it: with the id, the version and
  the time that publishing gives it, wrapped as that taggregate class wraps the tevents it publishes.
- **`Document`:** a document, as the document db stores it.

Give each value something in every member: the check fails for a member that no sample holds a value in.

## What the check does

1. **Stores a new sample** of each value listed whose shape no sample of its type has: the same members holding values,
   nested the same way, holding values of the same types. It then fails, listing the new samples: commit them with the
   change that made them. A sample is never written over.
2. **Reads every sample back,** at the serialized data versions it was stored at, as the store reads what it holds, and
   writes what it read again as the store writes it today. It fails for a sample that doesn't read, such as one holding a
   member its type no longer has, and for each member a sample holds with a value that doesn't come back equal, such as
   one that is now computed. Member order, formatting, members held as null, members only today's build writes, and
   members the type names as removed make no difference.
3. **Fails for each class a declared store persists with no value listed for it,** in the assemblies your type mappings declare, or
   those you name:
   - **A memory image state store** persists the taggregates that are `ISnapshotable<TSelf, TSnapshot>`.
   - **A tevent store** persists the `ITaggregateTeventWithIdentity`s.
   - **An endpoint's inbox and outbox** store the `IAtLeastOnceTessage`s, which every `IExactlyOnceTessage` is too.
   - **A document db** may store any class, and none says so, so the check can't know which are missing.
4. **Fails for each member that no sample holds a value in,** naming it: a member that holds null, `Option<T>.None` or
   a collection with no items guards nothing. A member is its type's wherever the type sits, so one sample may leave it
   empty where another fills it, such as an `Option<T>` holding none in one and a value in another, or a type held in two
   places whose member is filled in one. A member added later fails the check until a value you list fills it.

## When a sample fails

- **In what a domain database stores,** a member renamed is declared on its property with
  `[RenamedFrom("Question", version: 15)]`, and a member removed on purpose on its type with
  `[RemovedMember("Question", version: 15)]`, from Compze.SerializedData: 15 is the version its assembly's serialized data
  is raised to for the change. Raise the assembly's `[assembly: SerializedDataVersion(15)]`, and run the migration of the
  application's domain database as the build is deployed. The samples stored before the change are read at their
  versions, and pass. The check stores a sample of the type as it is now: commit it with the change.
- **In a snapshot that a memory image state store persists in JSON files,** which no migration rewrites, a member renamed
  retains its stored name with `[JsonPropertyName("Question")]` on its property, and a member removed on purpose is named on
  its type with `[RemovedMembers("Question")]`. Both hold at every version. Only a migration of a domain database reads
  `[RenamedFrom]` and `[RemovedMember]`.
- **A type renamed** retains its type id; a type retired is read as another with `ReadRetiredTypeAs`.
- **A sample is deleted** only when nothing stored as it holds needs to be read any longer. For what a domain database
  stores, the check says when: once every database is migrated past the change, and the assembly's
  `MinimumSupportedVersion` raised, the declarations and the samples stored before them are deleted together.

[Serialized data versions](https://compze.net/docs/serialized-data/serialized-data-versions.html) on compze.net says more.

## The samples' files

The folder is relative to the specification's source file. Under NCrunch, which compiles a copy of your project, it is
the same folder in the checkout NCrunch copied. Each sample is a file of its own, in a folder for its kind:

```json
{
  "Kind": "Snapshot",
  "StoredAs": "vocab",
  "WrittenAs": "MyApp.Notes.VocabSnapshot",
  "SerializedDataVersions": { "MyApp.Notes": 14 },
  "Stored": {
    "Id": "312bdec4-3a0a-4186-b0e7-49efbcbe5ffc",
    "Question": "食べる",
    "Meaning": "to eat"
  }
}
```

- **`StoredAs`:** the type id the store knows the value by, or, for a snapshot listed by one, the name its class is stored
  by, so renaming a class changes nothing.
- **`WrittenAs`:** its type's name when it was written, for whoever reads the file.
- **`SerializedDataVersions`** records the versions that the assemblies in `ITypeMap.Assemblies` declared with
  Compze.SerializedData's `[assembly: SerializedDataVersion(n)]` when the sample was stored. A sample is read at those
  versions. A missing version means version 0. A sample stored at a version of an assembly below its
  `MinimumSupportedVersion`, or above the version the build declares, fails the check.
