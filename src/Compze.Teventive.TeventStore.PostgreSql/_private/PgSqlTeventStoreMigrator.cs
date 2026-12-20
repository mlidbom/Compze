using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Teventive.TeventStore._internal.SqlLayer;
using Compze.Threading.Tasks;
using Npgsql;
using Tevent = Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.TeventTableSchemaStrings;
using InternedTypes = Compze.Internals.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;

namespace Compze.Teventive.TeventStore.PostgreSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the tevent store in a PostgreSQL domain database: see <see cref="TeventTableMigration"/>.</summary>
sealed class PgSqlTeventStoreMigrator : ISerializedDataStoreMigrator
{
   readonly TeventTableMigration _tevents;

   internal PgSqlTeventStoreMigrator(TeventTableMigration tevents) => _tevents = tevents;

   public string StoreName => TeventTableMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => TeventTableMigration.TakeExclusiveUseAsync();

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) =>
      migration.ExecuteBatchAsync(async session => _tevents.AssertTheTypesOfTheTeventsAreMapped(
                                     await session.ReadRowsAsync(command => command.SetCommandText($"""
                                                                                                   SELECT t.{Tevent.TeventType}, MAX(n.{InternedTypes.CurrentName})
                                                                                                   FROM {Tevent.TableName} t LEFT JOIN {InternedTypes.TableName} n ON n.{InternedTypes.Id} = t.{Tevent.TeventType}
                                                                                                   WHERE {TeventTableMigration.ARowTheStoreReads}
                                                                                                   GROUP BY t.{Tevent.TeventType}
                                                                                                   """),
                                                                 reader => new TeventTableMigration.StoredTeventType(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetString(1)),
                                                                 cancellationToken).caf()),
                                  cancellationToken);

   public async Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rewriting = _tevents.RewritingFrom(migration.From, migration.VerifyRewrittenValue);
      long after = 0;
      var aBatchWasFull = true;
      while(aBatchWasFull)
         await migration.ExecuteBatchAsync(async session =>
         {
            var rows = await session.ReadRowsAsync(command => ((NpgsqlCommand)command).SetCommandText($"""
                                                                                                      SELECT {Tevent.InsertionOrder}, {Tevent.TeventId}, {Tevent.TeventType}, {Tevent.Tevent} FROM {Tevent.TableName}
                                                                                                      WHERE {Tevent.InsertionOrder} > @after AND {TeventTableMigration.ARowTheStoreReads}
                                                                                                      ORDER BY {Tevent.InsertionOrder} LIMIT {TeventTableMigration.RowsPerBatch}
                                                                                                      """)
                                                                                      .AddParameter("after", after),
                                                   reader => (Key: reader.GetInt64(0), TeventId: reader.GetGuid(1), TypeId: reader.GetInt32(2), Tevent: reader.GetString(3)),
                                                   cancellationToken).caf();
            foreach(var row in rows)
               await session.UseCommandAsync(command => ((NpgsqlCommand)command).SetCommandText($"UPDATE {Tevent.TableName} SET {Tevent.Tevent} = @tevent WHERE {Tevent.InsertionOrder} = @key")
                                                                               .AddMediumTextParameter("tevent", rewriting.Rewrite(row.TeventId, row.TypeId, row.Tevent))
                                                                               .AddParameter("key", row.Key)
                                                                               .ExecuteNonQueryAsync(cancellationToken)).caf();
            aBatchWasFull = rows.Count == TeventTableMigration.RowsPerBatch;
            if(rows.Count > 0) after = rows[^1].Key;
         }, cancellationToken).caf();
   }
}
