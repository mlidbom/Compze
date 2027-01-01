using System.Data.Common;
using Npgsql;
using NpgsqlTypes;
using Compze.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Compze.Threading.Tasks;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

///<summary>A memory image state store's tables in PostgreSQL.</summary>
///<remarks>Each command holds one statement. Npgsql 9 sends the second and later statements of a synchronous command from the thread<br/>
/// pool, and flushes the whole command only then, while the calling thread waits for the response: with every pool thread busy, as<br/>
/// under many units of work at once, the server receives nothing until a pool thread comes free, and the command waits for seconds,<br/>
/// as long as the units of work's own 30-second timeouts. Found by the specification of units of work adding cards to one deck from<br/>
/// many threads at once (2026-11-24).</remarks>
partial class PgSqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IPgSqlConnectionPool _connectionPool;

   ///<summary>The pool of its own on the database that the reads of a load run on, of one connection, the load's transaction's: see<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</summary>
   readonly IPgSqlConnectionPool _loadConnectionPool;

   readonly PgSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal PgSqlMemoryImageStateStoreSqlLayer(IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _loadConnectionPool = connectionPool.CreateDedicatedPool(IMemoryImageStateStoreSqlLayer.LoadConnectionApplicationName, maxPoolSize: 1);
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IAsyncDisposable? TryTakeTablesLock(string purpose, WaitTimeout waitTimeout, Action<Exception> onLockLost, Action<long> onOwnershipAcquired) =>
      _processLocks.TryTake(Schema.TablesLock, purpose, waitTimeout, onLockLost, session => onOwnershipAcquired(TakeOwnership(session)));

   public Task<bool> TryRunWithTablesLockedAsync(string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> batch, CancellationToken cancellationToken) =>
      _processLocks.TryRunWithLockHeldAsync(Schema.TablesLock, purpose, waitTimeout, async session =>
      {
         await TakeOwnershipAsync(session).caf();
         await batch(session).caf();
      }, cancellationToken);

   const string AdmissionLockKey = "hashtextextended('Compze.MemoryImageStateStore.Write', 0)";

   ///<summary>The sequence is visible even to a transaction whose snapshot predates handover. The exclusive lock orders the advance
   /// after every admitted write, and the same session holds the tables' process lock while it advances the generation.</summary>
   static long TakeOwnership(DbConnection session)
   {
      using var command = CreateTakeOwnershipCommand(session);
      return (long)command.ExecuteScalar()!;
   }

   ///<summary><see cref="TakeOwnership"/>, waiting for admitted writes without blocking a thread.</summary>
   static async Task TakeOwnershipAsync(DbConnection session)
   {
      var command = CreateTakeOwnershipCommand(session);
      await using(command.caf()) await command.ExecuteScalarAsync().caf();
   }

   static DbCommand CreateTakeOwnershipCommand(DbConnection session) =>
      session.CreateCommand().SetCommandText($"SELECT nextval('{Schema.Ownership}') FROM pg_advisory_xact_lock({AdmissionLockKey})");

   public string? FindTablesLockHolder() => _processLocks.FindRecordedHolder(Schema.TablesLock);

   public Task<string?> FindTablesLockHolderAsync() => _processLocks.FindRecordedHolderAsync(Schema.TablesLock);

   public string GetDatabaseDescription() => _processLocks.GetDatabaseDescription();

   public Task<string> GetDatabaseDescriptionAsync() => _processLocks.GetDatabaseDescriptionAsync();

   public void ReadAll(IReadOnlyList<string> typeIds, Action<TaggregateRow> eachRow)
   {
      WaitForWritesAndLockTableForReading();
      _loadConnectionPool.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.TypeId} = ANY(@TypeIds);")
                                                       .Parameters.AddWithValue("TypeIds", typeIds.ToArray()), //A string array, which Npgsql sends as text[].
                                     reader => ProcessRows(reader, eachRow));
   }

   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> typeIds)
   {
      WaitForWritesAndLockTableForReading();
      return _loadConnectionPool.ReadRows(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.TypeId} = ANY(@TypeIds);")
                                                              .Parameters.AddWithValue("TypeIds", typeIds.ToArray()),
                                           reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
   }

   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadConnectionPool.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} = ANY(@Ids);")
                                                       .Parameters.AddWithValue("Ids", ids.Select(it => it.Value).ToArray()), //A Guid array, which Npgsql sends as uuid[].
                                     reader => ProcessRows(reader, eachRow));

   ///<summary>Creates the schema at the first use, then locks the table against writes until the transaction ends.</summary>
   ///<remarks>A SELECT in PostgreSQL can miss even an inserted row while its COMMIT is still resolving. Wait first, then take the SELECT's snapshot.</remarks>
   void WaitForWritesAndLockTableForReading()
   {
      _schemaManager.EnsureSchemaInitialized();
      _loadConnectionPool.ExecuteNonQuery($"LOCK TABLE {Schema.TaggregateTable} IN SHARE MODE");
   }

   ///<summary>Passes <paramref name="eachRow"/> each row of <paramref name="reader"/>'s result as it is read: its id, its class's TypeId, its version,<br/>
   /// its snapshot and its hash.</summary>
   static void ProcessRows(NpgsqlDataReader reader, Action<TaggregateRow> eachRow)
   {
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), new SnapshotHash(reader.GetFieldValue<byte[]>(4))));
   }

   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         long? generationToAdmit = ownershipGeneration;
         foreach(var row in saved) WriteRow(row.Id, row);
         foreach(var id in deleted) WriteRow(id, null);
         if(generationToAdmit.HasValue) WriteRow(null, null);

         void WriteRow(EntityId? id, TaggregateRowToSave? row)
         {
            connection.UseCommand(command => PrepareWriteMemoryImageRowCall(command, generationToAdmit, id, row).ExecuteNonQuery());
            generationToAdmit = null;
         }
      });

   public async Task WriteAsync(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted)
   {
      long? generationToAdmit = ownershipGeneration;
      foreach(var row in saved) await WriteRowAsync(row.Id, row).caf();
      foreach(var id in deleted) await WriteRowAsync(id, null).caf();
      if(generationToAdmit.HasValue) await WriteRowAsync(null, null).caf();

      async Task WriteRowAsync(EntityId? id, TaggregateRowToSave? row)
      {
         await _connectionPool.UseCommandAsync(async command => await PrepareWriteMemoryImageRowCall(command, generationToAdmit, id, row).ExecuteNonQueryAsync().caf()).caf();
         generationToAdmit = null;
      }
   }

   ///<summary>The call of WriteMemoryImageRow that writes <paramref name="row"/> as the row of <paramref name="id"/>, or deletes that row when<br/>
   /// <paramref name="row"/> is null, and admits the write first if given <paramref name="generationToAdmit"/>: the first call of a write is,<br/>
   /// alone when it writes no row.</summary>
   static NpgsqlCommand PrepareWriteMemoryImageRowCall(NpgsqlCommand command, long? generationToAdmit, EntityId? id, TaggregateRowToSave? row) =>
      command.SetCommandText("SELECT WriteMemoryImageRow(@generation, @id, @class, @version, @snapshot)")
             .AddNullableParameter("generation", NpgsqlDbType.Bigint, generationToAdmit)
             .AddNullableParameter("id", NpgsqlDbType.Uuid, id?.Value)
             .AddNullableParameter("class", NpgsqlDbType.Text, row?.TypeId)
             .AddNullableParameter("version", NpgsqlDbType.Integer, row?.Version)
             .AddNullableParameter("snapshot", NpgsqlDbType.Text, row?.Snapshot);
}
