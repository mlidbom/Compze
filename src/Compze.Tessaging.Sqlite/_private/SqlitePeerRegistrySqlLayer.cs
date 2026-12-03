using Compze.Tessaging.Endpoints;
using Compze.Sql.Common._internal;
using Compze.Sql.Sqlite._internal;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._internal.SqlLayer;
using PeersSchema = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeersDatabaseSchemaStrings;
using Types = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeerHandledTessageTypesDatabaseSchemaStrings;

namespace Compze.Tessaging.Sqlite._private;

partial class SqlitePeerRegistrySqlLayer(ISqlitePeerRegistryConnectionPool connectionFactory, SqliteSqlLayerSchemaManager schemaManager, EndpointTableSet tables) : ITessagingSqlLayer.IPeerRegistrySqlLayer
{
   readonly ISqlitePeerRegistryConnectionPool _connectionFactory = connectionFactory;
   readonly SqliteSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly EndpointTableSet _tables = tables;

   public async Task SaveAdvertisementAsync(EndpointId peerId, IReadOnlySet<string> handledTessageTypes, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command
              .SetCommandText(
                  $"""

                   INSERT INTO {_tables.Peers} ({PeersSchema.EndpointId}) VALUES (@{PeersSchema.EndpointId})
                       ON CONFLICT ({PeersSchema.EndpointId}) DO NOTHING;

                   DELETE FROM {_tables.PeerHandledTessageTypes} WHERE {Types.EndpointId} = @{Types.EndpointId};

                   """)
              .AddMediumTextParameter(PeersSchema.EndpointId, peerId.ToString());

            handledTessageTypes.ForEach(
               (handledTessageType, index)
                  => command.AppendCommandText($"""

                                                INSERT INTO {_tables.PeerHandledTessageTypes}
                                                            ({Types.EndpointId},  {Types.HandledTessageType})
                                                    VALUES (@{Types.EndpointId}, @{Types.HandledTessageType}_{index});

                                                """).AddMediumTextParameter($"{Types.HandledTessageType}_{index}", handledTessageType));

            return await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }, cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.PersistedPeer>> GetPeersAsync(CancellationToken cancellationToken)
   {
      var rows = await _connectionFactory.UseCommandAsync(
         async command =>
         {
            var raw = new List<(Guid EndpointId, string? HandledTessageType)>();

            command.SetCommandText(
               $"""

                SELECT p.{PeersSchema.EndpointId}, t.{Types.HandledTessageType}
                FROM {_tables.Peers} p
                LEFT JOIN {_tables.PeerHandledTessageTypes} t ON p.{PeersSchema.EndpointId} = t.{Types.EndpointId}

                """);

            var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync(cancellationToken).caf())
            {
               raw.Add((reader.GetGuidFromString(0), await reader.IsDBNullAsync(1, cancellationToken).caf() ? null : reader.GetString(1)));
            }

            return raw;
         }, cancellationToken).caf();

      return [..rows.GroupBy(row => row.EndpointId)
                    .Select(peer => new ITessagingSqlLayer.PersistedPeer(
                               new EndpointId(peer.Key),
                               peer.Where(row => row.HandledTessageType != null).Select(row => row.HandledTessageType!).ToHashSet()))];
   }

   public Task InitAsync()
   {
      _schemaManager.EnsureSchemaInitialized();
      return Task.CompletedTask;
   }
}
