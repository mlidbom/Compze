using System.Data.Common;
using Compze.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Microsoft.Data.SqlClient;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;

///<summary>A memory image state store's tables in SQL Server.</summary>
partial class MsSqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IMsSqlConnectionPool _connectionPool;
   readonly MsSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal MsSqlMemoryImageStateStoreSqlLayer(IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IDisposable? TryTakeTablesLock(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(lockName, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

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

   static long TakeOwnership(DbConnection session)
   {
      using var transaction = session.BeginTransaction();
      using var command = session.CreateCommand();
      command.Transaction = transaction;
      command.CommandText = AdmissionLockSql("Exclusive") + $"""

         UPDATE {Schema.Ownership} SET {Schema.Generation} = {Schema.Generation} + 1 WHERE Slot = 1;
         IF @@ROWCOUNT = 0 INSERT INTO {Schema.Ownership} (Slot, {Schema.Generation}) VALUES (1, 1);
         SELECT {Schema.Generation} FROM {Schema.Ownership} WHERE Slot = 1;
         """;
      var generation = (long)command.ExecuteScalar()!;
      transaction.Commit();
      return generation;
   }

   public string? ProcessLockHolder(string lockName) => _processLocks.HolderOf(lockName);

   public IReadOnlyList<TaggregateRow> ReadAll(IReadOnlyList<string> classNames)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _connectionPool.UseCommand(command =>
      {
         command.SetCommandText($"""
                                 SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot} FROM {Schema.TaggregateTable} WITH (TABLOCK, HOLDLOCK)
                                 WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)});
                                 """);
         using var reader = command.ExecuteReader();
         var rows = new List<TaggregateRow>();
         while(reader.Read()) rows.Add(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2)));
         return rows;
      });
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
         var needsAdmission = true;
         foreach(var row in saved)
            connection.UseCommand(command => Execute(command.SetCommandText($"""
                                                                     UPDATE {Schema.TaggregateTable} SET {Schema.ClassName} = @{Schema.ClassName}, {Schema.Snapshot} = @{Schema.Snapshot}
                                                                     WHERE {Schema.Id} = @{Schema.Id};
                                                                     IF @@ROWCOUNT = 0
                                                                        INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.ClassName}, {Schema.Snapshot})
                                                                        VALUES (@{Schema.Id}, @{Schema.ClassName}, @{Schema.Snapshot});
                                                                     """)
                                                    .AddParameter(Schema.Id, row.Id.Value)
                                                    .AddNVarcharParameter(Schema.ClassName, Schema.ClassNameLength, row.ClassName)
                                                    .AddNVarcharMaxParameter(Schema.Snapshot, row.Snapshot)));
         foreach(var id in deleted)
            connection.UseCommand(command => Execute(command.SetCommandText($"DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = @{Schema.Id};")
                                                    .AddParameter(Schema.Id, id.Value)));
         if(needsAdmission) connection.UseCommand(command => Execute(command));

         void Execute(SqlCommand command)
         {
            if(needsAdmission)
            {
               command.CommandText = CheckOwnership + command.CommandText;
               command.AddParameter("expectedGeneration", ownershipGeneration);
               needsAdmission = false;
            }
            command.ExecuteNonQuery();
         }
      });
}
