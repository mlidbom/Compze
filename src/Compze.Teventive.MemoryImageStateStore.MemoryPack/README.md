# Compze.Teventive.MemoryImageStateStore.MemoryPack

A [MemoryPack](https://github.com/Cysharp/MemoryPack) cache for [Compze](https://github.com/mlidbom/Compze)'s memory image state store, with its storage in JSON files, in a database's tables or in both, so that a memory image state store starts fast.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

- **`UseMemoryPackCache()`** — declared with a store's files, `files.UseMemoryPackCache().Taggregate(dependencies => new VocabNote(dependencies), folder: "vocab")`, it has the store start from a cache of the snapshots its files held at an earlier start. The store then reads only the files that are new, or whose length or last write time changed since, and drops those that are gone. After a power loss or a system crash while a store was open on the files, or within a minute of its writing a file, which can tear a file and leave its length and last write time unchanged, the store reads every file once instead.
- **`UseMemoryPackCache(folder)`** — declared with a store's rows, `database => database.UseMemoryPackCache(new DirectoryInfo(cacheFolder))`, it has a store with its storage in a database's tables start from a cache in `folder`, a folder of the store's own. A start reads each row's id, its version and the hash of its snapshot, and the snapshots of only the rows that are new, or whose version or hash changed since. The database computes the hash whenever a row is written, so a restored backup or a row changed by hand is read, never taken from the cache as it was.
- **A cache for each class**, written whole after a start that read anything it didn't hold or found something gone: the files' cache in the store's own folder, the rows' in the declared folder, flushed to the disk before it replaces the one before. It is in parts of at most 1,000 snapshots, which the store reads and writes on several threads.
- **A cache of an earlier format is replaced:** the store reads every file or row once, and writes the cache anew.
- **A changed snapshot type is caught:** the cache records a fingerprint of the snapshot type's fields, and a cache written for another shape of the type is not used.

Each class's snapshot type must be one MemoryPack serializes, such as a `[MemoryPackable]` class.

The cache registers formatters for two Compze types.

- **`EntityId`** is written as its GUID. Mark each `EntityId` or `EntityId?` member with `[MemoryPackAllowSerialize]` so MemoryPack's source generator accepts it.
- **`ImmutableValueEqualityList<T>`** preserves the order of its items, including duplicates. A null list stays distinct from an empty one. The list member needs no attribute, even for `ImmutableValueEqualityList<EntityId>`. Each item uses MemoryPack's formatter for `T`.

```csharp
[MemoryPackable]
partial class VocabNoteSnapshot
{
   [MemoryPackAllowSerialize] public EntityId Id { get; init; } = null!;
   [MemoryPackAllowSerialize] public EntityId? SynonymOf { get; init; }
   public string Question { get; init; } = "";
   public ImmutableValueEqualityList<string>? Examples { get; init; }
   public ImmutableValueEqualityList<EntityId> DeckIds { get; init; } = [];
}
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Teventive.MemoryImageStateStore](https://www.nuget.org/packages/Compze.Teventive.MemoryImageStateStore) | The memory image state store, and its JSON files |

## License

Apache-2.0
