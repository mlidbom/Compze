using Compze.Tessaging.Endpoints;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using PeersSchema = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeersDatabaseSchemaStrings;
using Types = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.PeerHandledTessageTypesDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlPeerRegistrySqlLayer(IMsSqlConnectionPool connectionFactory, MsSqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) : ITessagingSqlLayer.IPeerRegistrySqlLayer
{
   readonly IMsSqlConnectionPool _connectionFactory = connectionFactory;
   readonly MsSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly EndpointTableSet _tables = tables;

   public async Task SaveAdvertisementAsync(EndpointId peerId, IReadOnlySet<string> handledTessageTypes, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command
              .SetCommandText(
                  $"""

                   IF NOT EXISTS (SELECT 1 FROM {_tables.Peers} WHERE {PeersSchema.EndpointId} = @{PeersSchema.EndpointId})
                       INSERT INTO {_tables.Peers} ({PeersSchema.EndpointId}) VALUES (@{PeersSchema.EndpointId});

                   DELETE FROM {_tables.PeerHandledTessageTypes} WHERE {Types.EndpointId} = @{Types.EndpointId};

                   """)
              .AddParameter(PeersSchema.EndpointId, peerId.Value);

            handledTessageTypes.ForEach(
               (handledTessageType, index)
                  => command.AppendCommandText($"""

                                                INSERT INTO {_tables.PeerHandledTessageTypes}
                                                            ({Types.EndpointId},  {Types.HandledTessageType})
                                                    VALUES (@{Types.EndpointId}, @{Types.HandledTessageType}_{index});

                                                """).AddNVarcharMaxParameter($"{Types.HandledTessageType}_{index}", handledTessageType));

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
