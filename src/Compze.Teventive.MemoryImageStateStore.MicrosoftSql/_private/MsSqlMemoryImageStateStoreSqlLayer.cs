using System.Data.Common;
using Compze.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;

///<summary>A memory image state store's tables in SQL Server.</summary>
partial class MsSqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IMsSqlConnectionPool _connectionPool;

   ///<summary>The pool of its own on the database that the reads of a load run on, of one connection, the load's transaction's: see<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</summary>
   readonly IMsSqlConnectionPool _loadConnectionPool;

   readonly MsSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal MsSqlMemoryImageStateStoreSqlLayer(IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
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

   const string AdmissionLock = "Compze.MemoryImageStateStore.Write";

   static string AdmissionLockSql(string mode) => $"""
      DECLARE @lockResult int;
      EXEC @lockResult = sp_getapplock @Resource = '{AdmissionLock}', @LockMode = '{mode}', @LockOwner = 'Transaction';
      IF @lockResult < 0 THROW 51000, 'Could not acquire the memory image write admission lock.', 1;
      """;

   static readonly string CheckOwnership = AdmissionLockSql("Shared") + $"""

      IF NOT EXISTS (SELECT 1 FROM {Schema.Ownership} WITH (READCOMMITTEDLOCK) WHERE Slot = 1 AND {Schema.Generation} = @expectedGeneration)
         THROW 51000, '{Schema.OwnershipLost}', 1;

      """;

   static readonly string TakeOwnershipSql = AdmissionLockSql("Exclusive") + $"""

      UPDATE {Schema.Ownership} SET {Schema.Generation} = {Schema.Generation} + 1 WHERE Slot = 1;
      IF @@ROWCOUNT = 0 INSERT INTO {Schema.Ownership} (Slot, {Schema.Generation}) VALUES (1, 1);
      SELECT {Schema.Generation} FROM {Schema.Ownership} WHERE Slot = 1;
      """;

   static long TakeOwnership(DbConnection session)
   {
      using var transaction = session.BeginTransaction();
      using var command = session.CreateCommand().SetCommandText(TakeOwnershipSql);
      command.Transaction = transaction;
      var generation = (long)command.ExecuteScalar()!;
      transaction.Commit();
      return generation;
   }

   ///<summary><see cref="TakeOwnership"/>, waiting for admitted writes without blocking a thread.</summary>
   static async Task TakeOwnershipAsync(DbConnection session)
   {
      var transaction = await session.BeginTransactionAsync().caf();
      await using(transaction.caf())
      {
         var command = session.CreateCommand().SetCommandText(TakeOwnershipSql);
         await using(command.caf())
         {
            command.Transaction = transaction;
            await command.ExecuteScalarAsync().caf();
         }

         await transaction.CommitAsync().caf();
      }
   }

   public string? FindTablesLockHolder() => _processLocks.FindRecordedHolder(Schema.TablesLock);

   public Task<string?> FindTablesLockHolderAsync() => _processLocks.FindRecordedHolderAsync(Schema.TablesLock);

   public string GetDatabaseDescription() => _processLocks.GetDatabaseDescription();

   public Task<string> GetDatabaseDescriptionAsync() => _processLocks.GetDatabaseDescriptionAsync();

   ///<remarks>The shared table lock, held until the transaction ends, waits for outstanding writes and prevents changes to the rows.</remarks>
   public void ReadAll(IReadOnlyList<string> typeIds, Action<TaggregateRow> eachRow)
   {
      _schemaManager.EnsureSchemaInitialized();
      _loadConnectionPool.UseReader(command => command.SetCommandText($"""
                                                                     SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WITH (TABLOCK, HOLDLOCK)
                                                                     WHERE {Schema.TypeId} IN ({TypeIdParameters(command, typeIds)});
                                                                     """),
                                     reader => ProcessRows(reader, eachRow));
   }

   ///<remarks>The shared table lock, held until the transaction ends, waits for outstanding writes and prevents changes to the rows.</remarks>
   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> typeIds)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _loadConnectionPool.ReadRows(command => command.SetCommandText($"""
                                                                            SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WITH (TABLOCK, HOLDLOCK)
                                                                            WHERE {Schema.TypeId} IN ({TypeIdParameters(command, typeIds)});
                                                                            """),
                                           reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
   }

   ///<remarks>In commands of at most <see cref="IdsPerCommand"/> ids each: SQL Server takes at most 2,100 parameters in a command.</remarks>
   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadConnectionPool.UseConnection(connection =>
      {
         foreach(var idBatch in ids.Chunk(IdsPerCommand))
            connection.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} IN ({IdParameters(command, idBatch)});"),
                                 reader => ProcessRows(reader, eachRow));
      });

   const int IdsPerCommand = 1_000;

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="ids"/>, as a list for an IN clause.</summary>
   static string IdParameters(SqlCommand command, IReadOnlyList<EntityId> ids)
   {
      for(var index = 0; index < ids.Count; index++) command.AddParameter($"{Schema.Id}{index}", ids[index].Value);
      return string.Join(", ", ids.Select((_, index) => $"@{Schema.Id}{index}"));
   }

   ///<summary>Passes <paramref name="eachRow"/> each row of <paramref name="reader"/>'s result as it is read: its id, its class's TypeId, its version,<br/>
   /// its snapshot and its hash.</summary>
   static void ProcessRows(SqlDataReader reader, Action<TaggregateRow> eachRow)
   {
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), new SnapshotHash(reader.GetFieldValue<byte[]>(4))));
   }

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="typeIds"/>, as a list for an IN clause; NULL, which<br/>
   /// matches nothing, for none.</summary>
   static string TypeIdParameters(SqlCommand command, IReadOnlyList<string> typeIds)
   {
      if(typeIds.Count == 0) return "NULL";
      for(var index = 0; index < typeIds.Count; index++) command.AddNVarcharParameter($"{Schema.TypeId}{index}", Schema.TypeIdLength, typeIds[index]);
      return string.Join(", ", typeIds.Select((_, index) => $"@{Schema.TypeId}{index}"));
   }

   ///<summary>Updates each row, and inserts one that isn't there: safe without a range lock, since the memory image writing the rows holds<br/>
   /// each taggregate's lock in memory, and is the only one that writes the tables, so no other transaction writes the same row meanwhile.</summary>
   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         long? generationToAdmit = ownershipGeneration;
         foreach(var row in saved) ExecuteWrite(command => PrepareUpsert(command, row));
         foreach(var id in deleted) ExecuteWrite(command => PrepareDelete(command, id));
         if(generationToAdmit.HasValue) ExecuteWrite(command => command);

         void ExecuteWrite(Func<SqlCommand, SqlCommand> write)
         {
            connection.UseCommand(command => AddOwnershipCheck(write(command), generationToAdmit).ExecuteNonQuery());
            generationToAdmit = null;
         }
      });

   public async Task WriteAsync(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted)
   {
      long? generationToAdmit = ownershipGeneration;
      foreach(var row in saved) await ExecuteWriteAsync(command => PrepareUpsert(command, row)).caf();
      foreach(var id in deleted) await ExecuteWriteAsync(command => PrepareDelete(command, id)).caf();
      if(generationToAdmit.HasValue) await ExecuteWriteAsync(command => command).caf();

      async Task ExecuteWriteAsync(Func<SqlCommand, SqlCommand> write)
      {
         await _connectionPool.UseCommandAsync(async command => await AddOwnershipCheck(write(command), generationToAdmit).ExecuteNonQueryAsync().caf()).caf();
         generationToAdmit = null;
      }
   }

   static SqlCommand PrepareUpsert(SqlCommand command, TaggregateRowToSave row) =>
      command.SetCommandText($"""
                              UPDATE {Schema.TaggregateTable} SET {Schema.TypeId} = @{Schema.TypeId}, {Schema.Version} = @{Schema.Version}, {Schema.Snapshot} = @{Schema.Snapshot}
                              WHERE {Schema.Id} = @{Schema.Id};
                              IF @@ROWCOUNT = 0
                                 INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot})
                                 VALUES (@{Schema.Id}, @{Schema.TypeId}, @{Schema.Version}, @{Schema.Snapshot});
                              """)
             .AddParameter(Schema.Id, row.Id.Value)
             .AddNVarcharParameter(Schema.TypeId, Schema.TypeIdLength, row.TypeId)
             .AddParameter(Schema.Version, row.Version)
             .AddNVarcharMaxParameter(Schema.Snapshot, row.Snapshot);

   static SqlCommand PrepareDelete(SqlCommand command, EntityId id) =>
      command.SetCommandText($"DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = @{Schema.Id};")
             .AddParameter(Schema.Id, id.Value);

   ///<summary><paramref name="write"/>, admitted only for <paramref name="generationToAdmit"/>, if given, as the first write of a unit of<br/>
   /// work's is: the ownership check it then starts with holds admission until the transaction ends.</summary>
   static SqlCommand AddOwnershipCheck(SqlCommand write, long? generationToAdmit)
   {
      if(generationToAdmit is not {} generation) return write;
#pragma warning disable CA2100 //review: Puts the ownership check, built from constants, before the SQL the command already has, which this sql layer wrote: every value is a parameter.
      write.CommandText = CheckOwnership + write.CommandText;
#pragma warning restore CA2100
      return write.AddParameter("expectedGeneration", generation);
   }
}
