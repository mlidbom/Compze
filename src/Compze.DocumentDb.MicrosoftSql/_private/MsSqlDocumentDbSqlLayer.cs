using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Microsoft.Data.SqlClient;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb.MicrosoftSql._private;

partial class MsSqlDocumentDbSqlLayer : IDocumentDbSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<IDocumentDbSqlLayer>()
                  .CreatedBy((IMsSqlConnectionPool connectionProvider, MsSqlSqlLayerSchemaManager schemaManager) => new MsSqlDocumentDbSqlLayer(connectionProvider, schemaManager)));

   readonly IMsSqlConnectionPool _connectionPool;
   readonly MsSqlSqlLayerSchemaManager _schemaManager;

   MsSqlDocumentDbSqlLayer(IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager)
   {
      _connectionPool = connectionPool;
      _schemaManager = schemaManager;
   }

   public DocumentKeyMutation.Result Update(IDocumentDbSqlLayer.WriteRow row, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return _connectionPool.UseReader(
         command => DocumentKeyMutation.AppendResultQueries(command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {mutation.UniqueKeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, row.Id)
                           .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                           .AddNVarcharMaxParameter(Schema.Value, row.SerializedDocument), "@@ROWCOUNT"), DocumentKeyMutation.ReadResult);
   }

   public IReadOnlyList<(int TypeId, string? Value)> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId}, {filter.ValueOfKnownType} FROM {Schema.TableName} {UseUpdateLock(useUpdateLock)} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddNVarcharParameter(Schema.Id, 500, key),
         reader => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)));
   }

   public IReadOnlyCollection<int> GetStoredIds(string key)
   {
      EnsureInitialized();
      return _connectionPool.ReadRows(
         command => command.SetCommandText($"SELECT {Schema.ValueTypeId} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}")
                           .AddNVarcharParameter(Schema.Id, 500, key),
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
                   .AddNVarcharParameter(Schema.Id, 500, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddDateTime2Parameter(Schema.Created, row.UpdateTime)
                   .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                   .AddNVarcharMaxParameter(Schema.Value, row.SerializedDocument), "@@ROWCOUNT"), DocumentKeyMutation.ReadResult);
      }
      catch(SqlException exception)when(SqlExceptions.MsSql.IsPrimaryKeyViolation(exception))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public DocumentKeyMutation.Result Remove(string key, DocumentKeyMutation mutation)
   {
      EnsureInitialized();
      return _connectionPool.UseReader(
         command => DocumentKeyMutation.AppendResultQueries(command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {mutation.UniqueKeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, key), "@@ROWCOUNT"), DocumentKeyMutation.ReadResult);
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

   static string UseUpdateLock(bool useUpdateLock) => useUpdateLock ? "With(UPDLOCK, ROWLOCK)" : "";

   void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();
}
