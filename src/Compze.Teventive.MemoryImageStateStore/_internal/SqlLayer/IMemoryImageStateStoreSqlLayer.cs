using Compze.Abstractions;
using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>A memory image state store's tables in one database's SQL: implemented for SQL Server, PostgreSQL and MySQL, each in a<br/>
/// package of its own, on the connection pool of the domain database. See the tables' design, the-memory-image-state-store-in-tables.md<br/>
/// in Compze's dev_docs.</summary>
///<remarks>What runs outside any transaction runs on a connection of its own when the caller suppresses the ambient transaction;<br/>
/// what runs inside one runs on the transaction's connection. The layer itself suppresses nothing.</remarks>
interface IMemoryImageStateStoreSqlLayer
{
   ///<summary>Hands <paramref name="eachRow"/> every committed row of the classes named <paramref name="classNames"/>, each as it is read,<br/>
   /// waiting for outstanding writes to settle first. Called in a read-committed transaction of its own, in which it keeps the rows from<br/>
   /// changing until the transaction ends. A snapshot read could miss a commit still under way on the database server.</summary>
   void ReadAll(IReadOnlyList<string> classNames, Action<TaggregateRow> eachRow);

   ///<summary>Every committed row of the classes named <paramref name="classNames"/>, without its snapshot, waiting for outstanding writes to<br/>
   /// settle first, as <see cref="ReadAll"/> does: for a load cache to tell which rows it holds. Called in a read-committed transaction of<br/>
   /// its own, in which it keeps the rows from changing until the transaction ends, so that <see cref="ReadRows"/> reads them as listed.</summary>
   IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> classNames);

   ///<summary>Hands <paramref name="eachRow"/> the row of each of <paramref name="ids"/>, each as it is read, in the transaction in which<br/>
   /// <see cref="ListAll"/> has just listed them.</summary>
   void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow);

   ///<summary>Inside the ambient transaction: writes the row of each of <paramref name="saved"/>, adding it for a new taggregate, and deletes<br/>
   /// the row of each of <paramref name="deleted"/>. Admits the write only for the current <paramref name="ownershipGeneration"/>,<br/>
   /// holding admission until the transaction ends.</summary>
   void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted);

   ///<summary>Takes the domain database's process lock named <paramref name="lockName"/> for <paramref name="purpose"/>, waiting at most<br/>
   /// <paramref name="waitTimeout"/> for another holder to release it, and returns the hold, whose disposal releases it: or null if another<br/>
   /// holder still holds it. Before returning, advances the ownership generation on the session holding the lock and gives it to<br/>
   /// <paramref name="onGenerationTaken"/>. <paramref name="onLostWhileHeld"/> reports the lock lost without being released, as when its session dies.<br/>
   /// The database package's process lock, which an exactly-once endpoint takes too, under another name.</summary>
   IDisposable? TryTakeTablesLock(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken);

   ///<summary>Who holds the process lock named <paramref name="lockName"/>, as it recorded itself: what for, which process, on which machine,<br/>
   /// and since when; null when it took the lock this instant and hasn't recorded itself yet, or when its record is gone, as with tables<br/>
   /// emptied while it held the lock. Read when a take is refused.</summary>
   string? ProcessLockHolder(string lockName);

   ///<summary>The names of the tables and their columns, the same in every database.</summary>
   static class TableSchemaStrings
   {
      internal const string TaggregateTable = "MemoryImageStateStoreTaggregate";
      internal const string Ownership = "MemoryImageStateStoreOwnership";
      internal const string Generation = nameof(Generation);
      internal const string OwnershipLost = "The memory image lost its lock on the tables in the domain database. Dispose its container and load a new memory image.";

      internal const string Id = nameof(Id);
      internal const string ClassName = nameof(ClassName);
      internal const string Snapshot = nameof(Snapshot);

      ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which the database computes from <see cref="Snapshot"/> as<br/>
      /// it writes the row: no write names it.</summary>
      internal const string SnapshotHash = nameof(SnapshotHash);

      ///<summary>The longest class name, as the tables' column holds it.</summary>
      internal const int ClassNameLength = 400;
   }
}
