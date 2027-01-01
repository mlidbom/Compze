using System.Transactions;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>Compze's storage of a memory image state store in tables of the domain database: a row for each taggregate, holding its class's<br/>
/// TypeId, its version, and its snapshot as Compze's serializer of snapshots writes it. See the tables' design,<br/>
/// the-memory-image-state-store-in-tables.md in Compze's dev_docs.</summary>
///<remarks>Composed with <see cref="MemoryImageStateStoreBuilder.StoreInDomainDatabase"/>. The SQL is the domain database's<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer"/>, which a package of its own registers, such as Compze.Teventive.MemoryImageStateStore.PostgreSql's.</remarks>
///<remarks>One memory image at a time uses a database's tables: the first load takes the domain database's process lock<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TablesLock"/>, and the storage holds it until disposed, with a<br/>
/// <see cref="StorageLock"/>. Should the database session holding it die, another memory image may take the tables. Its first load waits<br/>
/// for this one's admitted writes. From handover onward this one's generation is stale and the database rejects its writes, even before<br/>
/// its keepalive reports the session lost.</remarks>
sealed class TaggregateTableStorage : ITransactionalTaggregateStorage
{
   ///<summary>The storage location in the store's messages.</summary>
   internal const string StorageLocation = "the domain database's tables";

   ///<summary>The storage location in a lock timeout message, in the tables of <paramref name="databaseDescription"/>, as<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer.GetDatabaseDescription"/> names it, such as <c>the tables of the domain database Orders on server DBSERVER1</c>.</summary>
   internal static string GetStorageLocation(string databaseDescription) => $"the tables of the domain database {databaseDescription}";

   readonly IMemoryImageStateStoreSqlLayer _sqlLayer;
   readonly SnapshotJson _snapshotJson;
   readonly TaggregateClassTypeIds _classTypeIds;
   readonly WaitTimeout _tablesLockTimeout;
   readonly LoadingThreads _loadingThreads;
   readonly RowLoadCache? _loadCache;
   readonly StorageLock _tablesLock;

   long _ownershipGeneration;

   //Set on the lock's keepalive task when the session holding it dies.
   volatile Exception? _tablesLockLossCause;

   ///<summary>The storage in the tables <paramref name="sqlLayer"/> reads and writes, whose first load waits at most <paramref name="tablesLockTimeout"/><br/>
   /// for another memory image to release them. Each load deserializes and restores on <paramref name="loadingThreads"/>, taking what it can<br/>
   /// from <paramref name="loadCache"/>, if there is one.</summary>
   internal TaggregateTableStorage(IMemoryImageStateStoreSqlLayer sqlLayer, SnapshotJson snapshotJson, TaggregateClassTypeIds classTypeIds, WaitTimeout tablesLockTimeout, LoadingThreads loadingThreads, RowLoadCache? loadCache)
   {
      _sqlLayer = sqlLayer;
      _snapshotJson = snapshotJson;
      _classTypeIds = classTypeIds;
      _tablesLockTimeout = tablesLockTimeout;
      _loadingThreads = loadingThreads;
      _loadCache = loadCache;
      _tablesLock = new StorageLock(StorageLocation, take: TakeTablesLock);
   }

   ///<summary>Takes the tables' lock, at the first load, then loads every row of the declared classes: through the load cache, if there is one,<br/>
   /// else by reading every row. Each row's snapshot is deserialized, and its taggregate restored, on the loading threads as the row arrives,<br/>
   /// while the rest are still being read. Each snapshot read from a row retains the text it was read from, for a reload to compare with what<br/>
   /// the store would write for the taggregate it held.</summary>
   ///<remarks>The reads are in a read-committed transaction of their own, never the caller's: they lock the table against writes, to wait for<br/>
   /// those still committing, and must hold that lock only for the load. In the caller's unit of work, which a first load may run in, the<br/>
   /// lock would last until that unit of work completed, so every other unit of work's write would wait for it as it prepared, while the<br/>
   /// caller might wait for a taggregate's lock one of them held: a deadlock no database can see. Only the reading thread is in the<br/>
   /// transaction: the snapshots are deserialized, and the taggregates restored, outside it. The transaction's connection is of the SQL<br/>
   /// layer's pool for loads, never of the domain database's pool, whose connections the units of work hold: see<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</remarks>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _tablesLock.RunLoad(() => _loadCache is {} loadCache ? LoadWithCache(loadCache) : LoadAllRows());

