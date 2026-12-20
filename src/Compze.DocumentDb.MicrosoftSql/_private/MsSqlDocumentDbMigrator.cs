using Compze.DocumentDb._internal.SqlLayer;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Document = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;
using InternedTypes = Compze.Internals.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;

namespace Compze.DocumentDb.MicrosoftSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the document db in a SQL Server domain database: see <see cref="DocumentTableMigration"/>.</summary>
sealed class MsSqlDocumentDbMigrator : ISerializedDataStoreMigrator
{
   readonly DocumentTableMigration _documents;

   internal MsSqlDocumentDbMigrator(DocumentTableMigration documents) => _documents = documents;

   public string StoreName => DocumentTableMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => DocumentTableMigration.TakeExclusiveUseAsync();

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) =>
      migration.ExecuteBatchAsync(async session => _documents.AssertTheTypesOfTheDocumentsAreMapped(
                                     await session.ReadRowsAsync(command => command.SetCommandText($"""
                                                                                                   SELECT d.{Document.ValueTypeId}, MAX(n.{InternedTypes.CurrentName})
                                                                                                   FROM {Document.TableName} d LEFT JOIN {InternedTypes.TableName} n ON n.{InternedTypes.Id} = d.{Document.ValueTypeId}
                                                                                                   GROUP BY d.{Document.ValueTypeId}
                                                                                                   """),
                                                                 reader => new DocumentTableMigration.StoredDocumentType(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)),
                                                                 cancellationToken).caf()),
                                  cancellationToken);

   public async Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rewriting = _documents.RewritingFrom(migration.From, migration.VerifyRewrittenValue);
      (string Id, int TypeId)? after = null;
      var aBatchWasFull = true;
      while(aBatchWasFull)
         await migration.ExecuteBatchAsync(async session =>
         {
            var rows = await session.ReadRowsAsync(command => TheReadOfTheRowsAfter((SqlCommand)command, after),
                                                   reader => (Id: reader.GetString(0), TypeId: reader.GetInt32(1), Value: reader.GetString(2)),
                                                   cancellationToken).caf();
            foreach(var row in rows)
               await session.UseCommandAsync(command => ((SqlCommand)command).SetCommandText($"UPDATE {Document.TableName} SET {Document.Value} = @value WHERE {Document.Id} = @id AND {Document.ValueTypeId} = @typeId")
                                                                               .AddNVarcharMaxParameter("value", rewriting.Rewrite(row.Id, row.TypeId, row.Value))
                                                                               .AddNVarcharParameter("id", 500, row.Id)
                                                                               .AddParameter("typeId", row.TypeId)
                                                                               .ExecuteNonQueryAsync(cancellationToken)).caf();
            aBatchWasFull = rows.Count == DocumentTableMigration.RowsPerBatch;
            if(rows.Count > 0) after = (rows[^1].Id, rows[^1].TypeId);
         }, cancellationToken).caf();
   }

   ///<summary>Sets <paramref name="command"/> up to read the next batch of rows: those after the key <paramref name="after"/>, or from the first<br/>
   /// when it is null.</summary>
   static void TheReadOfTheRowsAfter(SqlCommand command, (string Id, int TypeId)? after)
   {
      command.SetCommandText($"""
                              SELECT TOP ({DocumentTableMigration.RowsPerBatch}) {Document.Id}, {Document.ValueTypeId}, {Document.Value} FROM {Document.TableName}
                              {(after is null ? "" : $"WHERE {Document.Id} > @afterId OR ({Document.Id} = @afterId AND {Document.ValueTypeId} > @afterTypeId)")}
                              ORDER BY {Document.Id}, {Document.ValueTypeId}
                              """);
      if(after is {} key) command.AddNVarcharParameter("afterId", 500, key.Id).AddParameter("afterTypeId", key.TypeId);
   }
}
