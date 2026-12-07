using System.Data.Common;
using Compze.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.MySql._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using MySqlConnector;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

///<summary>A memory image state store's tables in MySQL.</summary>
partial class MySqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IMySqlConnectionPool _connectionPool;
   readonly MySqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal MySqlMemoryImageStateStoreSqlLayer(IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IDisposable? TryTakeTablesLock(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(lockName, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

   const string FromOwnedTables = $"FROM {Schema.Ownership} WHERE Slot = 1 AND {Schema.Generation} = @expectedGeneration FOR SHARE";

   static long TakeOwnership(DbConnection session)
   {
      using var command = session.CreateCommand();
      command.CommandText = $"""
         INSERT INTO {Schema.Ownership} (Slot, {Schema.Generation}) VALUES (1, 1)
         ON DUPLICATE KEY UPDATE {Schema.Generation} = {Schema.Generation} + 1;
         SELECT {Schema.Generation} FROM {Schema.Ownership} WHERE Slot = 1;
         """;
      return (long)command.ExecuteScalar()!;
   }

   public string? ProcessLockHolder(string lockName) => _processLocks.HolderOf(lockName);

   public IReadOnlyList<TaggregateRow> ReadAll(IReadOnlyList<string> classNames)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _connectionPool.UseCommand(command =>
      {
         command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)}) FOR SHARE;");
         using var reader = command.ExecuteReader();
         var rows = new List<TaggregateRow>();
         while(reader.Read()) rows.Add(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2)));
         return rows;
      });
   }

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="classNames"/>, as a list for an IN clause; NULL, which<br/>
   /// matches nothing, for none.</summary>
   static string ClassNameParameters(MySqlCommand command, IReadOnlyList<string> classNames)
   {
      if(classNames.Count == 0) return "NULL";
      for(var index = 0; index < classNames.Count; index++) command.AddVarcharParameter($"{Schema.ClassName}{index}", Schema.ClassNameLength, classNames[index]);
      return string.Join(", ", classNames.Select((_, index) => $"@{Schema.ClassName}{index}"));
   }

   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         var needsAdmission = true;
         foreach(var row in saved)
            connection.UseCommand(command =>
            {
               command.SetCommandText($"""
                  INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.ClassName}, {Schema.Snapshot})
                  SELECT @{Schema.Id}, @{Schema.ClassName}, @{Schema.Snapshot} {(needsAdmission ? FromOwnedTables : "")}
                  ON DUPLICATE KEY UPDATE {Schema.ClassName} = @{Schema.ClassName}, {Schema.Snapshot} = @{Schema.Snapshot};
                  """).AddParameter(Schema.Id, row.Id.Value)
                      .AddVarcharParameter(Schema.ClassName, Schema.ClassNameLength, row.ClassName)
                      .AddParameter(Schema.Snapshot, MySqlDbType.LongText, row.Snapshot);
               ExecuteWrite(command);
            });

         foreach(var id in deleted)
            connection.UseCommand(command =>
            {
               var admission = needsAdmission ? $"AND EXISTS (SELECT 1 {FromOwnedTables})" : "";
               command.SetCommandText($"DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = @{Schema.Id} {admission};")
                      .AddParameter(Schema.Id, id.Value);
               ExecuteWrite(command);
            });

         if(needsAdmission) AssertOwnership();

         void ExecuteWrite(MySqlCommand command)
         {
            if(needsAdmission) command.AddParameter("expectedGeneration", ownershipGeneration);
            var affected = command.ExecuteNonQuery();
            //Zero can mean either a stale generation or an admitted write that changed nothing.
            if(needsAdmission && affected == 0) AssertOwnership();
            needsAdmission = false;
         }

         void AssertOwnership() => connection.UseCommand(command =>
         {
            command.SetCommandText($"SELECT 1 {FromOwnedTables}").AddParameter("expectedGeneration", ownershipGeneration);
            if(command.ExecuteScalar() is null) throw new InvalidOperationException(Schema.OwnershipLost);
         });
      });
}
