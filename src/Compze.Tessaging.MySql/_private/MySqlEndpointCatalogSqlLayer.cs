using Compze.Tessaging.Endpoints;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Threading;
using MySqlConnector;
using Catalog = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.EndpointCatalogDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

partial class MySqlEndpointCatalogSqlLayer(IMySqlConnectionPool connectionFactory, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) : ITessagingSqlLayer.IEndpointCatalogSqlLayer
{
   readonly IMySqlConnectionPool _connectionFactory = connectionFactory;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;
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
                       //INSERT IGNORE is MySQL's race-safe insert-if-absent: a racing registration's row makes this one
                       //affect zero rows instead of erroring. The caveat - it would also swallow an EndpointId-uniqueness
                       //violation - is covered by the id-consistency read the process lock performs before inserting.
                       $"""

                        INSERT IGNORE INTO {Catalog.TableName}
                                    ({Catalog.EndpointName},  {Catalog.EndpointId},  {Catalog.CreatedUtc})
                            VALUES (@{Catalog.EndpointName}, @{Catalog.EndpointId}, @{Catalog.CreatedUtc})

                        """)
                   .AddMediumTextParameter(Catalog.EndpointName, endpointName)
                   .AddParameter(Catalog.EndpointId, endpointId.Value)
                   .AddDateTime2Parameter(Catalog.CreatedUtc, utcNow)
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

   async Task<IReadOnlyList<ITessagingSqlLayer.EndpointCatalogEntry>> ReadEntriesAsync(string filterClause, Action<MySqlCommand> addFilterParameter) =>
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
