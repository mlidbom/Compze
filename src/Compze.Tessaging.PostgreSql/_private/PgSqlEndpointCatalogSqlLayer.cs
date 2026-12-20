using Compze.Tessaging.Endpoints;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Threading;
using Npgsql;
using Catalog = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.EndpointCatalogDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlEndpointCatalogSqlLayer(IPgSqlConnectionPool connectionFactory, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) : ITessagingSqlLayer.IEndpointCatalogSqlLayer
{
   readonly IPgSqlConnectionPool _connectionFactory = connectionFactory;
   readonly PgSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly IDatabaseProcessLocks _processLocks = processLocks;

   public Task<IReadOnlyList<ITessagingSqlLayer.EndpointCatalogEntry>> GetEntriesAsync() => ReadEntriesAsync(filterClause: "", addFilterParameter: _ => {});

   public async Task<ITessagingSqlLayer.EndpointCatalogEntry?> GetEntryByNameAsync(string endpointName) =>
      (await ReadEntriesAsync($"WHERE {Catalog.EndpointName} = @filter", command => command.AddMediumTextParameter("filter", endpointName)).caf()).SingleOrDefault();

   public async Task<ITessagingSqlLayer.EndpointCatalogEntry?> GetEntryByEndpointIdAsync(EndpointId endpointId) =>
      (await ReadEntriesAsync($"WHERE {Catalog.EndpointId} = @filter", command => command.AddParameter("filter", endpointId.Value)).caf()).SingleOrDefault();

   public async Task<bool> TryInsertEntryAsync(string endpointName, EndpointId endpointId, DateTime utcNow) =>
      await _connectionFactory.UseCommandAsync(
         async command => 1 == await command
                   .SetCommandText(
                       //ON CONFLICT DO NOTHING targets the name key precisely: a racing registration's row makes this one
                       //affect zero rows, while an EndpointId-uniqueness violation still fails loud.
                       $"""

                        INSERT INTO {Catalog.TableName}
                                    ({Catalog.EndpointName},  {Catalog.EndpointId},  {Catalog.CreatedUtc})
                            VALUES (@{Catalog.EndpointName}, @{Catalog.EndpointId}, @{Catalog.CreatedUtc})
                        ON CONFLICT ({Catalog.EndpointName}) DO NOTHING

                        """)
                   .AddMediumTextParameter(Catalog.EndpointName, endpointName)
                   .AddParameter(Catalog.EndpointId, endpointId.Value)
                   .AddTimestampWithTimeZone(Catalog.CreatedUtc, utcNow)
                   .ExecuteNonQueryAsync().caf()).caf();

   public async Task<IAsyncDisposable?> TryTakeProcessLockAsync(string lockName, string purpose, Action<Exception> onLockLostWhileHeld) =>
      await _processLocks.TryTakeAsync(lockName, purpose, WaitTimeout.Zero, onLockLostWhileHeld).caf();

   public async Task<string?> FindProcessLockHolderAsync(string lockName) => await _processLocks.HolderOfAsync(lockName).caf();

   public async Task<string> GetDatabaseDescriptionAsync() => await _processLocks.TheirDatabaseAsync().caf();

   public async Task<ITessagingSqlLayer.ProcessLockHandoverResult> TryTakeProcessLockWithHandoverAsync(string lockName, string purpose, WaitTimeout timeout, Action<Exception> onLockLostWhileHeld, CancellationToken cancellationToken)
   {
      var lockResult = await _processLocks.TryTakeAskingItsHolderAsync(lockName, purpose, timeout, onLockLostWhileHeld, cancellationToken).caf();
      return new ITessagingSqlLayer.ProcessLockHandoverResult(lockResult.Hold, lockResult.TimeItAsked);
   }

   public async Task<string?> FindProcessLockRequesterAsync(string lockName, CancellationToken cancellationToken) => await _processLocks.WhoAsksForAsync(lockName, cancellationToken).caf();

   async Task<IReadOnlyList<ITessagingSqlLayer.EndpointCatalogEntry>> ReadEntriesAsync(string filterClause, Action<NpgsqlCommand> addFilterParameter) =>
      await _connectionFactory.ReadRowsAsync(
         command =>
         {
            command.SetCommandText(
               $"""

                SELECT {Catalog.EndpointName}, {Catalog.EndpointId}
                FROM {Catalog.TableName} {filterClause}

                """);
            addFilterParameter(command);
         },
         reader => new ITessagingSqlLayer.EndpointCatalogEntry(endpointName: reader.GetString(0), endpointId: new EndpointId(reader.GetGuid(1)))).caf();

   public Task InitAsync()
   {
      _schemaManager.EnsureSchemaInitialized();
      return Task.CompletedTask;
   }
}
