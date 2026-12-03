using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.Sql.Common._internal;
using Compze.Sql.PostgreSql._internal;
using Npgsql;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb.PostgreSql._private;

partial class PgSqlDocumentDbSqlLayer(IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager) : IDocumentDbSqlLayer
{
   readonly IPgSqlConnectionPool _connectionPool = connectionPool;
   readonly PgSqlSqlLayerSchemaManager _schemaManager = schemaManager;

   public DocumentKeyMutation.Result Update(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return ResultOf(row.Id, changedRows: _connectionPool.UseCommand(
                         command => command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {mutation.UniqueKeyPredicate}")
                                           .AddVarcharParameter(Schema.Id, 500, row.Id)
                                           .AddTimestampWithTimeZone(Schema.Updated, row.UpdateTime)
                                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                                           .AddMediumTextParameter(Schema.Value, row.SerializedDocument)
                                           .ExecuteNonQuery()));
   }

   ///<summary>What a mutation of the document at <paramref name="key"/> that changed <paramref name="changedRows"/> rows did, with the type<br/>
   /// ids stored at the key after it, which a command of its own reads, on the transaction's connection.</summary>
   ///<remarks>Two commands where the other databases' layers send the mutation and the read as one: Npgsql sends every statement of a<br/>
   /// command after the first from the thread pool, so a synchronous command of two statements waits for a free pool thread, and<br/>
   /// stalls while the pool is busy.</remarks>
   DocumentKeyMutation.Result ResultOf(string key, int changedRows) => new(changed: changedRows > 0, GetStoredIds(key));

   public IReadOnlyList<(int TypeId, string? Value)> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId}, {filter.ValueOfKnownType} FROM {Schema.TableName} {UseUpdateLock(useUpdateLock)} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddVarcharParameter(Schema.Id, 500, key)
                           .PrepareStatement()
                           .ExecuteReaderAndSelect(reader => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1))));
   }

   public IReadOnlyCollection<int> GetStoredIds(string key)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddVarcharParameter(Schema.Id, 500, key)
                           .ExecuteReaderAndSelect(reader => reader.GetInt32(0)));
   }

   public DocumentKeyMutation.Result Add(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      try
      {
         var values = mutation.InsertValues($"@{Schema.Id}, @{Schema.ValueTypeId}, @{Schema.Value}, @{Schema.Created}, @{Schema.Updated}");
         return ResultOf(row.Id, changedRows: _connectionPool.UseCommand(command =>
            command.SetCommandText($"INSERT INTO {Schema.TableName}({Schema.Id}, {Schema.ValueTypeId}, {Schema.Value}, {Schema.Created}, {Schema.Updated}) {values}")
                   .AddVarcharParameter(Schema.Id, 500, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddTimestampWithTimeZone(Schema.Created, row.UpdateTime)
                   .AddTimestampWithTimeZone(Schema.Updated, row.UpdateTime)
                   .AddMediumTextParameter(Schema.Value, row.SerializedDocument)
                   .ExecuteNonQuery()));
      }
      catch(PostgresException e)when(SqlExceptions.PgSql.IsPrimaryKeyViolation(e))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public DocumentKeyMutation.Result Remove(string key, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return ResultOf(key, changedRows: _connectionPool.UseCommand(
                         command => command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {mutation.UniqueKeyPredicate}")
                                           .AddVarcharParameter(Schema.Id, 500, key)
                                           .ExecuteNonQuery()));
   }

   public IReadOnlyList<IDocumentDbSqlLayer.ReadKey> GetAllKeys(DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {IDocumentDbSqlLayer.ReadKey.Columns(filter)} FROM {Schema.TableName} WHERE {filter.SqlPredicate}")
                           .PrepareStatement()
                           .ExecuteReaderAndSelect(IDocumentDbSqlLayer.ReadKey.Read));
   }

   public IReadOnlyList<IDocumentDbSqlLayer.ReadRow> GetAll(IEnumerable<Guid> ids, DocumentTypeFilter filter)
   {
      var keys = ids.Select(id => id.ToString().ToUpperInvariant()).ToArray();
      return keys.Length == 0 ? [] : ReadRows(filter, $" AND {Schema.Id} IN ('{string.Join("','", keys)}')");
   }

   public IReadOnlyList<IDocumentDbSqlLayer.ReadRow> GetAll(DocumentTypeFilter filter) => ReadRows(filter);

   IReadOnlyList<IDocumentDbSqlLayer.ReadRow> ReadRows(DocumentTypeFilter filter, string keyPredicate = "")
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {IDocumentDbSqlLayer.ReadRow.Columns(filter)} FROM {Schema.TableName} WHERE {filter.SqlPredicate}{keyPredicate}")
                           .PrepareStatement()
                           .ExecuteReaderAndSelect(IDocumentDbSqlLayer.ReadRow.Read));
   }

   ///<summary>The lock clause of a read for update.</summary>
   // ReSharper disable once UnusedParameter.Local
   static string UseUpdateLock(bool _)
   {
      //urgent: the lock clause is empty, so IDocumentDbUpdater.GetForUpdate on PostgreSQL locks nothing: two units of
      //   work can get one document for update at once, and the later commit overwrites the earlier one's change. It was copied from
      //   SQL Server's layer, whose hint goes after the table name; PostgreSQL locks with FOR UPDATE at the end of the statement. Make the
      //   read for update end with it, specify under [PCT] that a second unit of work waits for the first, and turn
      //   IDocumentDbUpdater.GetForUpdate's "if supported by implementing class" into a promise every layer keeps. Found by the
      //   isolation-level specification's agent; marked urgent by Magnus, 2026-11-18.
      return "";// useUpdateLock ? "With(UPDLOCK, ROWLOCK)" : "";
   }

   void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();
}
