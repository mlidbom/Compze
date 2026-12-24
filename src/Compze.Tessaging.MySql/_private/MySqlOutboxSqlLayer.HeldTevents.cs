using System.Text.Json;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Threading.Tasks;
using MySqlConnector;
using ClosureTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventTypeClosuresSchemaStrings;
using HeldTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

///<summary>The tevents the outbox holds for required peers, on MySQL.</summary>
partial class MySqlOutboxSqlLayer
{
   ///<summary>Appends the insert of one mark for each peer that the tessage of <paramref name="command"/> is held for.</summary>
   void AppendHeldTeventInserts(MySqlCommand command, ITessagingSqlLayer.HeldDeliveries heldFor)
   {
      command.AddParameter(HeldTable.TypeClosureId, heldFor.TypeClosure.Id);
      heldFor.PeerIds.ForEach(
         (peerId, index) => command.AppendCommandText($"""

                                                       INSERT {_tables.OutboxHeldTevents}
                                                                   ({HeldTable.EndpointId}, {HeldTable.TessageId}, {HeldTable.TypeClosureId})
                                                           VALUES (@HeldFor_{index}, @{HeldTable.TessageId}, @{HeldTable.TypeClosureId});

                                                       """)
                                   .AddParameter($"HeldFor_{index}", peerId.Value));
   }

   public void StoreTypeClosure(TeventTypeClosure typeClosure) =>
      _connectionFactory.UseCommand(
         command => command.SetCommandText(
                               $"""

                                INSERT INTO {_tables.OutboxHeldTeventTypeClosures} ({ClosureTable.TypeClosureId}, {ClosureTable.TypeId})
                                    SELECT @{ClosureTable.TypeClosureId}, types.id
                                    FROM JSON_TABLE(@TypeIds, '$[*]' COLUMNS (id MEDIUMTEXT PATH '$')) AS types
                                    WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxHeldTeventTypeClosures} AS existing WHERE existing.{ClosureTable.TypeClosureId} = @{ClosureTable.TypeClosureId});

                                """)
                            .AddParameter(ClosureTable.TypeClosureId, typeClosure.Id)
                            .AddMediumTextParameter("TypeIds", JsonSerializer.Serialize(typeClosure.TypeIds))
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
      ReadHeldTeventsAsync(command => command.SetCommandText($"{SelectHeldTeventsFrom($"{_tables.OutboxHeldTevents} AS h")} WHERE h.{HeldTable.EndpointId} = @{HeldTable.EndpointId} LIMIT @Most")
                                             .AddParameter(HeldTable.EndpointId, peerId.Value)
                                             .AddParameter("Most", maxCount),
                           cancellationToken);

   public Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldTeventsAmongAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
      ReadHeldTeventsAsync(command => AddHeldTeventParameters(command.SetCommandText(SelectHeldTeventsFrom(JoinHeldTevents(tessageIds.Count))), peerId, tessageIds), cancellationToken);

   string SelectHeldTeventsFrom(string heldTevents) =>
      $"""
       SELECT h.{HeldTable.TessageId}, m.{TessageTable.TypeId}, h.{HeldTable.TypeClosureId}
       FROM {heldTevents}
       STRAIGHT_JOIN {_tables.OutboxTessages} AS m FORCE INDEX (IX_{_tables.OutboxTessages}_Unique_{TessageTable.TessageId}) ON m.{TessageTable.TessageId} = h.{HeldTable.TessageId}
       """;

   ///<summary>One lookup of the whole primary key of the marks for each of <paramref name="count"/> tessage ids, as in <see cref="MarkAsReceivedAsync"/>.</summary>
   string JoinHeldTevents(int count) =>
      $"""
       ({string.Join(" UNION ALL ", Enumerable.Range(0, count).Select(index => $"SELECT @{HeldTable.TessageId}_{index} AS TessageId"))}) AS batch
       STRAIGHT_JOIN {_tables.OutboxHeldTevents} AS h FORCE INDEX (PRIMARY) ON h.{HeldTable.EndpointId} = @{HeldTable.EndpointId} AND h.{HeldTable.TessageId} = batch.TessageId
       """;

   ///<summary>Adds the parameters of <see cref="JoinHeldTevents"/>.</summary>
   static MySqlCommand AddHeldTeventParameters(MySqlCommand command, EndpointId peerId, IReadOnlyList<TessageId> tessageIds)
   {
      command.AddParameter(HeldTable.EndpointId, peerId.Value);
      tessageIds.ForEach((tessageId, index) => command.AddParameter($"{HeldTable.TessageId}_{index}", tessageId.Value));
      return command;
   }

   async Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> ReadHeldTeventsAsync(Action<MySqlCommand> configure, CancellationToken cancellationToken)
   {
      //The types are resolved once the reader has closed: resolving could open a second connection.
      var raw = await _connectionFactory.ReadRowsAsync(configure, reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), TypeClosureId: reader.GetGuid(2)), cancellationToken).caf();
      return [..raw.Select(row => new ITessagingSqlLayer.HeldTevent(row.TessageId, _typeIdInterner.GetTypeId(row.TypeId), row.TypeClosureId))];
   }

   public async Task DeleteHeldTeventMarksAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken)
   {
      if(tessageIds.Count == 0) return;
      await _connectionFactory.UseCommandAsync(
         async command => await AddHeldTeventParameters(command.SetCommandText($"DELETE h FROM {JoinHeldTevents(tessageIds.Count)}"), peerId, tessageIds).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }
}
