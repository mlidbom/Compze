using Compze.Abstractions;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>A memory image state store, a memory image of taggregates: every one held in memory for the container's life, rebuilt at its<br/>
/// start from a snapshot of each, which its storages hold. This is what the store does as a whole, beyond reading and changing its<br/>
/// taggregates through <see cref="ITaggregateStoreReader"/>, <see cref="ITaggregateStoreBulkReader"/> and <see cref="ITaggregateStoreUpdater"/>.<br/>
/// Resolved from the container that composes the store.</summary>
///<remarks>The store loads every taggregate at its first use, on whatever thread that is, and inside that use's transaction, if any.<br/>
/// <see cref="LoadFromStorage"/> called at the application's start is how a consumer chooses when, and on which thread: see<br/>
/// <see cref="MemoryImageStateStoreRegistrar.MemoryImageStateStore"/>.</remarks>
///<remarks>One memory image at a time uses a store's storages. The first load takes each storage's lock, and the store holds it until the<br/>
/// container disposes it: a second memory image's first load, in another process or another container, fails with a<br/>
/// <see cref="TimeoutException"/> naming the holder, unless it is declared to wait<br/>
/// (<see cref="MemoryImageStateStoreBuilder.WaitForStorageRelease"/>). A first load that fails loads nothing, and the next use retries it.<br/>
/// The store holds the lock of any storage that load took it of, such as of the tables when the files were held by another.</remarks>
///<remarks>Dispose the container with <see cref="IAsyncDisposable.DisposeAsync"/>. Once it has created the store, synchronous<br/>
/// disposal throws <see cref="InvalidOperationException"/> before releasing anything.</remarks>
///<remarks>Disposing the container rejects every use of the store from then on, and releases each storage's lock only once no write of the<br/>
/// store can still land in the storage, so that a host may dispose its container while work still runs. A unit of work that has prepared<br/>
/// its write as disposing begins commits or rolls back first, and disposing waits for it. One that hasn't fails at its next use of the<br/>
/// store, or as it commits, and rolls back. Disposing waits at most a minute for each storage's loads and writes under way to end: should one still be<br/>
/// under way then, it throws, and the store keeps holding the storage until the process ends.</remarks>
public interface IMemoryImageStateStore
{
   ///<summary>Reads taggregates and indexes from one committed state of this memory image. Even inside a unit of work,
   /// <paramref name="read"/> sees the committed instances and index entries, including for taggregates the unit of work has changed.</summary>
   ///<remarks>Use the usual <see cref="ITaggregateStoreReader"/>, <see cref="ITaggregateStoreBulkReader"/>,
   /// <see cref="ITaggregateReference{TTaggregate}"/> and <see cref="ITaggregateIndex{TTaggregate,TKey}"/> on the calling thread.
   /// Resolve references and materialize queries inside <paramref name="read"/>. A committed instance retains the state it had there,
   /// while reading a reference again looks up the current state.<br/>
   /// Commits and reloads wait to install their changes until the callback returns. Make it short: copy what the result needs,
   /// then build the result afterwards. Only read in the callback. A callback declared to return a task or value task is rejected before it runs.</remarks>
   ///<remarks>If a callback prevents installation of an irrevocable commit for <see cref="LockTimeout.Default"/>, the process stops
   /// with the lock's diagnostic: the transaction has committed and the memory image can no longer safely serve reads.
   /// An ordinary read that times out waiting for the lock throws.</remarks>
   ///<remarks><b>Never take, inside the callback, a lock that a unit of work may hold while it commits,</b> such as a lock of the<br/>
   /// application's own that its code holds around each of its units of work. A commit that has committed in its transaction waits for<br/>
   /// the read to end before it installs its changes, while the read waits for the lock that the committing thread holds: neither can<br/>
   /// go on, and after <see cref="LockTimeout.Default"/> the process stops, as above.<br/>
   /// Such a lock is easy to miss, as it often hides behind what looks like a plain read: a class that wraps the store's taggregates,<br/>
   /// and takes its lock for every read as well as for each of its units of work, deadlocks so when read inside the callback.<br/>
   /// Inside the callback, read the store directly.</remarks>
   TResult ConsistentRead<TResult>(Func<TResult> read);

