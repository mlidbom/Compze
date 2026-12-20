using Compze.DocumentDb._internal.SqlLayer;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Threading.Tasks;
using MySqlConnector;
using Document = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;
using InternedTypes = Compze.Internals.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;

namespace Compze.DocumentDb.MySql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the document db in a MySQL domain database: see <see cref="DocumentTableMigration"/>.</summary>
sealed class MySqlDocumentDbMigrator : ISerializedDataStoreMigrator
{
   readonly DocumentTableMigration _documents;

   internal MySqlDocumentDbMigrator(DocumentTableMigration documents) => _documents = documents;

   public string StoreName => DocumentTableMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => DocumentTableMigration.TakeExclusiveUseAsync();

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) =>
      migration.ExecuteBatchAsync(async session => _documents.AssertStoredDocumentTypesMapped(
                                     await session.ReadRowsAsync(command => command.SetCommandText($"""
                                                                                                   SELECT d.{Document.ValueTypeId}, MAX(n.{InternedTypes.CurrentName})
                                                                                                   FROM {Document.TableName} d LEFT JOIN {InternedTypes.TableName} n ON n.{InternedTypes.Id} = d.{Document.ValueTypeId}
                                                                                                   GROUP BY d.{Document.ValueTypeId}
                                                                                                   """),
                                                                 reader => new DocumentTableMigration.StoredDocumentType(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)),
                                                                 cancellationToken).caf()),
                                  cancellationToken);

   public Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rewriter = _documents.CreateDocumentRewriter(migration.SourceVersions, migration.VerifyRewrittenValue);
      return migration.RewriteInBatchesAsync(prepareRead: (command, after, batchSize) => PrepareNextBatch((MySqlCommand)command, after, batchSize),
                                             readRow: reader => (Id: reader.GetString(0), TypeId: reader.GetInt32(1), Value: reader.GetString(2)),
                                             keySelector: row => (row.Id, row.TypeId),
                                             prepareUpdate: (command, row) => ((MySqlCommand)command).SetCommandText($"UPDATE {Document.TableName} SET {Document.Value} = @value WHERE {Document.Id} = @id AND {Document.ValueTypeId} = @typeId")
                                                                                            .AddMediumTextParameter("value", rewriter.Rewrite(row.Id, row.TypeId, row.Value))
                                                                                            .AddVarcharParameter("id", 500, row.Id)
                                                                                            .AddParameter("typeId", row.TypeId),
                                             cancellationToken: cancellationToken);
   }

   ///<summary>Sets <paramref name="command"/> up to read the next <paramref name="batchSize"/> rows: those after the key <paramref name="after"/>, or<br/>
   /// from the first when it is null.</summary>
   static void PrepareNextBatch(MySqlCommand command, (string Id, int TypeId)? after, int batchSize)
   {
      command.SetCommandText($"""
                              SELECT {Document.Id}, {Document.ValueTypeId}, {Document.Value} FROM {Document.TableName}
                              {(after is null ? "" : $"WHERE {Document.Id} > @afterId OR ({Document.Id} = @afterId AND {Document.ValueTypeId} > @afterTypeId)")}
                              ORDER BY {Document.Id}, {Document.ValueTypeId} LIMIT {batchSize}
                              """);
      if(after is {} key) command.AddVarcharParameter("afterId", 500, key.Id).AddParameter("afterTypeId", key.TypeId);
   }
}
