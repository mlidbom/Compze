# Compze.Teventive.MemoryImageStateStore.Testing

Serialization samples of the taggregate snapshots that the memory image state store persists, read back by every later build.

[Compze.Serialization.Testing](https://www.nuget.org/packages/Compze.Serialization.Testing) says what the samples are, and
what the check does.

```csharp
ISerializationSamples.FromFolder("SerializationSamples",
                                 types => types.MapTypesFromAssemblyContaining<VocabNote>(),
                                 stores => stores.MemoryImageStateStore())
                     .Snapshot<VocabNote, VocabSnapshot>(AVocabWithEveryMemberSet())
                     .AssertEachReadsBack();
```

- **`MemoryImageStateStore()`** declares the store, whether it persists its snapshots in JSON files or in a database. It persists
  the taggregates that are `ISnapshotable<TSelf, TSnapshot>`, so the check requires a value listed of each such class.
- **`Snapshot<TTaggregate, TSnapshot>(snapshot)`** lists a snapshot whose class is known by its TypeId, which needs the class
  mapped in an assembly declared to the samples.
- **`Snapshot<TTaggregate, TSnapshot>("vocab", snapshot)`** lists one whose class is known by a name that outlives renaming it,
  such as the folder `UseFolder` gives it.

## Installation

```shell
dotnet add package Compze.Teventive.MemoryImageStateStore.Testing
```

## License

Apache-2.0
