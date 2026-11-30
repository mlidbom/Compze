using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Migration;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>Compze's storage of a memory image state store in tables of the domain database: a row for each taggregate, holding its class's<br/>
/// declared name and its snapshot as Compze's serializer of snapshots writes it. See the tables' design,<br/>
/// the-memory-image-state-store-in-tables.md in Compze's dev_docs.</summary>
///<remarks>Composed with <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>. The SQL is the domain database's<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer"/>, which a package of its own registers, such as Compze.Teventive.MemoryImageStateStore.Sqlite's.</remarks>
///<remarks>One memory image at a time uses a database's tables: the first load takes the domain database's process lock<br/>
/// <see cref="TheTablesLockName"/>, and the storage holds it until disposed, with a <see cref="StorageLock"/>. Should the database session<br/>
/// holding it die, as when the database becomes unreachable, another memory image may take the tables, so this one commits nothing more.</remarks>
sealed class TaggregateTableStorage : ITaggregateStorage
{
   ///<summary>The name of the domain database's process lock that the memory image using its tables holds: one for the database, whichever<br/>
   /// taggregate classes the store keeps.</summary>
   const string TheTablesLockName = "Compze.Teventive.MemoryImageStateStore";

   const string WhereItIsKept = "the domain database's tables";

   readonly IMemoryImageStateStoreSqlLayer _sqlLayer;
   readonly SnapshotJson _snapshotJson;
   readonly MoveFromAnEarlierSerializer? _move;
   readonly TaggregateClassNames _classNames;
   readonly WaitTimeout _waitForTheTables;
   readonly StorageLock _theTablesLock;

   //Set on the lock's keepalive task when the session holding it dies.
   volatile Exception? _theTablesLockWasLostBecause;

   ///<summary>The storage in the tables <paramref name="sqlLayer"/> reads and writes, whose first load waits at most <paramref name="waitForTheTables"/><br/>
   /// for another memory image to release them.</summary>
   internal TaggregateTableStorage(IMemoryImageStateStoreSqlLayer sqlLayer, MoveFromAnEarlierSerializer? move, SnapshotJson snapshotJson, TaggregateClassNames classNames, WaitTimeout waitForTheTables)
   {
      _sqlLayer = sqlLayer;
      _snapshotJson = snapshotJson;
      _move = move;
      _classNames = classNames;
      _waitForTheTables = waitForTheTables;
      _theTablesLock = new StorageLock(WhereItIsKept, take: TakeTheTablesLock);
   }

   ///<summary>Takes the tables' lock, at the first load, then reads every row of the declared classes, outside any transaction. Each snapshot<br/>
   /// keeps the text it was read from, for a reload to compare with what the store would write for the taggregate it held.</summary>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _theTablesLock.WhileLoading<IReadOnlyList<TaggregateSnapshot>>(() =>
   {
      //bug: the read outside the transaction takes a connection from the domain database's pool, the pool units of work hold their
      //   transactions' connections from. The first load runs at the store's first use, which may be in a unit of work that holds its
      //   transaction's connection, and a lock other units of work wait for holding theirs, such as a tevent-store taggregate's lock:
      //   with every connection held, the load gets none, and all wait until the pool times out. Those waiting at the loading monitor
      //   may hold theirs too. Found 2026-11-27 while fixing the tevent stores' second connections, the same deadlock: see
      //   Given_a_tevent_store_holding_a_user. No specification reproduces it yet.
      var moves = _move != null && TransactionScopeCe.Execute(() => _sqlLayer.ReadAll([ClassNameOfTheRecordOfTheMove]), TransactionScopeOption.Suppress).Count == 0;
      IReadOnlyList<TaggregateSnapshot> snapshots = moves ? _move!.WhileReadingWhatTheEarlierSerializerWrote(ReadEveryRow) : ReadEveryRow();
      if(moves) WriteAll(snapshots, alsoRecordingTheMove: true);
      return snapshots;
   });

   List<TaggregateSnapshot> ReadEveryRow() => [..TransactionScopeCe.Execute(() => _sqlLayer.ReadAll(_classNames.Names), TransactionScopeOption.Suppress).Select(SnapshotIn)];

   ///<summary>The class name of the row that records that the store moved its rows from what an earlier serializer wrote, a name no store<br/>
   /// declares: see <see cref="MoveFromAnEarlierSerializer"/>.</summary>
   const string ClassNameOfTheRecordOfTheMove = "compze:written-by-compzes-serializer";

   static readonly TaggregateRowToSave RecordOfTheMove = new(new TaggregateId(Guid.Parse("5c2a7d0e-63b1-4f0a-9a8e-2f6d1c4b7e90")), ClassNameOfTheRecordOfTheMove, $"\"{MoveFromAnEarlierSerializer.RecordOfTheMove}\"");

   ///<summary>Takes the domain database's process lock on the tables, for the first load, waiting at most as long as declared for another<br/>
   /// memory image to release it, or throws that memory image's refusal.</summary>
   IDisposable TakeTheTablesLock() =>
      _sqlLayer.TryTakeProcessLock(TheTablesLockName, StorageHeldByAnotherMemoryImage.PurposeOfTheLock(WhereItIsKept), _waitForTheTables, RecordThatTheTablesLockWasLost)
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
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<TaggregateId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return NothingToWrite.Instance;
      return _theTablesLock.PreparingAWrite(underWay =>
      {
         AssertTheTablesLockIsNotLost();
         var rows = toSave.Select(RowToSave).ToList();
         Transaction.Current._assert().NotNull();
         _sqlLayer.Write(rows, toDelete);
         return new WrittenInTheTransaction(underWay);
      });
   }

   ///<summary>Writes every row anew, in a transaction of its own.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything) => WriteAll(everything, alsoRecordingTheMove: false);

   void WriteAll(IReadOnlyList<TaggregateSnapshot> everything, bool alsoRecordingTheMove) => _theTablesLock.WhileWriting(() =>
   {
      AssertTheTablesLockIsNotLost();
      List<TaggregateRowToSave> rows = [..everything.Select(RowToSave), ..alsoRecordingTheMove ? [RecordOfTheMove] : Array.Empty<TaggregateRowToSave>()];
      TransactionScopeCe.Execute(() => _sqlLayer.Write(rows, deleted: []), TransactionScopeOption.RequiresNew);
   });

   TaggregateRowToSave RowToSave(TaggregateSnapshot snapshot) =>
      new(snapshot.Id, _classNames.NameOf(snapshot.TaggregateClass), _snapshotJson.Of(snapshot.TaggregateClass, snapshot.Snapshot));

   ///<summary>The snapshot <paramref name="row"/> holds, and the taggregate restored from it: whatever fails is rethrown naming the row.</summary>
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

   ///<summary>Refuses every load and write from now on, and releases the tables' lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public void Dispose() => _theTablesLock.Dispose();

   ///<summary>A write made in the unit of work's transaction already, which commits or rolls back with it: nothing is left to do but end the<br/>
   /// write under way once the unit of work has completed.</summary>
   sealed class WrittenInTheTransaction : IPreparedWrite
   {
      readonly StorageLock.WriteUnderWay _underWay;

      internal WrittenInTheTransaction(StorageLock.WriteUnderWay underWay) => _underWay = underWay;

      public void Commit() {}
      public void Discard() {}
      public void Complete() => _underWay.End();
   }
}
