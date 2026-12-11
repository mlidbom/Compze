using System.Data.Common;
using System.Globalization;
using Compze.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.MySql._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Compze.Threading.Tasks;
using MySqlConnector;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

///<summary>A memory image state store's tables in MySQL.</summary>
partial class MySqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IMySqlConnectionPool _connectionPool;

   ///<summary>The pool of its own on the database that the reads of a load run on, of two connections: the load's transaction's, and one<br/>
   /// for the check outside it that <see cref="EnsureTheSchemaIsInitialized"/> makes as the first load reads. See<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</summary>
   readonly IMySqlConnectionPool _loadsConnectionPool;

   readonly MySqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;
   readonly RunOnce _givingATableOfAnEarlierVersionItsSnapshotHash = new();

   internal MySqlMemoryImageStateStoreSqlLayer(IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _loadsConnectionPool = connectionPool.APoolOfItsOwn(IMemoryImageStateStoreSqlLayer.ApplicationNameOfTheLoadsConnections, maxPoolSize: 2);
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IDisposable? TryTakeTablesLock(string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(Schema.TablesLock, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

   public Task<bool> TryRunHoldingTheTablesLockAsync(string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> batch, CancellationToken cancellationToken) =>
      _processLocks.TryRunHoldingAsync(Schema.TablesLock, purpose, waitTimeout, async session =>
      {
         await TakeOwnershipAsync(session).caf();
         await batch(session).caf();
      }, cancellationToken);

   const string FromOwnedTables = $"FROM {Schema.Ownership} WHERE Slot = 1 AND {Schema.Generation} = @expectedGeneration FOR SHARE";

   const string TakeOwnershipSql = $"""
      INSERT INTO {Schema.Ownership} (Slot, {Schema.Generation}) VALUES (1, 1)
      ON DUPLICATE KEY UPDATE {Schema.Generation} = {Schema.Generation} + 1;
      SELECT {Schema.Generation} FROM {Schema.Ownership} WHERE Slot = 1;
      """;

   static long TakeOwnership(DbConnection session)
   {
      using var command = session.CreateCommand().SetCommandText(TakeOwnershipSql);
      return (long)command.ExecuteScalar()!;
   }

   ///<summary><see cref="TakeOwnership"/>, holding no thread while it waits for the admitted writes.</summary>
   static async Task TakeOwnershipAsync(DbConnection session)
   {
      var command = session.CreateCommand().SetCommandText(TakeOwnershipSql);
      await using(command.caf()) await command.ExecuteScalarAsync().caf();
   }

   public string? TablesLockHolder() => _processLocks.HolderOf(Schema.TablesLock);

   public Task<string?> TablesLockHolderAsync() => _processLocks.HolderOfAsync(Schema.TablesLock);

   public string TheDatabase() => _processLocks.TheirDatabase();

   public Task<string> TheDatabaseAsync() => _processLocks.TheirDatabaseAsync();

   ///<remarks>The locking read, whose locks last until the transaction ends, waits for outstanding writes and keeps the rows from changing.</remarks>
   public void ReadAll(IReadOnlyList<string> classNames, Action<TaggregateRow> eachRow)
   {
      EnsureTheSchemaIsInitialized();
      _loadsConnectionPool.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)}) FOR SHARE;"),
                                     reader => HandEachRow(reader, eachRow));
   }

   ///<remarks>The locking read, whose locks last until the transaction ends, waits for outstanding writes and keeps the rows from changing.</remarks>
   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> classNames)
   {
      EnsureTheSchemaIsInitialized();
      return _loadsConnectionPool.ReadRows(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} IN ({ClassNameParameters(command, classNames)}) FOR SHARE;"),
                                           reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), new SnapshotHash(reader.GetFieldValue<byte[]>(2))));
   }

   ///<summary>Creates the schema at the first use, and adds the hash's column to a table an earlier version created, which MySQL then<br/>
   /// computes for every row the table holds.</summary>
   ///<remarks>The column is checked for from here, rather than in the schema's SQL: MySQL has no <c>ADD COLUMN IF NOT EXISTS</c>, and a<br/>
   /// conditional in SQL would need a procedure, which each consumer's database user would need privileges to create, or a user variable,<br/>
   /// which a connection string may not allow. Outside any transaction, since MySQL commits the transaction an <c>ALTER TABLE</c> runs in.<br/>
   /// Only one memory image at a time uses the tables, holding their lock as it loads, so no other adds the column meanwhile.</remarks>
   void EnsureTheSchemaIsInitialized()
   {
      _schemaManager.EnsureSchemaInitialized();
      _givingATableOfAnEarlierVersionItsSnapshotHash.RunIfFirstCall(() => TransactionScopeCe.SuppressAmbient(() =>
      {
         if(Convert.ToInt64(_loadsConnectionPool.ExecuteScalar(TheSnapshotHashColumnExists), CultureInfo.InvariantCulture) == 0)
            _loadsConnectionPool.ExecuteNonQuery(AddTheSnapshotHashColumn);
      }));
   }

   ///<remarks>In commands of at most <see cref="IdsPerCommand"/> ids each, so that no command's text grows with the store.</remarks>
   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadsConnectionPool.UseConnection(connection =>
      {
         foreach(var someIds in ids.Chunk(IdsPerCommand))
            connection.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} IN ({IdParameters(command, someIds)});"),
                                 reader => HandEachRow(reader, eachRow));
      });

   const int IdsPerCommand = 1_000;

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="ids"/>, as a list for an IN clause.</summary>
   static string IdParameters(MySqlCommand command, IReadOnlyList<EntityId> ids)
   {
      for(var index = 0; index < ids.Count; index++) command.AddParameter($"{Schema.Id}{index}", ids[index].Value);
      return string.Join(", ", ids.Select((_, index) => $"@{Schema.Id}{index}"));
   }

   ///<summary>Hands <paramref name="eachRow"/> each row of <paramref name="reader"/>'s result as it is read: its id, class name, snapshot and hash.</summary>
   static void HandEachRow(MySqlDataReader reader, Action<TaggregateRow> eachRow)
   {
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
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
