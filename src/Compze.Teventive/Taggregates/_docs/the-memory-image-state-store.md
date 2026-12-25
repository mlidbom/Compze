# The memory image state store

The memory image state store is a [taggregate store](taggregate-stores.md) that holds every taggregate in memory for
the life of the container: a *memory image*. It stores a *snapshot* of each taggregate's state in its *storage*, JSON
files, a database's tables or both, or in no storage at all, and restores every taggregate from its snapshot when it loads.
This page composes it for the `User` of [Taggregate stores](taggregate-stores.md).

## What it requires of a taggregate

- **`ISnapshotable<User, UserSnapshot>`.** `TakeSnapshot` gives the user's whole state, as a `UserSnapshot`, a type of the
  user's own choosing. `RestoreFrom` gives that state to a new, empty instance, its id first, through the protected
  `RestoreIdentity`. Restoring applies no tevents.
- **The whole state in the snapshot.** The store copies a taggregate through its snapshot each time a unit of work gets
  it for update, so what the snapshot misses is lost at the next change.
- **A function that builds an empty instance,** declared where the store is composed, passed the container's
  `TaggregateDependencies`: `User.Empty`. The store builds each instance through it, the ones it restores and the ones a
  unit of work creates.
- **A restore that shares no mutable state with another.** A load restores many taggregates at the same time, on several
  threads: the function that builds an empty instance, the constructor and `RestoreFrom` run for different users at once.
  Whatever they share, such as a cache in a static field or in a service, must be thread safe.
- **A snapshot that Compze's serializer can serialize,** when the store persists it in files or tables. A snapshot is a type of
  the user's own, so it is serialized as Compze serializes every type of a consumer's that it stores. A polymorphic value in it is written
  with the `TypeId` the type map gives its type, so that the type can be renamed freely, at the cost of one line mapping
  it. A unit of work that would store a value of a type that isn't mapped fails, naming the type and its assembly. The
  snapshot type itself needs none, and nor does a collection that its interface reads back as a collection of its own
  type: a `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>` behind the BCL's collection interface of the same kind,
  such as `IReadOnlyList<T>`, or the list a collection expression, such as `[]` or `[a, b]`, makes for the list
  interface it is declared as. It is written as it is, and its item types need no mapping. A stored member that the
  snapshot type doesn't have fails the load, naming it. A member removed from the type on purpose is named on it, with
  `[RemovedMembers("Discount")]`, and then skipped.

