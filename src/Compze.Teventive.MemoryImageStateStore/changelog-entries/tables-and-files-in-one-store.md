- **One store can persist some taggregate classes in the domain database and others in JSON files.** It is still one memory
  image: `IMemoryImageStateStore.ConsistentRead` reads every class from one committed state, and reading, changing and indexing
  taggregates is the same whichever storage holds them.
  - **A unit of work that changes classes of both is rejected,** and rolls back, unless the files declare
    `AllowNonAtomicCommitsWithDatabase()`. The database then commits first, and the files after it, so a crash between the two
    loses the files' change. A power loss can lose the files' changes of the last moments before it.
  - [Stored in both](https://compze.net/Compze/Teventive/Taggregates/_docs/the-memory-image-state-store.html#stored-in-both) has an example.
- **Breaking: each class is declared where it is persisted.** What is stored is unchanged, and so is the code that reads and
  changes taggregates. Code that composes a store no longer compiles, and changes like this:

  ```csharp
  // Before
  registrar.MemoryImageStateStore(store => store
     .Taggregate(dependencies => new Vocab(dependencies))
     .Index<Vocab, string>(vocab => [vocab.Question])
     .StoreInDomainDatabase(rows => rows.UseMemoryPackCache(cacheFolder)));

  registrar.MemoryImageStateStore(store => store
     .Taggregate(dependencies => new Vocab(dependencies))
     .StoreInJsonFiles(folder, files => files.UseFolder<Vocab>("vocab")));

  // Now
  registrar.MemoryImageStateStore(store => store
     .StoreInDomainDatabase(database => database
        .UseMemoryPackCache(cacheFolder)
        .Taggregate(dependencies => new Vocab(dependencies))
        .Index<Vocab, string>(vocab => [vocab.Question])));

  registrar.MemoryImageStateStore(store => store
     .StoreInJsonFiles(folder, files => files
        .Taggregate(dependencies => new Vocab(dependencies), folder: "vocab")));
  ```

  - **`MemoryImageStateStoreBuilder.Taggregate` and `Index` are gone.** `TaggregateRowsBuilder` and `TaggregateFilesBuilder` have
    them, and share the new interface `ITaggregateClassesBuilder`. A method that declares some of an application's classes, such
    as `static MemoryImageStateStoreBuilder RegisterVocabs(this MemoryImageStateStoreBuilder store)`, takes and returns
    `ITaggregateClassesBuilder` instead, and then works for every storage, and in memory only.
  - **`TaggregateFilesBuilder.UseFolder<Vocab>("vocab")` is gone.** The folder is an argument of `Taggregate`. Without it, the
    folder is named by the class's GUID, as with `UseFolder<Vocab>()`.
  - **A store that persists nothing says so,** with the new `HoldInMemoryOnly`:
    `store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies => new Vocab(dependencies)))`. A store that declares no
    storage held its taggregates in memory only. Now it is rejected where it is composed.
  - **An index is declared beside a class it files.** One declared in a storage that persists no such class is rejected.
