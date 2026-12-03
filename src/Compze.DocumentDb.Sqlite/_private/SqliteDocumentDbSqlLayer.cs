using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.Sql.Common._internal;
using Compze.Sql.Sqlite._internal;
using Microsoft.Data.Sqlite;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb.Sqlite._private;

partial class SqliteDocumentDbSqlLayer(ISqliteConnectionPool connectionPool, SqliteSqlLayerSchemaManager schemaManager) : IDocumentDbSqlLayer
{
   readonly ISqliteConnectionPool _connectionPool = connectionPool;
   readonly SqliteSqlLayerSchemaManager _schemaManager = schemaManager;

   public DocumentKeyMutation.Result Update(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => DocumentKeyMutation.Execute(command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {mutation.UniqueKeyPredicate}")
                           .AddMediumTextParameter(Schema.Id, row.Id)
                           .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                           .AddMediumTextParameter(Schema.Value, row.SerializedDocument), "changes()"));
   }

   public IReadOnlyList<(int TypeId, string? Value)> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId}, {filter.ValueOfKnownType} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddMediumTextParameter(Schema.Id, key)
                           .ExecuteReaderAndSelect(reader => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1))));
   }

   public IReadOnlyCollection<int> GetStoredIds(string key)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddMediumTextParameter(Schema.Id, key)
                           .ExecuteReaderAndSelect(reader => reader.GetInt32(0)));
   }

   public DocumentKeyMutation.Result Add(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      try
      {
         var values = mutation.InsertValues($"@{Schema.Id}, @{Schema.ValueTypeId}, @{Schema.Value}, @{Schema.Created}, @{Schema.Updated}");
         return _connectionPool.UseCommand(command =>
            DocumentKeyMutation.Execute(command.SetCommandText($"INSERT INTO {Schema.TableName}({Schema.Id}, {Schema.ValueTypeId}, {Schema.Value}, {Schema.Created}, {Schema.Updated}) {values}")
                   .AddMediumTextParameter(Schema.Id, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddDateTime2Parameter(Schema.Created, row.UpdateTime)
                   .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                   .AddMediumTextParameter(Schema.Value, row.SerializedDocument), "changes()"));
      }
      catch(SqliteException exception)when(SqlExceptions.Sqlite.IsPrimaryKeyViolation(exception))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public DocumentKeyMutation.Result Remove(string key, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => DocumentKeyMutation.Execute(command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {mutation.UniqueKeyPredicate}")
                           .AddMediumTextParameter(Schema.Id, key), "changes()"));
   }

   public IReadOnlyList<IDocumentDbSqlLayer.ReadKey> GetAllKeys(DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {IDocumentDbSqlLayer.ReadKey.Columns(filter)} FROM {Schema.TableName} WHERE {filter.SqlPredicate}")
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
                           .ExecuteReaderAndSelect(IDocumentDbSqlLayer.ReadRow.Read));
   }

   void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();
}
