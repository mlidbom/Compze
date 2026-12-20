using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using MySqlConnector;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb.MySql._private;

partial class MySqlDocumentDbSqlLayer(IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager) : IDocumentDbSqlLayer
{
   readonly IMySqlConnectionPool _connectionPool = connectionPool;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;

   public DocumentKeyMutation.Result Update(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      // UseAffectedRows can count changes only. A matching row already holding the requested values is a successful update.
      var matched = $"CASE WHEN ROW_COUNT() > 0 OR EXISTS (SELECT 1 FROM {Schema.TableName} WHERE {mutation.UniqueKeyPredicate} AND {Schema.ValueTypeId} = @{Schema.ValueTypeId} AND {Schema.Updated} = @{Schema.Updated} AND CAST({Schema.Value} AS BINARY) = CAST(@{Schema.Value} AS BINARY)) THEN 1 ELSE 0 END";
      return _connectionPool.UseReader(
         command => DocumentKeyMutation.AppendResultQueries(command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {mutation.UniqueKeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, row.Id)
                           .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                           .AddMediumTextParameter(Schema.Value, row.SerializedDocument), matched), DocumentKeyMutation.ReadResult);
   }

   public IReadOnlyList<(int TypeId, string? Value)> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId}, {filter.ValueOfKnownType} FROM {Schema.TableName} {UseUpdateLock(useUpdateLock)} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddVarcharParameter(Schema.Id, 500, key),
         reader => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
   }

   public IReadOnlyCollection<int> GetStoredIds(string key)
   {
      EnsureInitialized();
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddVarcharParameter(Schema.Id, 500, key),
         reader => reader.GetInt32(0));
   }

   public DocumentKeyMutation.Result Add(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      try
      {
         var values = mutation.InsertValues($"@{Schema.Id}, @{Schema.ValueTypeId}, @{Schema.Value}, @{Schema.Created}, @{Schema.Updated}");
         return _connectionPool.UseReader(command =>
            DocumentKeyMutation.AppendResultQueries(command.SetCommandText($"INSERT INTO {Schema.TableName}({Schema.Id}, {Schema.ValueTypeId}, {Schema.Value}, {Schema.Created}, {Schema.Updated}) {values}")
                   .AddVarcharParameter(Schema.Id, 500, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddDateTime2Parameter(Schema.Created, row.UpdateTime)
                   .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                   .AddMediumTextParameter(Schema.Value, row.SerializedDocument), "ROW_COUNT()"), DocumentKeyMutation.ReadResult);
      }
      catch(MySqlException exception)when(SqlExceptions.MySql.IsPrimaryKeyViolation(exception))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public DocumentKeyMutation.Result Remove(string key, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return _connectionPool.UseReader(
         command => DocumentKeyMutation.AppendResultQueries(command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {mutation.UniqueKeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, key), "ROW_COUNT()"), DocumentKeyMutation.ReadResult);
   }

   public IReadOnlyList<IDocumentDbSqlLayer.ReadKey> GetAllKeys(DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {IDocumentDbSqlLayer.ReadKey.Columns(filter)} FROM {Schema.TableName} WHERE {filter.SqlPredicate}"),
         IDocumentDbSqlLayer.ReadKey.Read);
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
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {IDocumentDbSqlLayer.ReadRow.Columns(filter)} FROM {Schema.TableName} WHERE {filter.SqlPredicate}{keyPredicate}"),
         IDocumentDbSqlLayer.ReadRow.Read);
   }

   ///<summary>The lock clause of a read for update.</summary>
   // ReSharper disable once UnusedParameter.Local
   static string UseUpdateLock(bool _)
   {
      //urgent: the lock clause is empty, so IDocumentDbUpdater.GetForUpdate on MySQL locks nothing: two units of
      //   work can get one document for update at once, and the later commit overwrites the earlier one's change. It was copied from
      //   SQL Server's layer, whose hint goes after the table name; MySQL locks with FOR UPDATE at the end of the statement. Make the
      //   read for update end with it, specify under [PCT] that a second unit of work waits for the first, and turn
      //   IDocumentDbUpdater.GetForUpdate's "if supported by implementing class" into a promise every layer keeps. Found by the
      //   isolation-level specification's agent; marked urgent by Magnus, 2026-11-18.
      return "";// useUpdateLock ? "With(UPDLOCK, ROWLOCK)" : "";
   }

   void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();
}
