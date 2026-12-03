using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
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

   public int Update(IDocumentDbSqlLayer.WriteRow row, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {filter.UniqueKeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, row.Id)
                           .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                           .AddNVarcharMaxParameter(Schema.Value, row.SerializedDocument)
                           .ExecuteNonQuery());
   }

   public IReadOnlyList<string> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.Value} FROM {Schema.TableName} {UseUpdateLock(useUpdateLock)} WHERE {filter.KeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, key)
                           .ExecuteReaderAndSelect(reader => reader.GetString(0)));
   }

   public int Count(string key, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      var count = _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT COUNT(*) FROM {Schema.TableName} WHERE {filter.KeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, key)
                           .ExecuteScalar());
      return Convert.ToInt32(count, System.Globalization.CultureInfo.InvariantCulture);
   }

   public bool TryAdd(IDocumentDbSqlLayer.WriteRow row, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      try
      {
         var values = filter.InsertValues($"@{Schema.Id}, @{Schema.ValueTypeId}, @{Schema.Value}, @{Schema.Created}, @{Schema.Updated}");
         return _connectionPool.UseCommand(command =>
            command.SetCommandText($"INSERT INTO {Schema.TableName}({Schema.Id}, {Schema.ValueTypeId}, {Schema.Value}, {Schema.Created}, {Schema.Updated}) {values}")
                   .AddNVarcharParameter(Schema.Id, 500, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddDateTime2Parameter(Schema.Created, row.UpdateTime)
                   .AddDateTime2Parameter(Schema.Updated, row.UpdateTime)
                   .AddNVarcharMaxParameter(Schema.Value, row.SerializedDocument)
                   .ExecuteNonQuery()) == 1;
      }
      catch(SqlException exception)when(SqlExceptions.MsSql.IsPrimaryKeyViolation(exception))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public int Remove(string key, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {filter.UniqueKeyPredicate}")
                           .AddNVarcharParameter(Schema.Id, 500, key)
                           .ExecuteNonQuery());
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

   static string UseUpdateLock(bool useUpdateLock) => useUpdateLock ? "With(UPDLOCK, ROWLOCK)" : "";

   void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();
}
