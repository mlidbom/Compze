using System.Data.Common;
using System.Globalization;
using Compze.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.TransactionsBX;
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

   ///<summary>The pool of its own on the database that the reads of a load run on, of one connection, the load's transaction's: see<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</summary>
   readonly IMySqlConnectionPool _loadConnectionPool;

   readonly MySqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;
   readonly RunOnce _versionColumnCreation = new();

   internal MySqlMemoryImageStateStoreSqlLayer(IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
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

   ///<summary><see cref="TakeOwnership"/>, waiting for admitted writes without blocking a thread.</summary>
   static async Task TakeOwnershipAsync(DbConnection session)
   {
      var command = session.CreateCommand().SetCommandText(TakeOwnershipSql);
      await using(command.caf()) await command.ExecuteScalarAsync().caf();
   }

   public string? FindTablesLockHolder() => _processLocks.FindRecordedHolder(Schema.TablesLock);

   public Task<string?> FindTablesLockHolderAsync() => _processLocks.FindRecordedHolderAsync(Schema.TablesLock);

   public string GetDatabaseDescription() => _processLocks.GetDatabaseDescription();

   public Task<string> GetDatabaseDescriptionAsync() => _processLocks.GetDatabaseDescriptionAsync();

   ///<remarks>The locking read, whose locks last until the transaction ends, waits for outstanding writes and prevents changes to the rows.</remarks>
   public void ReadAll(IReadOnlyList<string> typeIds, Action<TaggregateRow> eachRow)
   {
      EnsureSchemaInitialized();
      _loadConnectionPool.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.TypeId} IN ({TypeIdParameters(command, typeIds)}) FOR SHARE;"),
                                     reader => ProcessRows(reader, eachRow));
   }

   ///<remarks>The locking read, whose locks last until the transaction ends, waits for outstanding writes and prevents changes to the rows.</remarks>
   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> typeIds)
   {
      EnsureSchemaInitialized();
      return _loadConnectionPool.ReadRows(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.TypeId} IN ({TypeIdParameters(command, typeIds)}) FOR SHARE;"),
                                           reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
   }

   ///<summary>Creates the schema at the first use, and adds the version's column to a table created before rows held the version.</summary>
   ///<remarks>The column is checked for here, rather than in the schema's SQL: MySQL has no <c>ADD COLUMN IF NOT EXISTS</c>, and a conditional<br/>
   /// in SQL would need a procedure, which each consumer's database user would need privileges to create, or a user variable, which a<br/>
   /// connection string may not allow. Outside any transaction, since MySQL commits the transaction an <c>ALTER TABLE</c> runs in. Only one<br/>
   /// memory image at a time uses the tables, holding their lock as it loads, so no other adds the column meanwhile.</remarks>
   void EnsureSchemaInitialized()
   {
      //todo: Remove this method, and the SQL it runs, once Cloyt's databases have the column: see the todo in
      //   MsSqlMemoryImageStateStoreSqlLayer.Schema.cs. The loads then call MySqlSqlLayerSchemaManager.EnsureSchemaInitialized, as the other layers' do.
      _schemaManager.EnsureSchemaInitialized();
      _versionColumnCreation.RunIfFirstCall(() => TransactionScopeBX.SuppressAmbient(() =>
      {
         if(Convert.ToInt64(_loadConnectionPool.ExecuteScalar(CountVersionColumnsSql), CultureInfo.InvariantCulture) == 0)
            _loadConnectionPool.ExecuteNonQuery(AddVersionColumnSql);
      }));
   }

   ///<remarks>In commands of at most <see cref="IdsPerCommand"/> ids each, so that no command's text grows with the store.</remarks>
   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadConnectionPool.UseConnection(connection =>
      {
         foreach(var idBatch in ids.Chunk(IdsPerCommand))
            connection.UseReader(command => command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} IN ({IdParameters(command, idBatch)});"),
                                 reader => ProcessRows(reader, eachRow));
      });

   const int IdsPerCommand = 1_000;

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="ids"/>, as a list for an IN clause.</summary>
   static string IdParameters(MySqlCommand command, IReadOnlyList<EntityId> ids)
   {
      for(var index = 0; index < ids.Count; index++) command.AddParameter($"{Schema.Id}{index}", ids[index].Value);
      return string.Join(", ", ids.Select((_, index) => $"@{Schema.Id}{index}"));
   }

   ///<summary>Passes <paramref name="eachRow"/> each row of <paramref name="reader"/>'s result as it is read: its id, its class's TypeId, its version,<br/>
   /// its snapshot and its hash.</summary>
   static void ProcessRows(MySqlDataReader reader, Action<TaggregateRow> eachRow)
   {
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetInt32(2), reader.GetString(3), new SnapshotHash(reader.GetFieldValue<byte[]>(4))));
   }

   ///<summary>A parameter of <paramref name="command"/> for each of <paramref name="typeIds"/>, as a list for an IN clause; NULL, which<br/>
   /// matches nothing, for none.</summary>
   static string TypeIdParameters(MySqlCommand command, IReadOnlyList<string> typeIds)
   {
      if(typeIds.Count == 0) return "NULL";
      for(var index = 0; index < typeIds.Count; index++) command.AddVarcharParameter($"{Schema.TypeId}{index}", Schema.TypeIdLength, typeIds[index]);
      return string.Join(", ", typeIds.Select((_, index) => $"@{Schema.TypeId}{index}"));
   }

   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         long? generationToAdmit = ownershipGeneration;
         foreach(var row in saved) ExecuteWrite(command => PrepareUpsert(command, row, generationToAdmit));
         foreach(var id in deleted) ExecuteWrite(command => PrepareDelete(command, id, generationToAdmit));
         if(generationToAdmit.HasValue) AssertOwnership();

         void ExecuteWrite(Func<MySqlCommand, MySqlCommand> write)
         {
            var affected = connection.UseCommand(command => write(command).ExecuteNonQuery());
            if(IsPotentiallyRejectedWrite(generationToAdmit, affected)) AssertOwnership();
            generationToAdmit = null;
         }

         void AssertOwnership()
         {
            if(connection.UseCommand(command => PrepareOwnershipCheck(command, ownershipGeneration).ExecuteScalar()) is null) throw new InvalidOperationException(Schema.OwnershipLost);
         }
      });

   public async Task WriteAsync(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted)
   {
      long? generationToAdmit = ownershipGeneration;
      foreach(var row in saved) await ExecuteWriteAsync(command => PrepareUpsert(command, row, generationToAdmit)).caf();
      foreach(var id in deleted) await ExecuteWriteAsync(command => PrepareDelete(command, id, generationToAdmit)).caf();
      if(generationToAdmit.HasValue) await AssertOwnershipAsync().caf();

      async Task ExecuteWriteAsync(Func<MySqlCommand, MySqlCommand> write)
      {
         var affected = await _connectionPool.UseCommandAsync(async command => await write(command).ExecuteNonQueryAsync().caf()).caf();
         if(IsPotentiallyRejectedWrite(generationToAdmit, affected)) await AssertOwnershipAsync().caf();
         generationToAdmit = null;
      }

      async Task AssertOwnershipAsync()
      {
         if(await _connectionPool.UseCommandAsync(async command => await PrepareOwnershipCheck(command, ownershipGeneration).ExecuteScalarAsync().caf()).caf() is null)
            throw new InvalidOperationException(Schema.OwnershipLost);
      }
   }

   ///<summary>Whether a write that admits itself for <paramref name="generationToAdmit"/>, if given, and changed <paramref name="affected"/><br/>
   /// rows may have been rejected: zero can mean either a stale generation or an admitted write that changed nothing.</summary>
   static bool IsPotentiallyRejectedWrite(long? generationToAdmit, int affected) => generationToAdmit.HasValue && affected == 0;

   ///<summary>The upsert of <paramref name="row"/>, admitted only for <paramref name="generationToAdmit"/>, if given, as the first write of a<br/>
   /// unit of work's is: holding admission until the transaction ends.</summary>
   static MySqlCommand PrepareUpsert(MySqlCommand command, TaggregateRowToSave row, long? generationToAdmit) =>
      AddExpectedGeneration(command.SetCommandText($"""
                          INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot})
                          SELECT @{Schema.Id}, @{Schema.TypeId}, @{Schema.Version}, @{Schema.Snapshot} {(generationToAdmit.HasValue ? FromOwnedTables : "")}
                          ON DUPLICATE KEY UPDATE {Schema.TypeId} = @{Schema.TypeId}, {Schema.Version} = @{Schema.Version}, {Schema.Snapshot} = @{Schema.Snapshot};
                          """)
                       .AddParameter(Schema.Id, row.Id.Value)
                       .AddVarcharParameter(Schema.TypeId, Schema.TypeIdLength, row.TypeId)
                       .AddParameter(Schema.Version, row.Version)
                       .AddParameter(Schema.Snapshot, MySqlDbType.LongText, row.Snapshot),
                generationToAdmit);

   ///<summary>The delete of the row of <paramref name="id"/>, admitted as <see cref="PrepareUpsert"/>'s upsert is.</summary>
   static MySqlCommand PrepareDelete(MySqlCommand command, EntityId id, long? generationToAdmit)
   {
      var admission = generationToAdmit.HasValue ? $"AND EXISTS (SELECT 1 {FromOwnedTables})" : "";
      return AddExpectedGeneration(command.SetCommandText($"DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = @{Schema.Id} {admission};")
                              .AddParameter(Schema.Id, id.Value),
                       generationToAdmit);
   }

   static MySqlCommand AddExpectedGeneration(MySqlCommand write, long? generationToAdmit) =>
      generationToAdmit is {} generation ? write.AddParameter("expectedGeneration", generation) : write;

   ///<summary>The query that finds a row only while this memory image owns the tables, as of <paramref name="ownershipGeneration"/>, and holds<br/>
   /// admission until the transaction ends.</summary>
   static MySqlCommand PrepareOwnershipCheck(MySqlCommand command, long ownershipGeneration) =>
      command.SetCommandText($"SELECT 1 {FromOwnedTables}").AddParameter("expectedGeneration", ownershipGeneration);
}
