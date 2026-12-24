using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using ClosureTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventTypeClosuresSchemaStrings;
using HeldTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

///<summary>The tevents the outbox holds for required peers, on PostgreSQL.</summary>
partial class PgSqlOutboxSqlLayer
{
   NpgsqlCommand ConfigureHeldTeventInsertCommand(NpgsqlCommand command, TessageId tessageId, ITessagingSqlLayer.HeldDeliveries heldFor)
   {
      var rows = heldFor.PeerIds.Select((_, index) => $"(@{HeldTable.EndpointId}_{index}, @{HeldTable.TessageId}, @{HeldTable.TypeClosureId})");
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxHeldTevents}
                              ({HeldTable.EndpointId}, {HeldTable.TessageId}, {HeldTable.TypeClosureId})
                      VALUES {string.Join(", ", rows)};

                  """)
             .AddParameter(HeldTable.TessageId, tessageId.Value)
             .AddParameter(HeldTable.TypeClosureId, heldFor.TypeClosure.Id);
      heldFor.PeerIds.ForEach((peerId, index) => command.AddParameter($"{HeldTable.EndpointId}_{index}", peerId.Value));
      return command;
   }

   public void StoreTypeClosure(TeventTypeClosure typeClosure) =>
      _connectionFactory.UseCommand(
         command => command.SetCommandText(
                               $"""

                                INSERT INTO {_tables.OutboxHeldTeventTypeClosures} ({ClosureTable.TypeClosureId}, {ClosureTable.TypeId})
                                    SELECT @{ClosureTable.TypeClosureId}, types.id
                                    FROM unnest(@TypeIds) AS types(id)
                                    WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxHeldTeventTypeClosures} WHERE {ClosureTable.TypeClosureId} = @{ClosureTable.TypeClosureId});

                                """)
                            .AddParameter(ClosureTable.TypeClosureId, typeClosure.Id)
                            .AddParameter("TypeIds", NpgsqlDbType.Array | NpgsqlDbType.Text, typeClosure.TypeIds.ToArray())
                            .ExecuteNonQuery());

   public async Task<IReadOnlyList<string>> GetTypeClosureTypeIdsAsync(Guid typeClosureId, CancellationToken cancellationToken) =>
      await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText($"SELECT {ClosureTable.TypeId} FROM {_tables.OutboxHeldTeventTypeClosures} WHERE {ClosureTable.TypeClosureId} = @{ClosureTable.TypeClosureId}")
                               .AddParameter(ClosureTable.TypeClosureId, typeClosureId),
         reader => reader.GetString(0),
         cancellationToken).caf();

   public async Task<IReadOnlyList<(EndpointId PeerId, long Count)>> CountHeldTeventsAsync(CancellationToken cancellationToken) =>
      await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText($"SELECT {HeldTable.EndpointId}, COUNT(*) FROM {_tables.OutboxHeldTevents} GROUP BY {HeldTable.EndpointId}"),
         reader => (new EndpointId(reader.GetGuid(0)), reader.GetInt64(1)),
         cancellationToken).caf();

   public Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldTeventsAsync(EndpointId peerId, int maxCount, CancellationToken cancellationToken) =>
      ReadHeldTeventsAsync(command => command.SetCommandText($"{SelectHeldTevents} WHERE h.{HeldTable.EndpointId} = @{HeldTable.EndpointId} LIMIT @Most")
                                             .AddParameter(HeldTable.EndpointId, peerId.Value)
                                             .AddParameter("Most", maxCount),
                           cancellationToken);

   public Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldTeventsAmongAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
      ReadHeldTeventsAsync(command => command.SetCommandText($"{SelectHeldTevents} WHERE h.{HeldTable.EndpointId} = @{HeldTable.EndpointId} AND h.{HeldTable.TessageId} = ANY(@Ids)")
                                             .AddParameter(HeldTable.EndpointId, peerId.Value)
                                             .AddParameter("Ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid, tessageIds.Select(it => it.Value).ToArray()),
                           cancellationToken);

   string SelectHeldTevents =>
      $"""
       SELECT h.{HeldTable.TessageId}, m.{TessageTable.TypeId}, h.{HeldTable.TypeClosureId}
       FROM {_tables.OutboxHeldTevents} h
       INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = h.{HeldTable.TessageId}
       """;

   async Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> ReadHeldTeventsAsync(Action<NpgsqlCommand> configure, CancellationToken cancellationToken)
   {
      //The types are resolved once the reader has closed: resolving could open a second connection.
      var raw = await _connectionFactory.ReadRowsAsync(configure, reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), TypeClosureId: reader.GetGuid(2)), cancellationToken).caf();
      return [..raw.Select(row => new ITessagingSqlLayer.HeldTevent(row.TessageId, _typeIdInterner.GetTypeId(row.TypeId), row.TypeClosureId))];
   }

   public async Task DeleteHeldTeventMarksAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken)
   {
      if(tessageIds.Count == 0) return;
      await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText($"DELETE FROM {_tables.OutboxHeldTevents} WHERE {HeldTable.EndpointId} = @{HeldTable.EndpointId} AND {HeldTable.TessageId} = ANY(@Ids)")
                                       .AddParameter(HeldTable.EndpointId, peerId.Value)
                                       .AddParameter("Ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid, tessageIds.Select(it => it.Value).ToArray())
                                       .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }
}