   ///<summary>Reads every row, and deserializes and restores each on the loading threads as it arrives.</summary>
   IReadOnlyList<TaggregateSnapshot> LoadAllRows() =>
      _loadingThreads.MapAsRead<TaggregateRow, TaggregateSnapshot>(eachRow => ReadInNewTransaction(() => _sqlLayer.ReadAll(_classTypeIds.All, eachRow)),
                                                                        LoadingThreads.TaggregatesPerBatch,
                                                                        RestoreSnapshot);

   ///<summary>Loads every row: lists each row's id, version and hash, takes the snapshot from <paramref name="loadCache"/> where it holds it<br/>
   /// with the row's version and hash, and reads the other rows. Then writes the cache of each class anew whose rows the cache no longer holds as they are.</summary>
   IReadOnlyList<TaggregateSnapshot> LoadWithCache(RowLoadCache loadCache)
   {
      var cached = _classTypeIds.All.ToDictionary(typeId => typeId, typeId => loadCache.LoadClassSnapshots(typeId, _classTypeIds.GetClass(typeId).SnapshotType, _loadingThreads));
      var loaded = _loadingThreads.MapAsRead<Func<LoadedRow>, LoadedRow>(submitRowLoad => ReadInNewTransaction(() => ListAndRead(cached, submitRowLoad)),
                                                                              LoadingThreads.TaggregatesPerBatch,
                                                                              load => load());
      var loadedByClass = loaded.ToLookup(it => it.TypeId);
      foreach(var typeId in _classTypeIds.All)
         if(cached[typeId].GetUpdatedContent([..loadedByClass[typeId]], it => it.IsFromLoadCache, it => it.CachedSnapshot) is {} content)
            loadCache.Write(typeId, content);
      return [..loaded.Select(it => it.Snapshot)];
   }

   ///<summary>Lists every row, then submits each row for loading: from the snapshot <paramref name="cached"/> holds of it, where it holds it with the<br/>
   /// row's version and hash, and else of the row as it is read. With one query of every row when the cache holds none of them.</summary>
   void ListAndRead(IReadOnlyDictionary<string, CachedClassSnapshots> cached, Action<Func<LoadedRow>> submitRowLoad)
   {
      var listed = _sqlLayer.ListAll(_classTypeIds.All);
      var toRead = new List<EntityId>();
      foreach(var row in listed)
      {
         if(cached[row.TypeId].FindSnapshot(RowLoadCache.GetKey(row.Id), RowLoadCache.GetStamp(row.Version, row.SnapshotHash)) is {} cachedSnapshot)
            submitRowLoad(() => RestoreCachedRow(row, cachedSnapshot.Snapshot));
         else
            toRead.Add(row.Id);
      }

      if(toRead.Count == 0) return;
      if(toRead.Count == listed.Count)
         _sqlLayer.ReadAll(_classTypeIds.All, row => submitRowLoad(() => Read(row)));
      else
         _sqlLayer.ReadRows(toRead, row => submitRowLoad(() => Read(row)));
   }

   static void ReadInNewTransaction(Action read) => TransactionScopeBX.Execute(read, TransactionScopeOption.RequiresNew);

   ///<summary>Takes the domain database's process lock on the tables, for the first load, waiting at most as long as declared for another<br/>
   /// memory image to release it, or throws a timeout exception identifying the database and the holder.</summary>
   IAsyncDisposable TakeTablesLock() =>
      _sqlLayer.TryTakeTablesLock(StorageLockDiagnostics.GetLockPurpose(StorageLocation), _tablesLockTimeout, OnTablesLockLost, generation => _ownershipGeneration = generation)
   ?? throw StorageLockDiagnostics.CreateLockTimeoutException(GetStorageLocation(_sqlLayer.GetDatabaseDescription()), _sqlLayer.FindTablesLockHolder(), _tablesLockTimeout);

