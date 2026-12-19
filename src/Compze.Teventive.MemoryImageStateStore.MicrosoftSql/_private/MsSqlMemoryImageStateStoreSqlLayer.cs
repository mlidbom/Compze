using System.Data.Common;
using Compze.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.Common.Commands;
using Compze.Sql.Common.ProcessLocks;
using Compze.Sql.MicrosoftSql.Commands;
using Compze.Sql.MicrosoftSql.Connections;
using Compze.Sql.MicrosoftSql.Schema;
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
   readonly IMsSqlConnectionPool _loadsConnectionPool;

   readonly MsSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal MsSqlMemoryImageStateStoreSqlLayer(IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _loadsConnectionPool = connectionPool.APoolOfItsOwn(IMemoryImageStateStoreSqlLayer.ApplicationNameOfTheLoadsConnections, maxPoolSize: 1);
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IAsyncDisposable? TryTakeTablesLock(string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(Schema.TablesLock, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

   public Task<bool> TryRunHoldingTheTablesLockAsync(string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> batch, CancellationToken cancellationToken) =>
      _processLocks.TryRunHoldingAsync(Schema.TablesLock, purpose, waitTimeout, async session =>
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

   ///<summary><see cref="TakeOwnership"/>, holding no thread while it waits for the admitted writes.</summary>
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

   public string? TablesLockHolder() => _processLocks.HolderOf(Schema.TablesLock);

   public Task<string?> TablesLockHolderAsync() => _processLocks.HolderOfAsync(Schema.TablesLock);

   public string TheDatabase() => _processLocks.TheirDatabase();

   public Task<string> TheDatabaseAsync() => _processLocks.TheirDatabaseAsync();

   ///<remarks>The shared table lock, held until the transaction ends, waits for outstanding writes and keeps the rows from changing.</remarks>
   public void ReadAll(IReadOnlyList<string> classNames, Action<TaggregateRow> eachRow)
   {
      _schemaManager.EnsureSchemaInitialized();
      _loadsConnectionPool.UseReader(command => command.SetCommandText($"""
                                                                     SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WITH (TABLOCK, HOLDLOCK)
                                                                     WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)});
                                                                     """),
                                     reader => HandEachRow(reader, eachRow));
   }

   ///<remarks>The shared table lock, held until the transaction ends, waits for outstanding writes and keeps the rows from changing.</remarks>
   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> classNames)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _loadsConnectionPool.ReadRows(command => command.SetCommandText($"""
                                                                            SELECT {Schema.Id}, {Schema.ClassName}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WITH (TABLOCK, HOLDLOCK)
                                                                            WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)});
                                                                            """),
                                           reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), new SnapshotHash(reader.GetFieldValue<byte[]>(2))));
   }

   ///<remarks>In commands of at most <see cref="IdsPerCommand"/> ids each: SQL Server takes at most 2,100 parameters in a command.</remarks>
   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadsConnectionPool.UseConnection(connection =>
      {
         foreach(var someIds in ids.Chunk(IdsPerCommand))
            connection.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} IN ({IdParameters(command, someIds)});"),
                                 reader => HandEachRow(reader, eachRow));
      });

   const int IdsPerCommand = 1_000;

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="ids"/>, as a list for an IN clause.</summary>
   static string IdParameters(SqlCommand command, IReadOnlyList<EntityId> ids)
   {
      for(var index = 0; index < ids.Count; index++) command.AddParameter($"{Schema.Id}{index}", ids[index].Value);
      return string.Join(", ", ids.Select((_, index) => $"@{Schema.Id}{index}"));
   }

   ///<summary>Hands <paramref name="eachRow"/> each row of <paramref name="reader"/>'s result as it is read: its id, class name, snapshot and hash.</summary>
   static void HandEachRow(SqlDataReader reader, Action<TaggregateRow> eachRow)
   {
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
   }

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="classNames"/>, as a list for an IN clause; NULL, which<br/>
   /// matches nothing, for none.</summary>
   static string ClassNameParameters(SqlCommand command, IReadOnlyList<string> classNames)
   {
      if(classNames.Count == 0) return "NULL";
      for(var index = 0; index < classNames.Count; index++) command.AddNVarcharParameter($"{Schema.ClassName}{index}", Schema.ClassNameLength, classNames[index]);
      return string.Join(", ", classNames.Select((_, index) => $"@{Schema.ClassName}{index}"));
   }

   ///<summary>Updates each row, and inserts one that isn't there: safe without a range lock, since the memory image writing the rows holds<br/>
   /// each taggregate's lock in memory, and is the only one that writes the tables, so no other transaction writes the same row meanwhile.</summary>
   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         long? generationToAdmit = ownershipGeneration;
         foreach(var row in saved) ExecuteWrite(command => TheUpsertOf(command, row));
         foreach(var id in deleted) ExecuteWrite(command => TheDeleteOf(command, id));
         if(generationToAdmit.HasValue) ExecuteWrite(command => command);

         void ExecuteWrite(Func<SqlCommand, SqlCommand> write)
         {
            connection.UseCommand(command => Admitting(write(command), generationToAdmit).ExecuteNonQuery());
            generationToAdmit = null;
         }
      });

   public async Task WriteAsync(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted)
   {
      long? generationToAdmit = ownershipGeneration;
      foreach(var row in saved) await ExecuteWriteAsync(command => TheUpsertOf(command, row)).caf();
      foreach(var id in deleted) await ExecuteWriteAsync(command => TheDeleteOf(command, id)).caf();
      if(generationToAdmit.HasValue) await ExecuteWriteAsync(command => command).caf();

      async Task ExecuteWriteAsync(Func<SqlCommand, SqlCommand> write)
      {
         await _connectionPool.UseCommandAsync(async command => await Admitting(write(command), generationToAdmit).ExecuteNonQueryAsync().caf()).caf();
         generationToAdmit = null;
      }
   }

   static SqlCommand TheUpsertOf(SqlCommand command, TaggregateRowToSave row) =>
      command.SetCommandText($"""
                              UPDATE {Schema.TaggregateTable} SET {Schema.ClassName} = @{Schema.ClassName}, {Schema.Snapshot} = @{Schema.Snapshot}
                              WHERE {Schema.Id} = @{Schema.Id};
                              IF @@ROWCOUNT = 0
                                 INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.ClassName}, {Schema.Snapshot})
                                 VALUES (@{Schema.Id}, @{Schema.ClassName}, @{Schema.Snapshot});
                              """)
             .AddParameter(Schema.Id, row.Id.Value)
             .AddNVarcharParameter(Schema.ClassName, Schema.ClassNameLength, row.ClassName)
             .AddNVarcharMaxParameter(Schema.Snapshot, row.Snapshot);

   static SqlCommand TheDeleteOf(SqlCommand command, EntityId id) =>
      command.SetCommandText($"DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = @{Schema.Id};")
             .AddParameter(Schema.Id, id.Value);

   ///<summary><paramref name="write"/>, admitted only for <paramref name="generationToAdmit"/>, if given, as the first write of a unit of<br/>
   /// work's is: the ownership check it then begins with holds admission until the transaction ends.</summary>
   static SqlCommand Admitting(SqlCommand write, long? generationToAdmit)
   {
      if(generationToAdmit is not {} generation) return write;
#pragma warning disable CA2100 //review: Puts the ownership check, built from constants, before the SQL the command already has, which this sql layer wrote: every value is a parameter.
      write.CommandText = CheckOwnership + write.CommandText;
#pragma warning restore CA2100
      return write.AddParameter("expectedGeneration", generation);
   }
}
