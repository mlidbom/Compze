# The memory image state store kept in a database's tables

**Status: built by state-store-in-tables, 2026-11-24, for several memory images sharing the tables, and merged to main that
day (f1d3af771). Since 2026-11-26 one memory image at a time uses them, on Magnus's go to his item 43, built on the branch
`one-memory-image-per-storage`:** the store takes a process lock of the domain database at its first load, and what
existed only for sharing is gone. What that was, and why it went, is in
[Several memory images sharing the tables, 2026-11-24 to 2026-11-26](#several-memory-images-sharing-the-tables-2026-11-24-to-2026-11-26).
The store as a whole is [the-taggregate-store.md](the-taggregate-store.md); this is its storage in tables.

**Magnus, 2026-11-26**, on two processes sharing a store's storage: "It is specifically built to be blazing fast for ONE
process using it." "Trying to make it reliable for multiple processes would make complexity explode." "I figure compze
should forbid it and enforce it and we have to have some sort of handover." "I think it needs to be a database based lock
somehow or it will not prevent another machine from violating this on the other three sql backends."

**Magnus, 2026-11-24:** "We support all from scratch and as always we test using the matrix test attributes." SQL Server,
PostgreSQL, MySQL and SQLite, every specification a `[PCT]`.

## The headline

- **Every taggregate is held in memory,** read with no database round trip, as with the files.
- **A commit is one database transaction** in the domain database, the one an exactly-once endpoint keeps its inbox and
  outbox in: the state and the tessages it sends commit as one.
- **One memory image at a time uses the tables,** whichever process, on whichever machine, it is in: its first load takes
  a process lock of the domain database, and the store holds it until its container is disposed. What it holds in memory
  is what the tables hold, so it reads them only as it loads.

## What a consumer writes

```csharp
//The domain database, and the store's SQL layer for it, beside the document db's and the tevent store's:
registrar.PgSqlDomainDatabase(connectionStringName)
         .PgSqlMemoryImageStateStoreSqlLayer();   //or MsSql..., MySql...MemoryImageStateStoreSqlLayer()

registrar.MemoryImageStateStore(store => store
   .Taggregate(() => new VocabNote())
   .Taggregate(() => new KanjiNote())
   .WaitingForAnotherMemoryImageToReleaseTheStorage(WaitTimeout.Seconds(30))   //for a hand-over, if any
   .StoredInTheDomainDatabase(NoteSerializer.JsonOptions, rows => rows.ClassNamed<VocabNote>("vocab")
                                                                       .ClassNamed<KanjiNote>("kanji")));
```

- **`MemoryImageStateStoreBuilder.StoredInTheDomainDatabase(JsonSerializerOptions, Action<TaggregateRowsBuilder>)`,**
  beside `StoredInJsonFiles`. "The domain database" is Compze's term: the database an endpoint joins, declared with
  `MsSqlDomainDatabase(...)` and its siblings, whose connection every SQL layer the endpoint registers uses.
- **`TaggregateRowsBuilder.ClassNamed<TTaggregate>(string name)`:** each class's name in the rows, as `FolderOf` names a
  class's folder, so that renaming or moving a class leaves its rows readable. Every class the store keeps is named, and no
  two share a name: asserted where the store is composed.
- **`MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage(WaitTimeout atMost)`,** for the files and
  the tables alike: see [One memory image at a time](#one-memory-image-at-a-time-the-tables-lock).
- **`MsSqlMemoryImageStateStoreSqlLayer()`,** `PgSqlMemoryImageStateStoreSqlLayer()` and
  `MySqlMemoryImageStateStoreSqlLayer()`, in `Compze.Teventive.MemoryImageStateStore.MicrosoftSql`, `.PostgreSql` and
  `.MySql`: each contributes its schema and registers the store's SQL layer, internal, on the domain
  database's connection pool, and registers the domain database's process locks.
- **The JSON is the consumer's,** as in the files: a row holds exactly what `JsonSerializer.Serialize(snapshot, options)`
  gives, readable through the database's own tools.

## The tables

| Table | Columns |
|---|---|
| `MemoryImageStateStoreTaggregate` | `Id` (the taggregate's id, primary key), `ClassName` (the declared name), `Snapshot` (the JSON) |
| `DatabaseProcessLockHolder` | the database server's process locks' holders: `LockName` (primary key), `Holder` |

- **A deleted taggregate's row is deleted.**
- **A store reads only the rows of the class names it declares:** the rows of a class it no longer keeps are left as they
  are. Two stores can't use one database, even with classes of their own: the tables' lock is one for the database.
- **Each SQL layer contributes its schema** through its database's schema contribution, created before the database's
  first use, as the document db's and the tevent store's are.

## One memory image at a time: the tables' lock

**The store's first load takes the domain database's process lock `Compze.Teventive.MemoryImageStateStore`, and the
storage holds it until disposed.** The lock is the one an exactly-once endpoint holds, under another name: Compze.Sql.Common's
`IDatabaseProcessLocks`, which each engine's database package provides, moved out of Tessaging for this (2026-11-26).

| Database | The lock | Its holder's record |
|---|---|---|
| SQL Server | `sp_getapplock`, owned by the session, on a connection of its own | the `DatabaseProcessLockHolder` row, written on that session |
| PostgreSQL | `pg_try_advisory_lock`, keyed by a hash of the database's name and the lock's | the same |
| MySQL | `GET_LOCK`, named by such a hash, since its names are server-wide and at most 64 characters | the same |

- **A live holder holds it, never a lease:** the lock lives exactly as long as its session, which the hold keeps open,
  from a driver pool of its own, outside any unit of work, and pings every 30 seconds. So no pause loses a live holder its lock, and a dead holder's
  is free at once.
- **A second memory image is refused at its first load,** in another process, on another machine, or in another container
  of the same process, since no lock is reentrant: a `TimeoutException` saying the tables are used by another memory image,
  held for what, by which process, on which machine, and since when, as the holder recorded itself, and how to declare a
  wait. A first load that fails takes nothing, and the next use tries again.
- **`WaitingForAnotherMemoryImageToReleaseTheStorage(atMost)`** has the first load wait for the holder to release the lock,
  trying every 100 milliseconds, so it isn't fair. For a hand-over, such as the tooling hub's: Compze doesn't tell the
  holder that another waits, the consumer's own hand-over does.
- **Taking the tables advances their ownership generation before the first load.** The session holding the process lock
  advances the generation itself. A delay on the client between taking the lock and advancing the generation cannot
  let a former holder claim the tables back from its successor.
- **Every writing transaction checks the generation and keeps a shared lock until commit or rollback.** SQL Server uses
  a transaction-owned application lock and a current read of the ownership row. MySQL takes an InnoDB shared lock on
  that row. PostgreSQL uses a transaction-scoped shared advisory lock and a sequence whose current value is visible
  even to an older transaction snapshot. Each layer sends the check with the first row write.
- **Handover waits for admitted transactions.** The successor takes the corresponding exclusive lock before advancing
  the generation. Its first load includes every write the former holder committed. The former holder's later writes
  fail, including deletes and `WriteAllToStorage`. Before handover, a write may still commit in the interval between
  session loss and the keepalive detecting it.
- **Disposing releases the lock only once no write can still land** (2026-11-27), for files and tables alike, through the
  storages' shared `StorageLock`: every load, write of everything anew, and unit of work's write is a use of the storage, a
  unit of work's from its preparing until its transaction has completed. Disposing refuses every use that begins after it,
  waits at most a minute for those under way, and only then releases the lock: should one still be under way, it throws, and
  the lock stays held until the process ends. A unit of work under way that hasn't prepared its write fails at its next use of
  the store, or as it prepares, and rolls back. Before this, a store disposed while a unit of work still ran released the lock
  at once, and the unit of work's write landed after the next memory image had taken the storage, over what that one wrote.
  On SQLite only, its connection pool's own disposal refused the write by chance.

## Writing

**A unit of work's rows are written in its transaction, as the store's part of it prepares**, at phase 0, once its tevents
are dispatched: an update or an insert of each changed or added taggregate's row, and a delete of each deleted one's.
They commit, or roll back, with the transaction, whose decision the database's commit is.

- **No lock in the database for a taggregate:** the unit of work holds each taggregate's lock in memory, and the memory
  image holding the tables' lock is the only one that writes them, so no other transaction writes the same row meanwhile.
  At read committed, which Compze's transactions use, two units of work writing different rows wait for nothing of each
  other's.
- **Nothing serializes the commits that write the store,** as the commit counter did: forty units of work adding a sentence
  each from forty threads at once is a specification.

## Memory follows only a committed transaction

**The database commits as the transaction's decision, on all three databases; memory installs the copies afterwards, in the
transaction's second phase, before the units of work's locks are released.**

What .NET's transactions do, verified on .NET 11 with Compze's participants:

- **SQL Server's connection** enlists as the transaction's durable participant and commits in a single phase: the
  decision, after every participant has prepared and before any is told the outcome.
- **Compze's PostgreSQL and MySQL connections** enlist as the durable participant. Compze commits the database
  transaction after all volatile participants have prepared. An error the database returns for the commit means it
  rolled back. Losing the acknowledgement leaves its outcome in doubt.

- **Memory installs in the second phase,** so `OnCommittedSuccessfully` and the tevents' observers, which run at the
  transaction's completion, see the installed copies by construction, on every database.
- **When a commit of rows is in doubt, the affected memory image stops serving its state before the taggregate locks
  are released.** A writer already waiting for a taggregate checks the stop after acquiring its lock. An open unit of
  work that has yet to prepare refuses to write from that image. Once open units of work finish, the next use waits
  for outstanding writes to settle in the database, reads the committed rows and rebuilds the indexes. Failure during
  recovery leaves the store stopped for another attempt. The host can keep serving other stores.
- **The files, `AcceptingNonAtomicCommitsWithADatabase()`,** commit after the database on every database.

## Loading, and writing everything anew

- **The first load takes the tables' lock.** Every load reads the declared classes in a read-committed transaction of
  its own. It waits for outstanding writes even on a fresh start, when nothing in memory records a previous commit in
  doubt. SQL Server takes a shared table lock, MySQL uses a locking read, and PostgreSQL takes a shared table lock
  before the SELECT takes its snapshot. The transaction is never the caller's, so that lock lasts only for the read: held
  until a caller's unit of work completed, it would keep every other unit of work from writing its rows as it prepared.
- **`LoadFromStorage`** reads every row again, and reports a taggregate changed when the state its row holds isn't the state
  the store held, as the store's serializer and the consumer's options write state: the row's text is compared with what
  the store would write for the taggregate it held, and where it differs, the snapshot loaded from it is serialized too, as
  for files (`SnapshotJson.HoldTheSameState`). For what another program changed, such as a restored backup.
- **`WriteAllToStorage`** writes every row anew, as the consumer's options write the snapshot now, in one transaction of its
  own, while no unit of work of the store is open.

## Crash windows

| | What happens |
|---|---|
| A crash before the database commits | The database rolls back; the process's memory dies with it; its next start loads the tables |
| A crash after the database commits, before memory installs | Memory dies with the process; the next start loads the tables, which have the commit |
| The database's commit fails | The transaction aborts: memory installs nothing; the locks are released at completion |
| A process dies holding the tables | The database releases the lock with its session; the next memory image takes them at once |
| The session holding the lock dies under a live holder | The holder is told, logs it, and commits nothing more; another memory image may take the tables |

## Costs and limits

- **No round trip for a read or a get for update;** a commit's round trips are its rows' writes.
- **One store per database,** and one memory image at a time of it.
- **A reload serializes each taggregate the store held,** once or twice.

## Several memory images sharing the tables, 2026-11-24 to 2026-11-26

What was built first, and removed on Magnus's go to his item 43 (2026-11-26), since the store is built to be fast for one
process, and making it reliable for several "would make complexity explode":

- **Each taggregate's lock in the database** at a get for update or an add (`sp_getapplock` owned by the transaction,
  `pg_advisory_xact_lock`, a row of MySQL's `MemoryImageStateStoreTaggregateLock`), and its row read back when another
  memory image had committed it since.
- **A commit counter** (`MemoryImageStateStoreCommitCounter`), taken at the very end of a transaction's prepare by a phase-0
  participant of its own and held until the commit, so that commits committed in the order of their numbers; a
  `CommitNumber` on every row; a deleted taggregate's row kept, with no snapshot, so that others found the deletion by
  number; and each memory image catching up, at a unit of work's first change of the store, with the rows above the last
  number it had seen. Commits that wrote the store committed one at a time.
- **`rows.CatchingUpAsOtherMemoryImagesOnThisMachineCommit()`,** catching up within about 50 ms of another memory image's
  commit on the same machine, woken by an interprocess signal in the user's temporary folder, and
  **`IMemoryImageStateStore.ChangesCommittedByOtherMemoryImages`,** telling what catching up found.
- **What stays from it:** in PostgreSQL each command holds one statement. Npgsql 9 sends the second and later statements of
  a synchronous command, and flushes the whole command, from the thread pool, while the calling thread waits for the
  answer: with every pool thread blocked, the server received nothing, and units of work timed out. Found 2026-11-24 with
  timings, `dotnet-stack` and `pg_stat_activity`. What remains of the kind is
  `dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md`.
- **The MySQL catch-up flake,** in which `Given_two_memory_images_catching_up_as_other_memory_images_on_this_machine_commit`
  timed out in 3 of 8 MySQL CI jobs before main's connection pool fixes, went with the specification and what it specified.