   void OnTablesLockLost(Exception sessionDeath)
   {
      _tablesLockLossCause = sessionDeath;
      this.Log().Error(sessionDeath, $"The memory image state store with its storage in {StorageLocation} lost its lock on them: the database session holding it died. Another memory image may take them now, so this one commits nothing more.");
   }

   ///<summary>Throws if the database session holding the tables' lock has died, so that another memory image may have taken them since.</summary>
   void AssertTablesLockHeld()
   {
      if(_tablesLockLossCause is {} sessionDeath)
         throw new InvalidOperationException($"The memory image state store with its storage in {StorageLocation} lost its lock on them when the database session holding it died, so another memory image may have taken them since. This memory image commits nothing more: dispose its container, and start the store anew once the database is reachable.", sessionDeath);
   }

   public IReadOnlySet<Type> TaggregateClasses => _snapshotJson.TaggregateClasses;

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the rows hold state: see<br/>
   /// <see cref="SnapshotJson.HasSameState"/>.</summary>
   public bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot) => _snapshotJson.HasSameState(loaded, heldSnapshot);

   ///<summary>Serializes each of <paramref name="toSave"/>, then writes the rows in the unit of work's transaction, which is preparing: they<br/>
   /// commit, or roll back, with it, as the database's commit is the transaction's decision. So nothing is left to do when the unit of work<br/>
   /// completes.</summary>
   ///<remarks>Safe without a lock on each taggregate in the database: the unit of work holds each taggregate's lock in memory, and the memory<br/>
   /// image holding the tables' lock is the only one that writes them, so no other transaction writes the same rows meanwhile. The write is<br/>
   /// under way until the unit of work has completed, its transaction committing the rows or rolling them back, so the tables' lock is held<br/>
   /// until then.</remarks>
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return EmptyPreparedWrite.Instance;
      return _tablesLock.PrepareWrite(activeWrite =>
      {
         _sqlLayer.Write(_ownershipGeneration, PrepareUnitOfWorkRows(toSave), toDelete);
         return new TransactionalRowWrite(activeWrite);
      });
   }

   public async Task<IPreparedWrite> PrepareAsync(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return EmptyPreparedWrite.Instance;
      return await _tablesLock.PrepareWriteAsync<IPreparedWrite>(async activeWrite =>
      {
         await _sqlLayer.WriteAsync(_ownershipGeneration, PrepareUnitOfWorkRows(toSave), toDelete).caf();
         return new TransactionalRowWrite(activeWrite);
      }).caf();
   }

   ///<summary>The rows of <paramref name="toSave"/>, serialized, for a unit of work to write in its transaction, the ambient one, once it is<br/>
   /// asserted that the tables' lock isn't lost.</summary>
   IReadOnlyList<TaggregateRowToSave> PrepareUnitOfWorkRows(IReadOnlyList<TaggregateSnapshot> toSave)
   {
      AssertTablesLockHeld();
      var rows = toSave.Select(CreateRowToSave).ToList();
      Transaction.Current._assert().NotNull();
      return rows;
   }

   ///<summary>Writes every row anew, in a transaction of its own.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything) => _tablesLock.RunWrite(() =>
   {
      AssertTablesLockHeld();
      var rows = everything.Select(CreateRowToSave).ToList();
      TransactionScopeBX.Execute(() => _sqlLayer.Write(_ownershipGeneration, rows, deleted: []), TransactionScopeOption.RequiresNew);
   });

   TaggregateRowToSave CreateRowToSave(TaggregateSnapshot snapshot) =>
      new(snapshot.Id, _classTypeIds.GetTypeId(snapshot.TaggregateClass), snapshot.Version, _snapshotJson.Serialize(snapshot.TaggregateClass, snapshot.Snapshot));

   ///<summary>The snapshot <paramref name="row"/> holds, and the taggregate restored from it: whatever fails is rethrown naming the row. Called on<br/>
   /// the loading threads.</summary>
   TaggregateSnapshot RestoreSnapshot(TaggregateRow row)
   {
      var taggregateClass = _classTypeIds.GetClass(row.TypeId);
      try
      {
         var snapshot = _snapshotJson.Deserialize(row.Snapshot, taggregateClass) ?? throw new InvalidDataException("The row holds null.");
         return new TaggregateSnapshot(taggregateClass.Class, row.Id, row.Version, snapshot)
                {
                   RestoredTaggregate = taggregateClass.Restore(row.Id, row.Version, snapshot),
                   StoredJson = row.Snapshot
                };
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't load the row of taggregate {row.Id}, a {taggregateClass.Class.Name} by its TypeId \"{row.TypeId}\": {exception.Message}", exception);
      }
   }

   ///<summary><paramref name="row"/>, as read, with its snapshot and the taggregate restored from it. Called on the loading threads.</summary>
   LoadedRow Read(TaggregateRow row) => new(row.TypeId, row.SnapshotHash, isFromLoadCache: false, RestoreSnapshot(row));

   ///<summary><paramref name="row"/>, as listed, with <paramref name="snapshot"/>, which the load cache holds of it, and the taggregate restored<br/>
   /// from it: whatever fails is rethrown naming the row. Called on the loading threads.</summary>
   LoadedRow RestoreCachedRow(ListedRow row, object snapshot)
   {
      var taggregateClass = _classTypeIds.GetClass(row.TypeId);
      try
      {
         return new LoadedRow(row.TypeId,
                              row.SnapshotHash,
                              isFromLoadCache: true,
                              new TaggregateSnapshot(taggregateClass.Class, row.Id, row.Version, snapshot) { RestoredTaggregate = taggregateClass.Restore(row.Id, row.Version, snapshot) });
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't restore taggregate {row.Id}, a {taggregateClass.Class.Name} by its TypeId \"{row.TypeId}\", from the snapshot its load cache holds: {exception.Message}", exception);
      }
   }

   ///<summary>A row a load loaded: the snapshot, with the taggregate restored from it, and whether the load cache held it.</summary>
   sealed class LoadedRow
   {
      readonly SnapshotHash _snapshotHash;

      internal LoadedRow(string typeId, SnapshotHash snapshotHash, bool isFromLoadCache, TaggregateSnapshot snapshot)
      {
         TypeId = typeId;
         _snapshotHash = snapshotHash;
         IsFromLoadCache = isFromLoadCache;
         Snapshot = snapshot;
      }

      ///<summary>The row's class, by its <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>.</summary>
      internal string TypeId { get; }

      ///<summary>Whether the load took the snapshot from the load cache, not from the row.</summary>
      internal bool IsFromLoadCache { get; }

      internal TaggregateSnapshot Snapshot { get; }

      ///<summary>The snapshot as the load cache is to hold it: by its taggregate's id, stamped with the row's version and snapshot hash.</summary>
      internal CachedSnapshot CachedSnapshot => new(RowLoadCache.GetKey(Snapshot.Id), RowLoadCache.GetStamp(Snapshot.Version, _snapshotHash), Snapshot.Version, Snapshot.Snapshot);
   }

   ///<summary>Rejects every load and write from now on, and releases the tables' lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public ValueTask DisposeAsync() => _tablesLock.DisposeAsync();

   ///<summary>A write made in the unit of work's transaction already, which commits or rolls back with it: nothing is left to do but end the<br/>
   /// write under way once the unit of work has completed.</summary>
   sealed class TransactionalRowWrite : IPreparedWrite
   {
      readonly StorageLock.ActiveWrite _activeWrite;

      internal TransactionalRowWrite(StorageLock.ActiveWrite activeWrite) => _activeWrite = activeWrite;

      public void InDoubt(TaggregateMemoryImageStateStore store) => store.MarkCommitInDoubt();

      public void Commit() {}
      public void Discard() {}
      public void Complete() => _activeWrite.End();
   }
}
