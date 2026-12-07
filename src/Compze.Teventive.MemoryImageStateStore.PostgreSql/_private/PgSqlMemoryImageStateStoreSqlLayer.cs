using System.Data.Common;
using Compze.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.PostgreSql._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

///<summary>A memory image state store's tables in PostgreSQL.</summary>
///<remarks>Each command holds one statement. Npgsql 9 sends the second and later statements of a synchronous command from the thread<br/>
/// pool, and flushes the whole command only then, while the calling thread waits for the answer: with every pool thread busy, as<br/>
/// under many units of work at once, the server receives nothing until a pool thread comes free, and the command waits for seconds,<br/>
/// as long as the units of work's own 30-second timeouts. Found by the specification of units of work adding cards to one deck from<br/>
/// many threads at once (2026-11-24).</remarks>
partial class PgSqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IPgSqlConnectionPool _connectionPool;
   readonly PgSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal PgSqlMemoryImageStateStoreSqlLayer(IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IDisposable? TryTakeTablesLock(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(lockName, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

   const string AdmissionLockKey = "hashtextextended('Compze.MemoryImageStateStore.Write', 0)";

   ///<summary>The sequence is visible even to a transaction whose snapshot predates handover. The exclusive lock orders the advance
   /// after every admitted write, and the same session holds the tables' process lock while it advances the generation.</summary>
   static long TakeOwnership(DbConnection session)
   {
      using var command = session.CreateCommand();
      command.CommandText = $"SELECT nextval('{Schema.Ownership}') FROM pg_advisory_xact_lock({AdmissionLockKey})";
      return (long)command.ExecuteScalar()!;
   }

   public string? ProcessLockHolder(string lockName) => _processLocks.HolderOf(lockName);

   public IReadOnlyList<TaggregateRow> ReadAll(IReadOnlyList<string> classNames)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _connectionPool.UseCommand(command =>
      {
         command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} = ANY(@ClassNames);")
                .Parameters.AddWithValue("ClassNames", classNames.ToArray()); //A string array, which Npgsql sends as text[].
         return command.ExecuteReaderAndSelect(reader => new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2)));
      });
   }

   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseCommand(command =>
      {
         command.SetCommandText("SELECT WriteMemoryImageRows(@generation, @savedIds, @classNames, @snapshots, @deletedIds)");
         command.Parameters.AddWithValue("generation", ownershipGeneration);
         command.Parameters.AddWithValue("savedIds", saved.Select(row => row.Id.Value).ToArray());
         command.Parameters.AddWithValue("classNames", saved.Select(row => row.ClassName).ToArray());
         command.Parameters.AddWithValue("snapshots", saved.Select(row => row.Snapshot).ToArray());
         command.Parameters.AddWithValue("deletedIds", deleted.Select(id => id.Value).ToArray());
         command.ExecuteNonQuery();
      });
}
