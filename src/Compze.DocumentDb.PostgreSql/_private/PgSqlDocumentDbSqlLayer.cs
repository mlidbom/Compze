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

   public int Update(IDocumentDbSqlLayer.WriteRow row, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"UPDATE {Schema.TableName} SET {Schema.ValueTypeId} = @{Schema.ValueTypeId}, {Schema.Value} = @{Schema.Value}, {Schema.Updated} = @{Schema.Updated} WHERE {filter.UniqueKeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, row.Id)
                           .AddTimestampWithTimeZone(Schema.Updated, row.UpdateTime)
                           .AddParameter(Schema.ValueTypeId, row.TypeId)
                           .AddMediumTextParameter(Schema.Value, row.SerializedDocument)
                           .PrepareStatement()
                           .ExecuteNonQuery());
   }

   public IReadOnlyList<string> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT {Schema.Value} FROM {Schema.TableName} {UseUpdateLock(useUpdateLock)} WHERE {filter.KeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, key)
                           .PrepareStatement()
                           .ExecuteReaderAndSelect(reader => reader.GetString(0)));
   }

   public int Count(string key, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      var count = _connectionPool.UseCommand(
         command => command.SetCommandText($"SELECT COUNT(*) FROM {Schema.TableName} WHERE {filter.KeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, key)
                           .PrepareStatement()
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
                   .AddVarcharParameter(Schema.Id, 500, row.Id)
                   .AddParameter(Schema.ValueTypeId, row.TypeId)
                   .AddTimestampWithTimeZone(Schema.Created, row.UpdateTime)
                   .AddTimestampWithTimeZone(Schema.Updated, row.UpdateTime)
                   .AddMediumTextParameter(Schema.Value, row.SerializedDocument)
                   .PrepareStatement()
                   .ExecuteNonQuery()) == 1;
      }
      catch(PostgresException e)when(SqlExceptions.PgSql.IsPrimaryKeyViolation(e))
      {
         throw new AttemptToSaveAlreadyPersistedValueException(row.Id, row.SerializedDocument);
      }
   }

   public int Remove(string key, DocumentTypeFilter filter)
   {
      EnsureInitialized();
      return _connectionPool.UseCommand(
         command => command.SetCommandText($"DELETE FROM {Schema.TableName} WHERE {filter.UniqueKeyPredicate}")
                           .AddVarcharParameter(Schema.Id, 500, key)
                           .PrepareStatement()
                           .ExecuteNonQuery());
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
