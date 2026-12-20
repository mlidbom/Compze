using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading.Tasks;
using Npgsql;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of a memory image state store's tables in PostgreSQL: see <see cref="TaggregateTablesMigration"/>.</summary>
sealed class PgSqlMemoryImageStateStoreMigrator : ISerializedDataStoreMigrator
{
   readonly TaggregateTablesMigration _tables;

   internal PgSqlMemoryImageStateStoreMigrator(TaggregateTablesMigration tables) => _tables = tables;

   public string StoreName => TaggregateTablesMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => _tables.TakeExclusiveUseAsync();

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) =>
      migration.ExecuteBatchAsync(async session => _tables.AssertTheClassesOfTheRowsAreMapped(
                                     await session.ReadRowsAsync(command => command.SetCommandText($"SELECT DISTINCT {Schema.TypeId} FROM {Schema.TaggregateTable}"),
                                                                 reader => reader.GetString(0),
                                                                 cancellationToken).caf()),
                                  cancellationToken);

   public async Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rewriting = _tables.RewritingFrom(migration.From, migration.VerifyRewrittenValue);
      Guid? after = null;
      var aBatchWasFull = true;
      while(aBatchWasFull)
         await migration.ExecuteBatchAsync(async session =>
         {
            var rows = await session.ReadRowsAsync(command => TheReadOfTheRowsAfter((NpgsqlCommand)command, after),
                                                   reader => (Id: reader.GetGuid(0), TypeId: reader.GetString(1), Snapshot: reader.GetString(2)),
                                                   cancellationToken).caf();
            foreach(var row in rows)
               await session.UseCommandAsync(command => ((NpgsqlCommand)command).SetCommandText($"UPDATE {Schema.TaggregateTable} SET {Schema.Snapshot} = @snapshot WHERE {Schema.Id} = @id")
                                                                               .AddMediumTextParameter("snapshot", rewriting.Rewrite(row.Id, row.TypeId, row.Snapshot))
                                                                               .AddParameter("id", row.Id)
                                                                               .ExecuteNonQueryAsync(cancellationToken)).caf();
            aBatchWasFull = rows.Count == TaggregateTablesMigration.RowsPerBatch;
            if(rows.Count > 0) after = rows[^1].Id;
         }, cancellationToken).caf();
   }

   ///<summary>Sets <paramref name="command"/> up to read the next batch of rows: those after <paramref name="after"/>, or from the first when it is null.</summary>
   static void TheReadOfTheRowsAfter(NpgsqlCommand command, Guid? after)
   {
      command.SetCommandText($"SELECT {Schema.Id}, {Schema.TypeId}, {Schema.Snapshot} FROM {Schema.TaggregateTable} {(after is null ? "" : $"WHERE {Schema.Id} > @after")} ORDER BY {Schema.Id} LIMIT {TaggregateTablesMigration.RowsPerBatch}");
      if(after is {} key) command.AddParameter("after", key);
   }
}
