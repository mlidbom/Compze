using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>Compze's storage of a memory image state store in tables of the domain database: a row for each taggregate, holding its class's<br/>
/// declared name and its snapshot as Compze's serializer of snapshots writes it. See the tables' design,<br/>
/// the-memory-image-state-store-in-tables.md in Compze's dev_docs.</summary>
///<remarks>Composed with <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>. The SQL is the domain database's<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer"/>, which a package of its own registers, such as Compze.Teventive.MemoryImageStateStore.PostgreSql's.</remarks>
///<remarks>One memory image at a time uses a database's tables: the first load takes the domain database's process lock<br/>
/// <see cref="TheTablesLockName"/>, and the storage holds it until disposed, with a <see cref="StorageLock"/>. Should the database session<br/>
/// holding it die, another memory image may take the tables. Its first load waits for this one's admitted writes. From handover onward<br/>
/// this one's generation is stale and the database refuses its writes, even before its keepalive reports the session lost.</remarks>
sealed class TaggregateTableStorage : ITaggregateStorage
{
   ///<summary>The name of the domain database's process lock that the memory image using its tables holds: one for the database, whichever<br/>
   /// taggregate classes the store keeps.</summary>
   const string TheTablesLockName = "Compze.Teventive.MemoryImageStateStore";

   const string WhereItIsKept = "the domain database's tables";

   readonly IMemoryImageStateStoreSqlLayer _sqlLayer;
   readonly SnapshotJson _snapshotJson;
   readonly TaggregateClassNames _classNames;
   readonly WaitTimeout _waitForTheTables;
   readonly LoadingThreads _loadingThreads;
   readonly LoadCacheOfTheRows? _loadCache;
   readonly StorageLock _theTablesLock;

   long _ownershipGeneration;

   //Set on the lock's keepalive task when the session holding it dies.
   volatile Exception? _theTablesLockWasLostBecause;

   ///<summary>The storage in the tables <paramref name="sqlLayer"/> reads and writes, whose first load waits at most <paramref name="waitForTheTables"/><br/>
   /// for another memory image to release them. Each load deserializes and restores on <paramref name="loadingThreads"/>, taking what it can<br/>
   /// from <paramref name="loadCache"/>, if there is one.</summary>
   internal TaggregateTableStorage(IMemoryImageStateStoreSqlLayer sqlLayer, SnapshotJson snapshotJson, TaggregateClassNames classNames, WaitTimeout waitForTheTables, LoadingThreads loadingThreads, LoadCacheOfTheRows? loadCache)
   {
      _sqlLayer = sqlLayer;
      _snapshotJson = snapshotJson;
      _classNames = classNames;
      _waitForTheTables = waitForTheTables;
      _loadingThreads = loadingThreads;
      _loadCache = loadCache;
      _theTablesLock = new StorageLock(WhereItIsKept, take: TakeTheTablesLock);
   }