   ///<summary>Loads every taggregate from the storages, and replaces the committed taggregates with what it loaded: the store's first<br/>
   /// load, when nothing has used the store yet, and otherwise a load again, as when a program other than this one has changed what a<br/>
   /// storage holds. Dispatches no tevent.<br/>
   /// With <paramref name="beforeLoad"/>, runs it first, once the open units of work have completed, while new ones wait:<br/>
   /// such as a fast-forward of the checkout that holds the consumer's files, which no unit of work may write a taggregate over.</summary>
   ///<remarks>Waits for the units of work open in the store to complete, and blocks new ones from starting until it is done. Every<br/>
   /// <see cref="ITaggregateReference{TTaggregate}"/> stays valid, and gives the reloaded state; the indexes file the reloaded state.<br/>
   /// During an ordinary reload, readers don't wait: they read what was committed until the load replaces it.<br/>
   /// Throws for a store composed with <see cref="MemoryImageStateStoreBuilder.HoldInMemoryOnly"/>, which has no storage.</remarks>
   ///<remarks>A reload has no transaction of its own to bound its wait. It waits at most 30 seconds for open units of work, another<br/>
   /// reload or a <see cref="WriteAllToStorage"/> to finish, then throws before changing anything. New units of work may enter while<br/>
   /// it waits for open units of work, so overlapping units of work can prevent it from starting.<br/>
   /// A unit of work that begins during a reload waits until the reload finishes or its own transaction ends. During the store's<br/>
   /// first load, a unit of work waits as every use of the store waits for that load, for at most <see cref="LockTimeout.Default"/>.</remarks>
   ///<remarks>A taggregate stored in tables counts as changed when the state its row holds isn't the state the store held, as the<br/>
   /// store's serializer writes state, so snapshot types need no equality: the row's text is compared with what<br/>
   /// the store would write for the taggregate it held, and where the text differs, the snapshot loaded from it is serialized too. So a<br/>
   /// reload costs one or two serializations for each such taggregate the store held. It reads the rows in a transaction of its own, waiting for outstanding writes.</remarks>
   ///<remarks>A taggregate stored in files counts as changed when the state its file holds now isn't the state the store held, as the store's<br/>
   /// serializer writes state, so snapshot types need no equality. A file unchanged since the store last read<br/>
   /// or wrote it, by its length and last write time, holds what the store holds, and is compared with nothing. A changed file is<br/>
   /// compared with what the store would write for the taggregate it held, and where the text differs, the snapshot loaded from it is<br/>
   /// serialized too: the same text is the same state, written otherwise, such as indented differently. So a reload costs nothing for<br/>
   /// an unchanged file, and one or two serializations for a changed one.<br/>
   /// It trusts a file's length and last write time, as a load cache does: a program that rewrites a file with another state of the<br/>
   /// same length and gives it back its last write time isn't seen. And it compares what the serializer writes: where equal states can<br/>
   /// serialize differently, such as a <see cref="HashSet{T}"/> whose order depends on the order its items were added in, a taggregate<br/>
   /// may be reported changed whose state is the same, never the other way round.</remarks>
   ///<remarks>A load gives each taggregate the <see cref="ITaggregate.Version"/> its storage holds. So after another program has set a<br/>
   /// storage back to an earlier state, such as by checking out an older commit, a taggregate can have a lower version than before the load.<br/>
   /// A taggregate whose version alone differs from the one the store held counts as changed too.</remarks>
   ///<remarks>If <paramref name="beforeLoad"/> throws, nothing is reloaded, and the exception comes out of this call.</remarks>
   ///<returns>Which taggregates the storages held that the store didn't, which they held with another state or version, and which they no longer hold.</returns>
   StorageChanges LoadFromStorage(Action? beforeLoad = null);

   ///<summary>Writes every taggregate's row or file anew, as the store's serializer writes its snapshot now, whether it changed or not: after a<br/>
   /// change to the snapshot types or to the serializer, so that the storages don't stay a mix of the old form and the new until each<br/>
   /// taggregate next changes. Each storage is written as one commit of its own, the tables first.</summary>
   ///<remarks>The tables: one database transaction, which writes every row. A failure rolls it all back, and comes out of this call.</remarks>
   ///<remarks>The files: one commit, through the journal, as a unit of work's: every file is written under a temporary name, then the journal,<br/>
   /// then the renames. A failure before the journal is written, such as a snapshot that can't be serialized, writes nothing, and comes<br/>
   /// out of this call. A failure after it stops the process (<see cref="Environment.FailFast(string)"/>), as a commit's does: the next<br/>
   /// start finishes it from the journal.<br/>
   /// Waits for the units of work open in the store to complete, and blocks new ones from starting until it is done, as<br/>
   /// <see cref="LoadFromStorage"/> does. The rewrite has the same 30-second wait to start, and a unit of work that begins during<br/>
   /// the rewrite waits until it finishes or the waiting transaction ends.</remarks>
   ///<remarks>Changes no taggregate, nor any version, and dispatches no tevent: a reload afterwards reports nothing changed. Every file has<br/>
   /// then changed, so the next start reads every file, and writes a load cache anew.<br/>
   /// Throws for a store composed with <see cref="MemoryImageStateStoreBuilder.HoldInMemoryOnly"/>, and inside a unit of work that has changed the store's taggregates.</remarks>
   void WriteAllToStorage();
}

///<summary>How what the store's storages, its tables and its files, held differed from what the memory image state store held, as <see cref="IMemoryImageStateStore.LoadFromStorage"/> found it.</summary>
public sealed class StorageChanges
{
   internal StorageChanges(IReadOnlyCollection<EntityId> added, IReadOnlyCollection<EntityId> changed, IReadOnlyCollection<EntityId> removed)
   {
      Added = added;
      Changed = changed;
      Removed = removed;
   }

   ///<summary>The taggregates the storages held that the store didn't, in no particular order.</summary>
   public IReadOnlyCollection<EntityId> Added { get; }

   ///<summary>The taggregates the storages held with another state or version than the store did: see <see cref="IMemoryImageStateStore.LoadFromStorage"/>.<br/>
   /// In no particular order.</summary>
   public IReadOnlyCollection<EntityId> Changed { get; }

   ///<summary>The taggregates the store held that the storages no longer did, in no particular order.</summary>
   public IReadOnlyCollection<EntityId> Removed { get; }
}
