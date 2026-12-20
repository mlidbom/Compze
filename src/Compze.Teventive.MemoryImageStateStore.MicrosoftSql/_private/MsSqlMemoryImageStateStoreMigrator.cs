using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of a memory image state store's tables in SQL Server: see <see cref="TaggregateTablesMigration"/>.</summary>
sealed class MsSqlMemoryImageStateStoreMigrator : ISerializedDataStoreMigrator
{
   readonly TaggregateTablesMigration _tables;

   internal MsSqlMemoryImageStateStoreMigrator(TaggregateTablesMigration tables) => _tables = tables;

   public string StoreName => TaggregateTablesMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => _tables.TakeExclusiveUseAsync();

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) =>
      migration.ExecuteBatchAsync(async session => _tables.AssertStoredClassesMapped(
                                     await session.ReadRowsAsync(command => command.SetCommandText($"SELECT DISTINCT {Schema.TypeId} FROM {Schema.TaggregateTable}"),
                                                                 reader => reader.GetString(0),
                                                                 cancellationToken).caf()),
                                  cancellationToken);

   public Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rowRewriter = _tables.CreateRowRewriter(migration.SourceVersions, migration.VerifyRewrittenValue);
      return migration.RewriteInBatchesAsync(prepareRead: (command, after, batchSize) => PrepareReadNextBatch((SqlCommand)command, after, batchSize),
                                             readRow: reader => (Id: reader.GetGuid(0), TypeId: reader.GetString(1), Snapshot: reader.GetString(2)),
                                             keySelector: row => row.Id,
                                             prepareUpdate: (command, row) => ((SqlCommand)command).SetCommandText($"UPDATE {Schema.TaggregateTable} SET {Schema.Snapshot} = @snapshot WHERE {Schema.Id} = @id")
                                                                                            .AddNVarcharMaxParameter("snapshot", rowRewriter.Rewrite(row.Id, row.TypeId, row.Snapshot))
                                                                                            .AddParameter("id", row.Id),
                                             cancellationToken: cancellationToken);
   }

   ///<summary>Sets <paramref name="command"/> up to read the next <paramref name="batchSize"/> rows: those after <paramref name="after"/>, or from<br/>
   /// the first when it is null.</summary>
   static void PrepareReadNextBatch(SqlCommand command, Guid? after, int batchSize)
   {
      command.SetCommandText($"SELECT TOP ({batchSize}) {Schema.Id}, {Schema.TypeId}, {Schema.Snapshot} FROM {Schema.TaggregateTable} {(after is null ? "" : $"WHERE {Schema.Id} > @after")} ORDER BY {Schema.Id}");
      if(after is {} key) command.AddParameter("after", key);
   }
}