## Stored in JSON files
[!code-csharp[](taggregate-stores.cs#composing-the-memory-image-state-store)]

- **`StoreInJsonFiles`** declares the classes the store persists in JSON files, in the folder it is given, and their indexes.
- **`Taggregate(User.Empty, folder: "users")`** declares one of them, by the function that builds empty instances of it.
  A class whose instances need services of the container is declared by a registration instead, which takes the
  `TaggregateDependencies` as any other service: `TrackedTransient.For<User>().CreatedBy((TaggregateDependencies
  dependencies, Dictionary dictionary) => new User(dependencies, dictionary))`.
- **Each taggregate has a file,** in a folder of its class's own: a user's file is
  `users/<the first two hex digits of its id>/<its id>.json`. Declared with no folder, `Taggregate(User.Empty)`, the folder is
  named by the GUID `User` is mapped to in the type map, such as `12c90a36-c746-4abc-9073-05cbef8a9cf1`, so that renaming
  or moving the class changes no path. A name of the folder's own suits files that people read by their paths, as in
  version control. The file holds the snapshot as Compze's serializer writes it:

  ```json
  {
    "Id": "153b0d41-7581-467f-9914-4f502bc6acee",
    "Email": "ada@example.com"
  }
  ```

  A unit of work's files are written all or none. The store has its own files, its lock and its journals, in
  `.state-store` under the folder. Where version control tracks the store's files, it ignores `.state-store`.
- **`LoadFromStorage()`** loads every taggregate. Called at the application's start, it chooses when the store loads,
  and on which thread: otherwise the store loads at its first use, on that use's thread.

## Stored in tables
In the domain database's tables, a row for each taggregate holds its class, by the class's type identity, and its
snapshot:

[!code-csharp[](taggregate-stores.cs#stored-in-tables)]

Each class the store persists is mapped to a [type identity](~/docs/tessaging/endpoints.md#type-identities) of
its own, as [the tevent store's tevents are](the-tevent-store.md): `.Map<User>("12c90a36-c746-4abc-9073-05cbef8a9cf1")`.
So the class can be renamed or moved, and its rows are still read. The store declares the class's assembly to the type
map itself, and a store that persists a class with no mapping fails at its first use, naming the class. A store reads only the rows of the classes it persists, and leaves the rows of a class it
no longer persists as they are.

`PgSqlMemoryImageStateStoreSqlLayer()` is the store's SQL for PostgreSQL. Compze.Teventive.MemoryImageStateStore.MicrosoftSql
and .MySql have the others. The rows are written in the unit of work's database transaction, so they commit
with whatever else the unit of work writes to the database.

### Holding the tables for a batch

A change to the rows themselves, such as deleting the rows of a class the store no longer persists, must run while no
memory image holds them. `ITaggregateTables.RunWithTablesLockedAsync` holds the tables with the lock a memory image's first load
takes, and runs the batch on the database session that holds the lock. The container needs only the domain database and
the store's SQL layer, which registers `ITaggregateTables`: no store, and none of the application's taggregates.

[!code-csharp[](taggregate-stores.cs#tables-held-for-a-batch)]

- **It waits for the holder,** at most for the time it is given. A memory image or batch that still holds the tables then
  makes it throw a `TimeoutException` that names that holder, and the batch doesn't run.
- **Meanwhile a memory image's first load waits for the batch,** if it is declared to wait, and is rejected if not. Its
  `TimeoutException` names what the batch holds the tables for, its process and its machine.
- **The batch has the session to itself.** The connection is the driver's own, such as an `NpgsqlConnection`, and takes
  no part in any ambient transaction: the batch begins its own. If the session dies, the lock goes with it, and so do
  the batch's later commands. The session is ended after the batch, also when the batch throws, and the exception
  comes out of the call.
- **It returns what the batch returns,** such as the number of rows deleted above, once the session is ended. A batch
  that returns nothing makes it return a plain `Task`.

## Stored in both

One store can persist some classes in tables and others in files. Here, the users are in the database, and the pages of the
application's help, a taggregate class `HelpPage`, are in files that version control tracks:

[!code-csharp[](taggregate-stores.cs#stored-in-tables-and-files)]

- **Each class is declared where it is persisted,** with its indexes. Declared in both places, a class is rejected.
- **It is still one memory image.** Reading, changing and indexing taggregates is the same whichever storage holds them, and
  [`ConsistentRead`](#reading-taggregates-and-indexes-from-one-committed-state) reads taggregates of both from one committed state.
- **`AllowNonAtomicCommitsWithDatabase()`** lets one unit of work change taggregates of both. The database commits first, and
  the files after it, so a crash between the two loses the files' change. A power loss can lose the files' changes of the last
  moments before it, since they are written, not flushed to the disk. Without the declaration, such a unit of work is rejected,
  and rolls back.
- **`LoadFromStorage()` and `WriteAllToStorage()`** load, or write anew, both storages.
- **Moving a class from one storage to the other moves none of its taggregates.** The store loads each class only from where
  it is declared.

## Held in memory only

`store.HoldInMemoryOnly(memory => memory.Taggregate(User.Empty))` declares a store that persists nothing: its taggregates are
gone once the container is disposed. It suits specifications. A method that declares some of the application's classes on an
`ITaggregateClassesBuilder` works in `HoldInMemoryOnly` as in `StoreInDomainDatabase` and `StoreInJsonFiles`, so that
specifications hold in memory what the application persists.

## Loading on several threads

A load reads, deserializes and restores the taggregates on as many threads as the machine has physical processor cores,
whichever storage holds them. A core's second hardware thread, as with hyperthreading, adds little to that work, and
takes what slack the machine has from everything else running on it. `LoadOnThreads(4)`, declared where the store is
composed, has a load run on at most four threads, and `LoadOnThreads(1)` on the thread that loads alone. A store with its storage
in tables deserializes and restores each row as it arrives, while the rest are still being read.

The indexes are built on the same threads: the key functions run for many taggregates at once, each taggregate's for every
index of its class, and then each index files the taggregates under their keys, many indexes at once. So, like a restore,
a key function shares no mutable state with another: whatever its runs share, such as a cache of its own, must be thread
safe. A key function that only reads its taggregate's state needs nothing more.

## Reading taggregates and indexes from one committed state

A commit can change several taggregates and move them between index keys. To read values that must agree,
use `IMemoryImageStateStore.ConsistentRead`. Here the user's email and the ids filed under it come from the same
committed state, even if a unit of work is changing emails as the query runs.

[!code-csharp[](taggregate-stores.cs#consistent-read)]

Inside a unit of work the callback sees committed state, including for taggregates the unit of work has added, changed
or deleted. After the callback, ordinary reads see the unit of work's own changes again.

Commits and reloads wait to install their changes while the callback runs. Make it short and synchronous.
Read references and materialize queries on the calling thread, then sort, format or send the result after returning.
A committed instance retains its state. Reading a reference again looks up the current instance.

If a callback blocks installation of an irrevocable commit past the lock timeout (normally two minutes),
the process stops with the lock diagnostic. The transaction has already committed. On restart, a store with its storage in files or
tables reloads the committed state from storage. A read or reload that times out waiting for the monitor throws.

So never take, inside the callback, a lock that a unit of work may hold while it commits, such as a lock of the
application's own that its code holds around each unit of work. The commit waits for the callback to return, the
callback waits for the lock the committing thread holds, and the process stops. Such a lock often hides in a class
that wraps the store and locks around every read as well as around its units of work: inside the callback, read the
store directly.

## Its limits

- **Dispose the container asynchronously.** Once the container has created the store, synchronous disposal throws
  `System.InvalidOperationException` before releasing anything. Use `await using` or await
  `IAsyncDisposable.DisposeAsync`. This applies to stores with their storage in files or in tables, and to stores in memory alone.
- **One memory image at a time.** Its first load takes each storage's lock, and holds it until the container is disposed.
  A second memory image's first load throws a `TimeoutException` that names the holder.
  `WaitForStorageRelease(...)` has it wait for the holder instead. A batch holding the tables
  blocks memory images the same way.
- **Handing it over between processes.** A store in the container of an exactly-once endpoint that
  [hands over between processes](~/docs/tessaging/endpoints.md#the-lifecycle) goes with its endpoint: the running
  process disposes the container, which releases the store, before it gives up the endpoint. So the new process's first
  load, made in the endpoint's `OnClaimed`, finds the storage free, and needs no wait.
- **Files and a database don't commit as one.** A unit of work that writes the store's files and holds a database
  connection, such as the tevent store's or that of the store's own tables, is rejected, and rolls back: a crash between the two commits would lose the
  files' change. Where that loss is acceptable, `files.AllowNonAtomicCommitsWithDatabase()` declares it.
- **A commit that fails after its journal is written stops the process,** with `Environment.FailFast`, and the next start
  finishes the commit from the journal. The files are written, not flushed to the disk: a commit outlives the process,
  not the machine losing its power.
- **A user's `Version` counts its changes since the store loaded it.** Each load restores it at version 1.

## Starting from a cache

Compze.Teventive.MemoryImageStateStore.MemoryPack adds a cache that a store starts from: the snapshots of an earlier start,
stored with MemoryPack, which a start reads far faster than their JSON. Each class's snapshot type must be one MemoryPack
serializes, such as a `[MemoryPackable]` class. The cache writes an `EntityId` as its GUID. Mark each `EntityId` or
`EntityId?` member with `[MemoryPackAllowSerialize]` so MemoryPack's source generator accepts it.

An `ImmutableValueEqualityList<T>` member needs no attribute, even when its items are `EntityId`s. The cache writes each
item with MemoryPack's formatter for `T` and preserves the order, duplicates and the distinction between null and empty lists.

Each class's cache is in parts of at most 1,000 snapshots, which a start reads on several threads, and the
store writes it anew whenever a start finds it out of date.

- **Stored in files:** `files => files.UseMemoryPackCache().Taggregate(User.Empty, folder: "users")` stores the cache in the
  store's own folder. A start reads only the files that are new, or whose length or last write time changed since.
- **Stored in tables:** `database => database.UseMemoryPackCache(new DirectoryInfo(cacheFolder)).Taggregate(User.Empty)`
  stores the cache in a folder of the store's own on the application's machine. A start reads each row's id and the hash
  of its snapshot, takes from the cache each snapshot it holds with that hash, and reads only the other rows. The
  database computes the hash whenever a row is written, so a row that changed by any means, such as a restored backup or
  a change by hand, is read, never taken from the cache as it was.