   ///<summary>Takes the tables' lock, at the first load, then loads every row of the declared classes: through the load cache, if there is one,<br/>
   /// else by reading every row. Each row's snapshot is deserialized, and its taggregate restored, on the loading threads as the row arrives,<br/>
   /// while the rest are still being read. Each snapshot read from a row keeps the text it was read from, for a reload to compare with what<br/>
   /// the store would write for the taggregate it held.</summary>
   ///<remarks>The reads are in a read-committed transaction of their own, never the caller's: they lock the table against writes, to wait for<br/>
   /// those still committing, and must hold that lock only for the load. In the caller's unit of work, which a first load may run in, the<br/>
   /// lock would last until that unit of work completed, so every other unit of work's write would wait for it as it prepared, while the<br/>
   /// caller might wait for a taggregate's lock one of them held: a deadlock no database can see. Only the reading thread is in the<br/>
   /// transaction: the snapshots are deserialized, and the taggregates restored, outside it.</remarks>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _theTablesLock.WhileLoading<IReadOnlyList<TaggregateSnapshot>>(() =>
   {
      //bug: the read's transaction of its own takes a second connection from the domain database's pool, the pool units of work hold their
      //   transactions' connections from. The first load runs at the store's first use, which may be in a unit of work that holds its
      //   transaction's connection, and a lock other units of work wait for holding theirs, such as a tevent-store taggregate's lock:
      //   with every connection held, the load gets none, and all wait until the pool times out. Those waiting at the loading monitor
      //   may hold theirs too. Found 2026-11-27 while fixing the tevent stores' second connections, the same deadlock: see
      //   Given_a_tevent_store_holding_a_user. No specification reproduces it yet.
      return _loadCache is {} loadCache ? LoadThrough(loadCache) : LoadEveryRow();
   });

   ///<summary>Reads every row, and deserializes and restores each on the loading threads as it arrives.</summary>
   IReadOnlyList<TaggregateSnapshot> LoadEveryRow() =>
      _loadingThreads.EachAsItIsRead<TaggregateRow, TaggregateSnapshot>(eachRow => InATransactionOfItsOwn(() => _sqlLayer.ReadAll(_classNames.Names, eachRow)),
                                                                        LoadingThreads.TaggregatesPerBatch,
                                                                        SnapshotIn);

   ///<summary>Loads every row: lists each row's id and hash, takes the snapshot from <paramref name="loadCache"/> where it holds it with the row's<br/>
   /// hash, and reads the other rows. Then writes the cache of each class anew whose rows the cache no longer holds as they are.</summary>
   IReadOnlyList<TaggregateSnapshot> LoadThrough(LoadCacheOfTheRows loadCache)
   {
      var cached = _classNames.Names.ToDictionary(name => name, name => loadCache.Of(name, _classNames.ClassNamed(name).SnapshotType, _loadingThreads));
      var loaded = _loadingThreads.EachAsItIsRead<Func<LoadedRow>, LoadedRow>(handOver => InATransactionOfItsOwn(() => ListAndRead(cached, handOver)),
                                                                              LoadingThreads.TaggregatesPerBatch,
                                                                              load => load());
      var loadedByClass = loaded.ToLookup(it => it.ClassName);
      foreach(var className in _classNames.Names)
         if(cached[className].ContentAfter([..loadedByClass[className]], it => it.IsFromTheLoadCache, it => it.AsCached) is {} content)
            loadCache.Write(className, content);
      return [..loaded.Select(it => it.Snapshot)];
   }

   ///<summary>Lists every row, then hands over the load of each: from the snapshot <paramref name="cached"/> holds of it, where it holds it with the<br/>
   /// row's hash, and else of the row as it is read. With one query of every row when the cache holds none of them.</summary>
   void ListAndRead(IReadOnlyDictionary<string, CachedSnapshotsOfAClass> cached, Action<Func<LoadedRow>> handOver)
   {
      var listed = _sqlLayer.ListAll(_classNames.Names);
      var toRead = new List<EntityId>();
      foreach(var row in listed)
      {
         if(cached[row.ClassName].SnapshotOf(LoadCacheOfTheRows.KeyOf(row.Id), row.SnapshotHash.AsALoadCacheStamp()) is {} snapshot)
            handOver(() => FromTheLoadCache(row, snapshot));
         else
            toRead.Add(row.Id);
      }

      if(toRead.Count == 0) return;
      if(toRead.Count == listed.Count)
         _sqlLayer.ReadAll(_classNames.Names, row => handOver(() => Read(row)));
      else
         _sqlLayer.ReadRows(toRead, row => handOver(() => Read(row)));
   }

   static void InATransactionOfItsOwn(Action read) => TransactionScopeCe.Execute(read, TransactionScopeOption.RequiresNew);

   ///<summary>Takes the domain database's process lock on the tables, for the first load, waiting at most as long as declared for another<br/>
   /// memory image to release it, or throws that memory image's refusal.</summary>
   IDisposable TakeTheTablesLock() =>
      _sqlLayer.TryTakeTablesLock(TheTablesLockName, StorageHeldByAnotherMemoryImage.PurposeOfTheLock(WhereItIsKept), _waitForTheTables, RecordThatTheTablesLockWasLost, generation => _ownershipGeneration = generation)
   ?? throw StorageHeldByAnotherMemoryImage.Refusal(WhereItIsKept, _sqlLayer.ProcessLockHolder(TheTablesLockName), _waitForTheTables);

   void RecordThatTheTablesLockWasLost(Exception sessionDeath)
   {
      _theTablesLockWasLostBecause = sessionDeath;
      this.Log().Error(sessionDeath, $"The memory image state store kept in {WhereItIsKept} lost its lock on them: the database session holding it died. Another memory image may take them now, so this one commits nothing more.");
   }

   ///<summary>Throws if the database session holding the tables' lock has died, so that another memory image may have taken them since.</summary>
   void AssertTheTablesLockIsNotLost()
   {
      if(_theTablesLockWasLostBecause is {} sessionDeath)
         throw new InvalidOperationException($"The memory image state store kept in {WhereItIsKept} lost its lock on them when the database session holding it died, so another memory image may have taken them since. This memory image commits nothing more: dispose its container, and start the store anew once the database is reachable.", sessionDeath);
   }

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the rows hold state: see<br/>
   /// <see cref="SnapshotJson.HoldTheSameState"/>.</summary>
   public bool HoldTheSameState(TaggregateSnapshot loaded, object heldSnapshot) => _snapshotJson.HoldTheSameState(loaded, heldSnapshot);

   ///<summary>Serializes each of <paramref name="toSave"/>, then writes the rows in the unit of work's transaction, which is preparing: they<br/>
   /// commit, or roll back, with it, as the database's commit is the transaction's decision. So nothing is left to do when the unit of work<br/>
   /// completes.</summary>
   ///<remarks>Safe without a lock on each taggregate in the database: the unit of work holds each taggregate's lock in memory, and the memory<br/>
   /// image holding the tables' lock is the only one that writes them, so no other transaction writes the same rows meanwhile. The write is<br/>
   /// under way until the unit of work has completed, its transaction committing the rows or rolling them back, so the tables' lock is held<br/>
   /// until then.</remarks>
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return NothingToWrite.Instance;
      return _theTablesLock.PreparingAWrite(underWay =>
      {
         AssertTheTablesLockIsNotLost();
         var rows = toSave.Select(RowToSave).ToList();
         Transaction.Current._assert().NotNull();
         _sqlLayer.Write(_ownershipGeneration, rows, toDelete);
         return new WrittenInTheTransaction(underWay);
      });
   }

   ///<summary>Writes every row anew, in a transaction of its own.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything) => _theTablesLock.WhileWriting(() =>
   {
      AssertTheTablesLockIsNotLost();
      var rows = everything.Select(RowToSave).ToList();
      TransactionScopeCe.Execute(() => _sqlLayer.Write(_ownershipGeneration, rows, deleted: []), TransactionScopeOption.RequiresNew);
   });

   TaggregateRowToSave RowToSave(TaggregateSnapshot snapshot) =>
      new(snapshot.Id, _classNames.NameOf(snapshot.TaggregateClass), _snapshotJson.Of(snapshot.TaggregateClass, snapshot.Snapshot));

   ///<summary>The snapshot <paramref name="row"/> holds, and the taggregate restored from it: whatever fails is rethrown naming the row. Called on<br/>
   /// the loading threads.</summary>
   TaggregateSnapshot SnapshotIn(TaggregateRow row)
   {
      var taggregateClass = _classNames.ClassNamed(row.ClassName);
      try
      {
         var snapshot = _snapshotJson.SnapshotIn(row.Snapshot, taggregateClass) ?? throw new InvalidDataException("The row holds null.");
         return new TaggregateSnapshot(taggregateClass.Class, row.Id, snapshot)
                {
                   RestoredTaggregate = taggregateClass.Restore(row.Id, snapshot),
                   TextReadFrom = row.Snapshot
                };
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't load the row of taggregate {row.Id}, a {taggregateClass.Class.Name} by its class name \"{row.ClassName}\": {exception.Message}", exception);
      }
   }

   ///<summary><paramref name="row"/>, as read, with its snapshot and the taggregate restored from it. Called on the loading threads.</summary>
   LoadedRow Read(TaggregateRow row) => new(row.ClassName, row.SnapshotHash, isFromTheLoadCache: false, SnapshotIn(row));

   ///<summary><paramref name="row"/>, as listed, with <paramref name="snapshot"/>, which the load cache holds of it, and the taggregate restored<br/>
   /// from it: whatever fails is rethrown naming the row. Called on the loading threads.</summary>
   LoadedRow FromTheLoadCache(ListedRow row, object snapshot)
   {
      var taggregateClass = _classNames.ClassNamed(row.ClassName);
      try
      {
         return new LoadedRow(row.ClassName,
                              row.SnapshotHash,
                              isFromTheLoadCache: true,
                              new TaggregateSnapshot(taggregateClass.Class, row.Id, snapshot) { RestoredTaggregate = taggregateClass.Restore(row.Id, snapshot) });
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't restore taggregate {row.Id}, a {taggregateClass.Class.Name} by its class name \"{row.ClassName}\", from the snapshot its load cache holds: {exception.Message}", exception);
      }
   }

   ///<summary>A row a load loaded: the snapshot, with the taggregate restored from it, and whether the load cache held it.</summary>
   sealed class LoadedRow
   {
      readonly SnapshotHash _snapshotHash;

      internal LoadedRow(string className, SnapshotHash snapshotHash, bool isFromTheLoadCache, TaggregateSnapshot snapshot)
      {
         ClassName = className;
         _snapshotHash = snapshotHash;
         IsFromTheLoadCache = isFromTheLoadCache;
         Snapshot = snapshot;
      }

      internal string ClassName { get; }

      ///<summary>Whether the load took the snapshot from the load cache, not from the row.</summary>
      internal bool IsFromTheLoadCache { get; }

      internal TaggregateSnapshot Snapshot { get; }

      ///<summary>The snapshot as the load cache is to hold it: by its taggregate's id, stamped with the row's snapshot hash.</summary>
      internal CachedSnapshot AsCached => new(LoadCacheOfTheRows.KeyOf(Snapshot.Id), _snapshotHash.AsALoadCacheStamp(), Snapshot.Snapshot);
   }

   ///<summary>Refuses every load and write from now on, and releases the tables' lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public void Dispose() => _theTablesLock.Dispose();

   ///<summary>A write made in the unit of work's transaction already, which commits or rolls back with it: nothing is left to do but end the<br/>
   /// write under way once the unit of work has completed.</summary>
   sealed class WrittenInTheTransaction : IPreparedWrite
   {
      readonly StorageLock.WriteUnderWay _underWay;

      internal WrittenInTheTransaction(StorageLock.WriteUnderWay underWay) => _underWay = underWay;

      public void InDoubt(TaggregateMemoryImageStateStore store) => store.StopUntilReloaded();

      public void Commit() {}
      public void Discard() {}
      public void Complete() => _underWay.End();
   }
}
