# Taggregate stores

A [taggregate store](~/docs/concepts.md#taggregate-store) stores taggregates between the units of work that change them.
A *unit of work* is a scope of the container paired with a `System.Transactions` transaction, begun together and
completed together, so that everything it changes commits, or rolls back, as one: see
[Tessaging in one process](~/docs/tessaging/in-one-process.md#publishing-tevents).

Compze has two taggregate stores:

- **[The tevent store](the-tevent-store.md)** stores every tevent a taggregate has published, the taggregate's *history*, in a SQL database. It
  builds the taggregate by applying its history again.
- **[The memory image state store](the-memory-image-state-store.md)** holds every taggregate in memory for the life of the container: a *memory image*. It
  stores a *snapshot* of each taggregate's state in its *storage*, JSON files, a database's tables or both, or in no storage
  at all, and restores every taggregate from its snapshot when it loads.

Code reads and changes taggregates the same way whichever store persists them: through `ITaggregateStoreReader` and
`ITaggregateStoreUpdater`, of Compze.Teventive. This page makes the `User` of [Taggregates](taggregates.md) a taggregate
that either store can persist, and uses it; each store's own page composes it.

## Choosing a store

- **The tevent store persists what happened, not only what is.** `ITeventStoreReader` reads a taggregate's history, and the
  taggregate as it was at any version. It holds no taggregate in memory between reads: each read applies the taggregate's whole
  history to a new instance, reading from the database the tevents that its cache of histories doesn't hold yet. So a
  read costs in proportion to the length of the history.
- **The memory image state store reads from memory.** A read is a lookup, which gives every reader the one instance the
  store holds, with no copy. It needs memory for its whole data set: it loads every taggregate at its first use, and
  holds them all until the container is disposed.
- **One memory image at a time uses a memory image state store's storage.** A second, in another process or in another
  container of the same process, is rejected at its first load.
- **Several processes can share one tevent store's database.** Each read queries the database for the tevents newer than
  its cache holds, so it reads what the other processes wrote. The database holds the update lock, so units of work in
  different processes wait for each other as two in one process do.
- **JSON files** suit taggregates that people read, or that version control tracks: a file for each taggregate, holding
  its snapshot.
- **A database's tables** suit a unit of work that also writes other data to the database, such as an exactly-once
  [endpoint](~/docs/tessaging/endpoints.md)'s inbox and outbox: the rows commit in the same database transaction. A unit of work that writes the JSON
  files can't also hold a database connection, as [its page](the-memory-image-state-store.md#its-limits) says.
- **One memory image state store can use both,** each for taggregate classes of its own: see
  [Stored in both](the-memory-image-state-store.md#stored-in-both).
- **A container can hold both stores,** each persisting taggregate classes of its own.

## A taggregate both stores can persist

Each store requires something of the taggregate classes it persists, and this page's `User` has what both require. Its tevents are
those of [Taggregates](taggregates.md), except that their root interface inherits `ITaggregateTeventWithIdentity`, not
`ITaggregateTevent`, and their classes derive from `TaggregateTeventWithIdentity`:

[!code-csharp[](taggregate-stores.cs#tevents)]

[!code-csharp[](taggregate-stores.cs#tevent-classes)]

The user itself adds its snapshot, and a factory of empty users, for the memory image state store's page:

[!code-csharp[](taggregate-stores.cs#user)]

What each store requires of a taggregate's class is on its own page: [the tevent store](the-tevent-store.md) and [the memory image state store](the-memory-image-state-store.md).

## Composing a store
Each store's page composes it into a container: [the tevent store](the-tevent-store.md) and [the memory image state store](the-memory-image-state-store.md). The rest of this page works the same with either.

## Units of work

A unit of work changes taggregates through an `ITaggregateStoreUpdater`, which it resolves from the
`IUnitOfWorkResolver` that `ExecuteUnitOfWork` gives it. Creating a user:

[!code-csharp[](taggregate-stores.cs#adding)]

Changing it:

[!code-csharp[](taggregate-stores.cs#getting-for-update)]

- **`Create<User>()`** gives the unit of work a new, empty user, built as the store that persists the class is declared to build
  one where it is composed. The unit of work holds it from the start. The tevent that creates it, here `Registered`,
  gives it its id, and the user goes into the store when the unit of work commits. One that publishes nothing goes
  nowhere.
- **`GetForUpdate<User>(userId)`** gives the unit of work its own instance of the user, which it may change. No other
  unit of work sees the changes before this one commits, and another that gets the same user for update waits until this
  one completes. It throws an `ArgumentOutOfRangeException` if no store holds a user with that id.
- **`TryGetForUpdate`** returns false instead. The unit of work holds the taggregate's lock either way, so that no other
  unit of work can add it before this one completes.
- **Each get for update takes an optional `CancellationToken`.** Cancelling it ends a wait for a taggregate another unit
  of work holds, with an `OperationCanceledException`, and rolls the unit of work back, even when the code that called
  catches the exception. Pass the token of the work the unit of work does, such as a handler's, so that stopping the
  work doesn't wait for the taggregate.
- **Each store isolates the unit of work's instance in its own way.** The memory image state store copies the
  taggregate through its snapshot, and locks it until the unit of work completes: another unit of work waits for the
  lock until it is free, or until its own transaction ends, which throws a `TransactionException`. Two units of work
  that each wait for a lock the other holds wait until one of their transactions times out. When the unit of work
  commits, its copy is what readers get. The tevent store
  builds the instance from the history, under the database's update lock, and writes each tevent to the database as it
  is published, inside the transaction.
- **A unit of work that throws rolls back,** and the taggregates are as they were.
- **A publish that fails rolls the unit of work back,** even when the code that published catches the exception: an
  applier, a handler or an invariant of the taggregate that throws leaves its state untrustworthy.
- **A taggregate's tevents are published synchronously,** with Tessaging's `Publish`, as the taggregate raises them,
  exactly-once tevents too. So every handler of them in its process must be synchronous: one that returns a `Task` fails
  the publish, before any handler runs. See [what publishing does](~/docs/tessaging/in-one-process.md#what-publishing-does).
- **A taggregate is deleted** by publishing a tevent that implements `ITaggregateDeletedTevent`, from one of its own
  methods. From then on the unit of work no longer finds it, and when the unit of work commits, the taggregate leaves
  its store. The tevent store retains its history.
- **`ExecuteUnitOfWork`, or `ExecuteUnitOfWorkAsync`, begins the transaction.** `Create`, `GetForUpdate` and
  `TryGetForUpdate` throw outside a transaction, and inside one that something else began, such as a `TransactionScope`
  of the caller's own.

A unit of work that awaits while it holds taggregates, such as an asynchronous handler's, gets them with
`GetForUpdateAsync` and `TryGetForUpdateAsync`, which wait for the taggregate's lock without blocking a thread:

[!code-csharp[](taggregate-stores.cs#getting-for-update-asynchronously)]

### Synchronous database calls on Linux

On Linux, a synchronous call to PostgreSQL, MySQL or SQL Server can occasionally wait for a .NET thread-pool worker
to receive the database's reply. This can happen even on a connection used only synchronously. If every worker is
busy, the caller can wait after the database has finished its work.

If your synchronous workload needs those calls to finish with every worker busy, set
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1` in the application's environment before starting it. This lets
.NET's socket event thread wake the waiting caller directly.

The setting affects every socket in the process. Code that resumes after asynchronous socket I/O can now run on a
socket event thread. Don't run blocking or CPU-intensive work on that thread. It delays other sockets served by the
same thread, and waiting for I/O that needs that thread can deadlock. Measure the effect on your application's
asynchronous traffic before enabling it in production. [Socket inline completions in .NET](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/networking#socket-inline-completions)

## Reading taggregates

[!code-csharp[](taggregate-stores.cs#reading)]

- **`ITaggregateStoreReader` reads every store.** It is a singleton, and the type argument picks the store: the one that
  persists that class.
- **Outside a unit of work, it gives the taggregate as last committed,** read only: publishing on it throws an
  `InvalidOperationException`. The memory image state store gives every reader the one instance it holds; the tevent
  store builds a new instance at each read.
- **Inside a unit of work, it gives the unit of work's own instance** of a taggregate the unit of work has got for update
  or created. So a unit of work reads its own changes, and doesn't find a taggregate it has deleted.
- **`Get` throws an `ArgumentOutOfRangeException`** if no store holds a user with that id; `TryGet` returns false.
- **The class and the id together are the key.** Looked up as a user, the id of a taggregate of another class finds
  nothing, as an id that no store holds does. So it does for every lookup by id: `GetForUpdate`, `TryGetForUpdate` and
  a reference's `Current` too.
- **`ITaggregateStoreBulkReader.GetAllReferences<User>()`** gives a reference, as below, to every user, in no particular
  order. It is a scan of every user the store holds. Given an interface or a base class, it reads every persisted class that
  is one: an `INote` that a vocab and a sentence class implement reads both. The tevent store reads through one only
  when one class alone of those declared for it is one.

An instance is one version of a taggregate's state, and a commit that changes the taggregate replaces it: an instance
held across units of work goes stale, though it still [equals](taggregates.md#equality) the one that replaced it. What code
holds across units of work is an `ITaggregateReference<User>`, which stands for the taggregate for as long as it exists:

[!code-csharp[](taggregate-stores.cs#referencing)]

- **`Current` reads the taggregate as `Get` does:** inside a unit of work that holds it, the unit of work's own instance;
  otherwise the taggregate as last committed. Each read of it is a read of the store.
- **`Reference` reads nothing,** so it makes a reference for any id. `Current` throws an `ArgumentOutOfRangeException`
  while no store holds a user with that id.
- **Two references are equal** when they stand for the same taggregate of the same store, so they can be stored in sets
  and used as keys.

## Where the tevents go

A stored taggregate publishes its tevents to the handlers of the container's LocalTessagingEngine, which
[Tessaging in one process](~/docs/tessaging/in-one-process.md) describes. These are the handlers both stores
were composed with above:

[!code-csharp[](taggregate-stores.cs#handlers)]

- **A tevent reaches the handlers inside the unit of work:** right after the taggregate has applied it, before the method
  that published it returns, on the same thread, in the unit of work's transaction. The handlers participate in the
  change, as [What publishing does](~/docs/tessaging/in-one-process.md#what-publishing-does) explains: what they
  do commits, or rolls back, with it.
- **A handler that throws fails the publish,** and the unit of work rolls back.
- **A handler takes what it needs** from the unit of work, such as its `ITaggregateStoreUpdater`, to change other
  taggregates in the same unit of work.
- **[Observers](~/docs/tessaging/observing-tevents.md)** observe the tevents once the unit of work has committed.
- **Loading dispatches nothing.** Restoring a taggregate from its snapshot, or building it from its history, publishes no
  tevent.
- **Whether a tevent also reaches other endpoints is its type's to say,** as for every tevent: see
  [Tessage types](~/docs/tessaging/tessage-types.md).
