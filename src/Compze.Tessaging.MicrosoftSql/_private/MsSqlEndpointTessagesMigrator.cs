using System.Data.Common;
using System.Globalization;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.Connections;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.SerializedData;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Inbox = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Outbox = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;
using Dispatching = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using InternedTypes = Compze.Internals.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;

namespace Compze.Tessaging.MicrosoftSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the inboxes and outboxes of the endpoints in a SQL Server domain database: see<br/>
/// <see cref="EndpointTessagesMigration"/>.</summary>
sealed class MsSqlEndpointTessagesMigrator : ISerializedDataStoreMigrator
{
   readonly EndpointTessagesMigration _endpoints;

   internal MsSqlEndpointTessagesMigrator(EndpointTessagesMigration endpoints) => _endpoints = endpoints;

   public string StoreName => EndpointTessagesMigration.StoreName;

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => _endpoints.TakeExclusiveUseAsync();

   public async Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var tables = new List<EndpointTessagesMigration.StoredTessagesOfATable>();
      foreach(var endpoint in await _endpoints.EndpointsAsync().caf())
         await migration.ExecuteBatchAsync(async session =>
         {
            var endpointsTables = endpoint.Tables;
            //An inbox deletes the row of a tessage once it has handled it: every tessage it stores is undelivered.
            tables.Add(new(endpoint, "inbox", await StoredTypesAsync(session, endpointsTables.InboxTessages, undelivered: "1 = 1", cancellationToken).caf()));
            tables.Add(new(endpoint, "outbox", await StoredTypesAsync(session, endpointsTables.OutboxTessages, undelivered: $"EXISTS (SELECT 1 FROM {endpointsTables.OutboxTessageDispatching} d WHERE d.{Dispatching.TessageId} = t.{Outbox.TessageId} AND d.{Dispatching.IsReceived} = 0)", cancellationToken).caf()));
         }, cancellationToken).caf();
      _endpoints.AssertTheTypesOfTheTessagesAreMapped(tables);
   }

   public async Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken)
   {
      var rewriting = _endpoints.RewritingFrom(migration.From, migration.VerifyRewrittenValue);
      foreach(var endpoint in await _endpoints.EndpointsAsync().caf())
      {
         await RewriteEachTessageAsync(migration, endpoint.Tables.InboxTessages, Inbox.Body, (tessageId, typeId, body) => rewriting.RewriteInInbox(endpoint, tessageId, typeId, body), cancellationToken).caf();
         await RewriteEachTessageAsync(migration, endpoint.Tables.OutboxTessages, Outbox.SerializedTessage, (tessageId, typeId, body) => rewriting.RewriteInOutbox(endpoint, tessageId, typeId, body), cancellationToken).caf();
      }
   }

   ///<summary>The types of the tessages <paramref name="table"/> stores, with whether every tessage of each is delivered: that none is<br/>
   /// <paramref name="undelivered"/>, a condition on the row <c>t</c>.</summary>
   static Task<IReadOnlyList<EndpointTessagesMigration.StoredTessageType>> StoredTypesAsync(ICompzeDbConnection<DbCommand, DbDataReader> session, string table, string undelivered, CancellationToken cancellationToken) =>
      session.ReadRowsAsync(command => command.SetCommandText($"""
                                                               SELECT r.{Inbox.TypeId}, MAX(n.{InternedTypes.CurrentName}), MAX(r.Undelivered)
                                                               FROM (SELECT t.{Inbox.TypeId}, CASE WHEN {undelivered} THEN 1 ELSE 0 END AS Undelivered FROM {table} t) r
                                                                    LEFT JOIN {InternedTypes.TableName} n ON n.{InternedTypes.Id} = r.{Inbox.TypeId}
                                                               GROUP BY r.{Inbox.TypeId}
                                                               """),
                            reader => new EndpointTessagesMigration.StoredTessageType(reader.GetInt32(0),
                                                                                      reader.IsDBNull(1) ? null : reader.GetString(1),
                                                                                      allDelivered: Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 0),
                            cancellationToken);

   ///<summary>Rewrites the <paramref name="bodyColumn"/> of each row of <paramref name="table"/>, an inbox's or an outbox's, as<br/>
   /// <paramref name="rewrite"/> rewrites a tessage's body, given its id and its interned type id: in batches, in the order of the rows' keys.</summary>
   static async Task RewriteEachTessageAsync(ISerializedDataMigration migration, string table, string bodyColumn, Func<Guid, int, string, string> rewrite, CancellationToken cancellationToken)
   {
      long after = 0;
      var aBatchWasFull = true;
      while(aBatchWasFull)
         await migration.ExecuteBatchAsync(async session =>
         {
            var rows = await session.ReadRowsAsync(command => ((SqlCommand)command).SetCommandText($"SELECT TOP ({EndpointTessagesMigration.RowsPerBatch}) {Inbox.GeneratedId}, {Inbox.TessageId}, {Inbox.TypeId}, {bodyColumn} FROM {table} WHERE {Inbox.GeneratedId} > @after ORDER BY {Inbox.GeneratedId}")
                                                                                      .AddParameter("after", after),
                                                   reader => (Key: reader.GetInt64(0), TessageId: reader.GetGuid(1), TypeId: reader.GetInt32(2), Body: reader.GetString(3)),
                                                   cancellationToken).caf();
            foreach(var row in rows)
               await session.UseCommandAsync(command => ((SqlCommand)command).SetCommandText($"UPDATE {table} SET {bodyColumn} = @body WHERE {Inbox.GeneratedId} = @key")
                                                                               .AddNVarcharMaxParameter("body", rewrite(row.TessageId, row.TypeId, row.Body))
                                                                               .AddParameter("key", row.Key)
                                                                               .ExecuteNonQueryAsync(cancellationToken)).caf();
            aBatchWasFull = rows.Count == EndpointTessagesMigration.RowsPerBatch;
            if(rows.Count > 0) after = rows[^1].Key;
         }, cancellationToken).caf();
   }
}
