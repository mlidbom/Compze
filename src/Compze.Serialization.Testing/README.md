# Compze.Serialization.Testing

Serialization samples for your specifications: the JSON Compze's stores wrote of your types, each stored in a file checked
in with your code, and read back by every later build. A change that would prevent a new build from reading what an
earlier build stored then fails a specification, not the first read in production: a stored member renamed without
retaining its stored name, a type id mapping removed, or a member that no longer gets back what it stored.

## List a value of each shape your stores persist

```csharp
public class What_earlier_builds_stored_reads_back
{
   [Fact] public void Every_sample_reads_back_with_nothing_lost() =>
      ISerializationSamples.In("SerializationSamples", [typeof(VocabNote).Assembly], types => types.MapTypesFromAssemblyContaining<VocabNote>())
                           .Snapshot<VocabNote, VocabSnapshot>(AVocabWithEveryMemberSet())
                           .Tevent<User>(new UserRegistered(userId, "someone@example.com"))
                           .Tessage(new RenameVocab(vocabId, "to eat"))
                           .Document(new ReadingSettings(fontSize: 14))
                           .AssertEachReadsBack();
}
```

- **The assemblies of the stored classes:** the check fails for each class your stores persist in them with no value listed.
- **The types:** declare, as your endpoint declares them to its type map, the assemblies of what the samples hold with a
  type id: tevents, tessages, documents, values behind an interface, and taggregate classes whose snapshots are known by
  their type ids. Compze's own are declared for you. A consumer whose samples hold no type of its own with a type id,
  such as one whose snapshots are all listed by a name, leaves it out:
  `ISerializationSamples.In("SerializationSamples", [typeof(VocabNote).Assembly])`.
- **`Snapshot<TTaggregate, TSnapshot>`:** a taggregate's snapshot, as a memory image state store persists it. Its class's
  samples are known by the class's TypeId, `Snapshot<VocabNote, VocabSnapshot>(aVocab)`, which needs the class mapped
  in an assembly declared to the samples, or by a name of the class's own that outlives renaming it, such as the folder
  `FolderOf` gives it: `Snapshot<VocabNote, VocabSnapshot>("vocab", aVocab)`.
- **`Tevent<TTaggregate>`:** a tevent, as the tevent store persists it, wrapped as that taggregate class wraps the tevents it
  publishes.
- **`Tessage`:** an exactly-once tessage, as an endpoint's inbox and outbox store it.
- **`Document`:** a document, as the document db stores it.

Give each value something in every member: the check fails for a member that no sample holds a value in.

## What the check does

1. **Stores a new sample** of each value listed whose shape no sample of its type has: the same members holding values,
   nested the same way, holding values of the same types. It then fails, listing the new samples: commit them with the
   change that made them. A sample is never written over.
2. **Reads every sample back,** as today's build reads what the store holds, and writes what it read again. It fails for
   a sample that doesn't read, such as one holding a member its type no longer has, and for each member a sample holds
   with a value that doesn't come back equal, such as one that is now computed. Member order, formatting, members held
   as null, members only today's build writes, and members the type names as removed make no difference.
3. **Fails for each class your stores persist with no value listed,** in the assemblies of the stored classes: the taggregates
   that are `ISnapshotable<TSelf, TSnapshot>`, the `IExactlyOnceTessage`s and the `ITaggregateTeventWithIdentity`s.
4. **Fails for each member that no sample holds a value in,** naming it: a member that holds null, `Option<T>.None` or
   a collection with no items guards nothing. A member is its type's wherever the type sits, so one sample may leave it
   empty where another fills it, such as an `Option<T>` holding none in one and a value in another, or a type held in two
   places whose member is filled in one. A member added later fails the check until a value you list fills it.

## When a sample fails

- **A member renamed** retains its stored name with `[JsonPropertyName("Question")]` on its property.
- **A member removed on purpose** is named on its type with `[RemovedMembers("Question")]`.
- **A type renamed** retains its type id; a type retired is read as another with `ReadRetiredTypeAs`.
- **A sample is deleted** only when nothing stored as it holds needs to be read any longer.

## The samples' files

The folder is relative to the specification's source file. Under NCrunch, which compiles a copy of your project, it is
the same folder in the checkout NCrunch copied. Each sample is a file of its own, in a folder for its kind:

```json
{
  "Kind": "Snapshot",
  "StoredAs": "vocab",
  "WrittenAs": "MyApp.Notes.VocabSnapshot",
  "Stored": {
    "Id": "312bdec4-3a0a-4186-b0e7-49efbcbe5ffc",
    "Question": "食べる",
    "Meaning": "to eat"
  }
}
```

A snapshot is stored as the name its class is stored by, and any other value as its type id, so renaming a class changes
nothing. `WrittenAs` is its type's name when it was written, for whoever reads the file.
