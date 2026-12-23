using System.Text.Json;
using Compze.Tessaging.Endpoints;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using PeersSchema = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeersDatabaseSchemaStrings;
using Types = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeerHandledTessageTypesDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

partial class MySqlPeerRegistrySqlLayer(IMySqlConnectionPool connectionFactory, MySqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) : ITessagingSqlLayer.IPeerRegistrySqlLayer
{
   readonly IMySqlConnectionPool _connectionFactory = connectionFactory;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly EndpointTableSet _tables = tables;

   public async Task SaveAdvertisementAsync(EndpointId peerId, IReadOnlySet<string> handledTessageTypes, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command
              .SetCommandText(
                  $"""

                   INSERT IGNORE INTO {_tables.Peers} ({PeersSchema.EndpointId}) VALUES (@{PeersSchema.EndpointId});

                   DELETE FROM {_tables.PeerHandledTessageTypes} WHERE {Types.EndpointId} = @{Types.EndpointId};

                   INSERT INTO {_tables.PeerHandledTessageTypes} ({Types.EndpointId}, {Types.HandledTessageType})
                       SELECT @{Types.EndpointId}, HandledTessageType
                       FROM JSON_TABLE(@HandledTessageTypes, '$[*]' COLUMNS (HandledTessageType MEDIUMTEXT PATH '$')) AS handled;

                   """)
              .AddParameter(PeersSchema.EndpointId, peerId.Value)
              .AddMediumTextParameter("HandledTessageTypes", JsonSerializer.Serialize(handledTessageTypes));

            return await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }, cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.PersistedPeer>> GetPeersAsync(CancellationToken cancellationToken)
   {
      var rows = await _connectionFactory.ReadRowsAsync(
         command =>
         {
            command.SetCommandText(
               $"""

                SELECT p.{PeersSchema.EndpointId}, t.{Types.HandledTessageType}
                FROM {_tables.Peers} p
                LEFT JOIN {_tables.PeerHandledTessageTypes} t ON p.{PeersSchema.EndpointId} = t.{Types.EndpointId}

                """);
         },
         reader => (EndpointId: reader.GetGuid(0), HandledTessageType: reader.IsDBNull(1) ? null : reader.GetString(1)),
         cancellationToken).caf();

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
