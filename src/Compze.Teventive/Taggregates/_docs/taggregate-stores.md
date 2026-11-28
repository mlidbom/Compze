# Taggregate stores

A [taggregate store](~/docs/concepts.md#taggregate-store) keeps taggregates between the units of work that change them.
A *unit of work* is a scope of the container paired with a `System.Transactions` transaction, begun together and
completed together, so that everything it changes commits, or rolls back, as one: see
[Tessaging in one process](~/Compze/Tessaging/_docs/in-one-process.md#publishing-tevents).

Compze has two taggregate stores:

- **The tevent store** keeps every tevent a taggregate has published, the taggregate's *history*, in a SQL database. It
  builds the taggregate by applying its history again.
- **The memory image state store** holds every taggregate in memory for the life of the container: a *memory image*. It
  keeps a *snapshot* of each taggregate's state in its *storage*, JSON files or a database's tables, or in no storage at
  all, and restores every taggregate from its snapshot when it loads.

Code reads and changes taggregates the same way whichever store keeps them: through `ITaggregateStoreReader` and
`ITaggregateStoreUpdater`, of Compze.Teventive. This page makes the `User` of [Taggregates](taggregates.md) a taggregate
that either store can keep, composes each store, and then uses them.

## Choosing a store

- **The tevent store keeps what happened, not only what is.** `ITeventStoreReader` reads a taggregate's history, and the
  taggregate as it was at any version. It keeps no taggregate between reads: each read applies the taggregate's whole
  history to a new instance, reading from the database the tevents that its cache of histories doesn't hold yet. So a
  read costs in proportion to the length of the history.
- **The memory image state store reads from memory.** A read is a lookup, which gives every reader the one instance the
  store holds, with no copy. It needs memory for its whole data set: it loads every taggregate at its first use, and
  holds them all until the container is disposed.
- **One memory image at a time uses a memory image state store's storage.** A second, in another process or in another
  container of the same process, is refused at its first load.
- **JSON files** suit taggregates that people read, or that version control keeps: a file for each taggregate, holding
  its snapshot.
- **A database's tables** suit a unit of work that also writes other data to the database, such as an exactly-once
  [endpoint](~/Compze/Tessaging/_docs/endpoints.md)'s inbox and outbox: the rows commit in the same database transaction. A unit of work that writes the JSON
  files can't also hold a database connection, as [below](#composing-the-memory-image-state-store) says.
- **A container can hold both stores,** each keeping taggregate classes of its own.

## A taggregate both stores can keep

Each store asks something of the taggregate classes it keeps, and this page's `User` has what both ask. Its tevents are
those of [Taggregates](taggregates.md), except that their root interface inherits `ITaggregateTeventWithIdentity`, not
`ITaggregateTevent`, and their classes derive from `TaggregateTeventWithIdentity`:

[!code-csharp[](taggregate-stores.cs#tevents)]

[!code-csharp[](taggregate-stores.cs#tevent-classes)]

The user itself adds a factory of empty users, and its snapshot:

[!code-csharp[](taggregate-stores.cs#user)]

What the tevent store asks:

- **Tevents with an identity of their own.** It keeps each tevent by its `Id`, which `ITaggregateTeventWithIdentity`
  declares, and which `TaggregateTeventWithIdentity` gives each tevent as it is created. A class whose tevents don't have
  one can't be declared for the tevent store: it doesn't compile.
- **A parameterless constructor, public or not.** It builds each instance through it, and then applies the history.
- **Mapped types,** as the next section shows.

What the memory image state store asks:

- **`ISnapshotable<User, UserSnapshot>`.** `TakeSnapshot` gives the user's whole state, as a `UserSnapshot`, a type of the
  user's own choosing. `RestoreFrom` gives that state to a new, empty instance, its id first, through the protected
  `RestoreIdentity`. Restoring applies no tevents.
- **The whole state in the snapshot.** The store copies a taggregate through its snapshot each time a unit of work gets
  it for update, so what the snapshot misses is lost at the next change.
- **A function that builds an empty instance,** declared where the store is composed: `User.Empty`.
- **A snapshot that JSON can hold,** when the store keeps it in files or tables. It is serialized with
  `System.Text.Json`, with options of the consumer's own.

## Composing the tevent store

[!code-csharp[](taggregate-stores.cs#composing-the-tevent-store)]

- **The domain database** holds the histories: here a SQLite database named `Users`, beside the tevent store's SQL layer
  for SQLite, `SqliteTeventStoreSqlLayer()`. Compze.Teventive.TeventStore.MicrosoftSql, .PostgreSql and .MySql have the
  layers for the other databases. [Endpoints](~/Compze/Tessaging/_docs/endpoints.md#the-environment) says more of the
  domain database.
- **The type-id interner** stores each type identity once, and the rows refer to it by a number. On SQLite it has a
  database of its own: `SqliteTypeIdInterner(new SqliteDomainDatabase("Users"))` names it `Users.TypeIdInterner`.
- **Databases are reached by name,** through the connection strings that the container's
  `IConfigurationParameterProvider` gives. `SqliteFilesIn` gives each name a file of its own in a data directory:

[!code-csharp[](taggregate-stores.cs#sqlite-files)]

- **`NewtonsoftTeventStoreSerializer()`** serializes the tevents the store writes.
- **Its types are mapped.** The store keeps each tevent's type by an identity that survives renaming and moving the type,
  as [Endpoints](~/Compze/Tessaging/_docs/endpoints.md#type-identities) explains for tessages.
  `RequireMappedTypesFromAssemblyContaining<User>()` declares that the types of the user's assembly are mapped, and the
  assembly maps them, in the class it declares with `[assembly: AssemblyTypeMapper(typeof(UserTypeMappings))]`:

[!code-csharp[](taggregate-stores.cs#type-mappings)]

  The mapped types are the taggregate's class, every interface and class of its tevent hierarchy, and the class of its
  wrapper tevent, as an open generic type. A store that keeps a class with a type unmapped fails at its first use,
  naming the type.
- **`TeventStore` declares the classes the store keeps:** `store => store.Taggregate<User>()`.
- **The LocalTessagingEngine** delivers the users' tevents to the handlers `UserHandlers.Declare` declares: see
  [Where the tevents go](#where-the-tevents-go).

A user's `Version`, in the tevent store, counts the tevents of its history.

## Composing the memory image state store

Kept in JSON files:

[!code-csharp[](taggregate-stores.cs#composing-the-memory-image-state-store)]

- **`Taggregate(User.Empty)`** declares a class the store keeps, by the function that builds empty instances of it.
- **`StoredInJsonFiles`** keeps a file for each taggregate, in a folder of its class's own, which
  `files => files.FolderOf<User>("users")` declares: a user's file is
  `users/<the first two hex digits of its id>/<its id>.json`. It holds the snapshot as the options write it:

  ```json
  {
    "Id": "153b0d41-7581-467f-9914-4f502bc6acee",
    "Email": "ada@example.com"
  }
  ```

  A unit of work's files are written all or none. The store keeps its own files, its lock and its journals, in
  `.state-store` under the folder. Where version control keeps the store's files, it ignores `.state-store`.
- **`LoadFromStorage()`** loads every taggregate. Called at the application's start, it chooses when the store loads,
  and on which thread: otherwise the store loads at its first use, on that use's thread.

Kept in the domain database's tables instead, a row for each taggregate holds its class, by the name declared for it,
and its snapshot:

[!code-csharp[](taggregate-stores.cs#stored-in-tables)]

`SqliteMemoryImageStateStoreSqlLayer()` is the store's SQL for SQLite. Compze.Teventive.MemoryImageStateStore.MicrosoftSql,
.PostgreSql and .MySql have the others. The rows are written in the unit of work's database transaction, so they commit
with whatever else the unit of work writes to the database. Declared with no storage, with only `Taggregate(...)`, the
store keeps its taggregates in memory only.

The limits it has:

- **One memory image at a time.** Its first load takes the storage's lock, and holds it until the container is disposed.
  A second memory image's first load throws a `TimeoutException` that names the holder.
  `WaitingForAnotherMemoryImageToReleaseTheStorage(...)` has it wait for the holder instead, for a hand-over between
  processes.
- **Files and a database don't commit as one.** A unit of work that writes the store's files and holds a database
  connection, such as the tevent store's, is refused, and rolls back: a crash between the two commits would lose the
  files' change. Where that loss is acceptable, `files.AcceptingNonAtomicCommitsWithADatabase()` declares it.
- **A commit that fails after its journal is written stops the process,** with `Environment.FailFast`, and the next start
  finishes the commit from the journal. The files are written, not flushed to the disk: a commit outlives the process,
  not the machine losing its power.
- **A user's `Version` counts its changes since the store loaded it.** Each load restores it at version 1.

Compze.Teventive.MemoryImageStateStore.MemoryPack adds a cache that a store kept in files starts from, so that a start
reads only the files changed since: `files => files.StartingFromAMemoryPackCache().FolderOf<User>("users")`.

## Units of work

A unit of work changes taggregates through an `ITaggregateStoreUpdater`, which it resolves from the
`IUnitOfWorkResolver` that `ExecuteUnitOfWork` gives it. Adding a user:

[!code-csharp[](taggregate-stores.cs#adding)]

Changing it:

[!code-csharp[](taggregate-stores.cs#getting-for-update)]

- **`Add`** adds a new taggregate to the store that keeps its class, when the unit of work commits.
- **`GetForUpdate<User>(userId)`** gives the unit of work its own instance of the user, which it may change. No other
  unit of work sees the changes before this one commits, and another that gets the same user for update waits until this
  one completes. It throws an `ArgumentOutOfRangeException` if no store holds the user.
- **`TryGetForUpdate`** returns false instead. The unit of work holds the taggregate's lock either way, so that no other
  unit of work can add it before this one completes.
- **Each store keeps the unit of work's instance apart in its own way.** The memory image state store copies the
  taggregate through its snapshot, and locks it until the unit of work completes: another unit of work waits for the
  lock at most 30 seconds, then throws a `TimeoutException`. Two units of work that each wait for a lock the other holds
  wait until one of them gives up. When the unit of work commits, its copy is what readers get. The tevent store
  builds the instance from the history, under the database's update lock, and writes each tevent to the database as it
  is published, inside the transaction.
- **A unit of work that throws rolls back,** and the taggregates are as they were.
- **A publish that fails rolls the unit of work back,** even when the code that published catches the exception: an
  applier, a handler or an invariant of the taggregate that throws leaves its state untrustworthy.
- **A taggregate is deleted** by publishing a tevent that implements `ITaggregateDeletedTevent`, from one of its own
  methods. From then on the unit of work no longer finds it, and when the unit of work commits, the taggregate leaves
  its store. The tevent store keeps its history.
- **`ExecuteUnitOfWork`, or `ExecuteUnitOfWorkAsync`, begins the transaction.** `Add`, `GetForUpdate` and
  `TryGetForUpdate` throw outside a transaction, and inside one that something else began, such as a `TransactionScope`
  of the caller's own.

A unit of work that awaits while it holds taggregates, such as an asynchronous handler's, gets them with
`GetForUpdateAsync` and `TryGetForUpdateAsync`, which wait for the taggregate's lock holding no thread:

[!code-csharp[](taggregate-stores.cs#getting-for-update-asynchronously)]

## Reading taggregates

[!code-csharp[](taggregate-stores.cs#reading)]

- **`ITaggregateStoreReader` reads every store.** It is a singleton, and the type argument picks the store: the one that
  keeps that class.
- **Outside a unit of work, it gives the taggregate as last committed,** read only: publishing on it throws an
  `InvalidOperationException`. The memory image state store gives every reader the one instance it holds; the tevent
  store builds a new instance at each read.
- **Inside a unit of work, it gives the unit of work's own instance** of a taggregate the unit of work has got for update
  or added. So a unit of work reads its own changes, and doesn't find a taggregate it has deleted.
- **`Get` throws an `ArgumentOutOfRangeException`** for an id that no store holds; `TryGet` returns false.
- **`ITaggregateStoreBulkReader.ReferencesToAll<User>()`** gives a reference, as below, to every user, in no particular
  order. It is a scan of every user the store holds.

An instance is one version of a taggregate's state, and a commit that changes the taggregate replaces it: an instance
held across units of work goes stale. What code holds across units of work is an `ITaggregateReference<User>`, which
stands for the taggregate for as long as it exists:

[!code-csharp[](taggregate-stores.cs#referencing)]

- **`Current` reads the taggregate as `Get` does:** inside a unit of work that holds it, the unit of work's own instance;
  otherwise the taggregate as last committed. Each read of it is a read of the store.
- **`Reference` reads nothing,** so it makes a reference for any id. `Current` throws an `ArgumentOutOfRangeException`
  while no store holds the taggregate.
- **Two references are equal** when they stand for the same taggregate of the same store, so they can be kept in sets
  and used as keys.

## Where the tevents go

A stored taggregate publishes its tevents to the handlers of the container's LocalTessagingEngine, which
[Tessaging in one process](~/Compze/Tessaging/_docs/in-one-process.md) describes. These are the handlers both stores
were composed with above:

[!code-csharp[](taggregate-stores.cs#handlers)]

- **A tevent reaches the handlers inside the unit of work:** right after the taggregate has applied it, before the method
  that published it returns, on the same thread, in the unit of work's transaction. The handlers participate in the
  change, as [What publishing does](~/Compze/Tessaging/_docs/in-one-process.md#what-publishing-does) explains: what they
  do commits, or rolls back, with it.
- **A new taggregate's tevents reach them as it is added.** `Add` dispatches the tevents the taggregate published before
  it, in the order published.
- **A handler that throws fails the publish,** and the unit of work rolls back.
- **A handler takes what it needs** from the unit of work, such as its `ITaggregateStoreUpdater`, to change other
  taggregates in the same unit of work.
- **[Observers](~/Compze/Tessaging/_docs/observing-tevents.md)** observe the tevents once the unit of work has committed.
- **Loading dispatches nothing.** Restoring a taggregate from its snapshot, or building it from its history, publishes no
  tevent.
- **Whether a tevent also reaches other endpoints is its type's to say,** as for every tevent: see
  [Tessage types](~/Compze/Tessaging/_docs/tessage-types.md).
