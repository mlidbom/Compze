using System.Data.Common;
using Compze.Abstractions;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>A memory image state store's tables in one database's SQL: implemented for SQL Server, PostgreSQL and MySQL, each in a<br/>
/// package of its own, on the connection pool of the domain database. See the tables' design, the-memory-image-state-store-in-tables.md<br/>
/// in Compze's dev_docs.</summary>
///<remarks>The writes run on the domain database's pool, on the ambient transaction's connection. The reads of a load run on a pool of the<br/>
/// layer's own on the database, whose connections the server shows as <see cref="LoadConnectionApplicationName"/>'s, in the load's<br/>
/// transaction of its own: a first load runs at the store's first use, which may be in a unit of work, and a unit of work holds a connection<br/>
/// of the domain database's pool until it completes. From that pool, the load would wait for a connection while units of work hold every<br/>
/// one, those waiting for the load included, until the pool timed out.</remarks>
interface IMemoryImageStateStoreSqlLayer
{
   ///<summary>The name the database server shows for the connections of the pool the reads of a load run on.</summary>
   const string LoadConnectionApplicationName = "Compze memory image loads";

   ///<summary>Passes <paramref name="eachRow"/> every committed row of the classes whose <see cref="TableSchemaStrings.TypeId"/>s are<br/>
   /// <paramref name="typeIds"/>, each as it is read, waiting for outstanding writes to settle first. Called in a read-committed transaction of<br/>
   /// its own, in which it prevents changes to the rows until the transaction ends. A snapshot read could miss a commit still under way on the<br/>
   /// database server.</summary>
   void ReadAll(IReadOnlyList<string> typeIds, Action<TaggregateRow> eachRow);

   ///<summary>Every committed row of the classes whose <see cref="TableSchemaStrings.TypeId"/>s are <paramref name="typeIds"/>, without its<br/>
   /// snapshot, waiting for outstanding writes to settle first, as <see cref="ReadAll"/> does: for a load cache to determine which rows it holds.<br/>
   /// Called in a read-committed transaction of its own, in which it prevents changes to the rows until the transaction ends, so that<br/>
   /// <see cref="ReadRows"/> reads them as listed.</summary>
   IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> typeIds);

   ///<summary>Passes <paramref name="eachRow"/> the row of each of <paramref name="ids"/>, each as it is read, in the transaction in which<br/>
   /// <see cref="ListAll"/> has just listed them.</summary>
   void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow);

   ///<summary>Inside the ambient transaction: writes the row of each of <paramref name="saved"/>, adding it for a new taggregate, and deletes<br/>
   /// the row of each of <paramref name="deleted"/>. Admits the write only for the current <paramref name="ownershipGeneration"/>,<br/>
   /// holding admission until the transaction ends.</summary>
   void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted);

   ///<summary>As <see cref="Write"/>, without blocking a thread.</summary>
   Task WriteAsync(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted);

   ///<summary>Takes the domain database's process lock on the tables, <see cref="TableSchemaStrings.TablesLock"/>, for <paramref name="purpose"/>,<br/>
   /// waiting at most <paramref name="waitTimeout"/> for another holder to release it, and returns the hold, whose disposal releases it: or<br/>
   /// null if another holder still holds it. Before returning, advances the ownership generation on the session holding the lock and gives<br/>
   /// it to <paramref name="onOwnershipAcquired"/>. <paramref name="onLockLost"/> reports the lock lost without being released, as when its<br/>
   /// session dies. The database package's process lock, which an exactly-once endpoint takes too, under another name.</summary>
   IAsyncDisposable? TryTakeTablesLock(string purpose, WaitTimeout waitTimeout, Action<Exception> onLockLost, Action<long> onOwnershipAcquired);

   ///<summary>Takes the tables' lock for <paramref name="purpose"/>, as <see cref="TryTakeTablesLock"/> does, advancing the ownership generation<br/>
   /// on its session, runs <paramref name="batch"/> on that session, then releases the lock: whether it ran, false when another holder still<br/>
   /// held the lock once <paramref name="waitTimeout"/> had passed. <paramref name="cancellationToken"/> cancels the wait.<br/>
   /// <paramref name="batch"/> has the session to itself, which enlists in no transaction. The session is ended afterwards, not pooled; if<br/>
   /// <paramref name="batch"/> throws, ending it releases the lock, and the exception comes out of this call.</summary>
   Task<bool> TryRunWithTablesLockedAsync(string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> batch, CancellationToken cancellationToken);

   ///<summary>Who holds the tables' lock, as it recorded itself: what for, which process, on which machine, and since when; null when it took<br/>
   /// the lock this instant and hasn't recorded itself yet, or when its record is gone, as with tables emptied while it held the lock. Read<br/>
   /// when the lock request times out.</summary>
   string? FindTablesLockHolder();

   ///<summary>As <see cref="FindTablesLockHolder"/>, without blocking a thread.</summary>
   Task<string?> FindTablesLockHolderAsync();

   ///<summary>The domain database the tables are in, and its server, as a connection to it names them, such as <c>Orders on server DBSERVER1</c>:<br/>
   /// included in a lock timeout message so the reader can check the server's live locks.</summary>
   string GetDatabaseDescription();

   ///<summary>As <see cref="GetDatabaseDescription"/>, without blocking a thread while opening the connection.</summary>
   Task<string> GetDatabaseDescriptionAsync();

   ///<summary>The names of the tables, their columns and their lock, the same in every database.</summary>
   static class TableSchemaStrings
   {
      ///<summary>The name of the domain database's process lock on the tables, which the memory image using them holds, or a batch run<br/>
      /// holding them: one for the database, whichever taggregate classes the tables store.</summary>
      internal const string TablesLock = "Compze.Teventive.MemoryImageStateStore";

      internal const string TaggregateTable = "MemoryImageStateStoreTaggregate";
      internal const string Ownership = "MemoryImageStateStoreOwnership";
      internal const string Generation = "Generation"; //Not nameof so that code refactoring does not break storage
      internal const string OwnershipLost = "The memory image lost its lock on the tables in the domain database. Dispose its container and load a new memory image.";

      internal const string Id = "Id"; //Not nameof so that code refactoring does not break storage

      ///<summary>The column of each row's taggregate class, by the class's <see cref="Compze.TypeIdentifiers.TypeId"/> as the type map persists it,<br/>
      /// its <see cref="Compze.TypeIdentifiers.TypeId.CanonicalString"/>, such as <c>b9d058e1-dcf9-4657-9a1e-e4f38da826d0, 0</c>: renaming or<br/>
      /// moving the class leaves it as it is.</summary>
      internal const string TypeId = "TypeId"; //Not nameof so that code refactoring does not break storage

      ///<summary>The column of each row's taggregate's <see cref="ITaggregate.Version"/>. A row inserted without one, as by a batch or by a<br/>
      /// version of Compze without the column, gets <see cref="InitialVersion"/>, as does every row of a table that gets the column.</summary>
      internal const string Version = "Version"; //Not nameof so that code refactoring does not break storage

      ///<summary>The <see cref="ITaggregate.Version"/> of a taggregate that has published one tevent, the one that created it, as SQL writes it.</summary>
      internal const string InitialVersion = "1";

      internal const string Snapshot = "Snapshot"; //Not nameof so that code refactoring does not break storage

      ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which the database computes from <see cref="Snapshot"/> as<br/>
      /// it writes the row: no write names it.</summary>
      internal const string SnapshotHash = "SnapshotHash"; //Not nameof so that code refactoring does not break storage

      ///<summary>The longest <see cref="TypeId"/> the tables' column holds.</summary>
      internal const int TypeIdLength = 400;
   }
}
