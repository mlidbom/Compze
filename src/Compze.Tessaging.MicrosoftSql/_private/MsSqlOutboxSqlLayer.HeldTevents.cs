using System.Text.Json;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using ClosureTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventTypeClosuresSchemaStrings;
using HeldTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

///<summary>The tevents the outbox holds for required peers, on SQL Server.</summary>
partial class MsSqlOutboxSqlLayer
{
   const string TessageIdsFromJson = "OPENJSON(@Ids) WITH (TessageId uniqueidentifier '$') ids";

   static string SerializeTessageIds(IReadOnlyList<TessageId> tessageIds) => JsonSerializer.Serialize(tessageIds.Select(it => it.Value));

   ///<summary>Appends the insert of one mark for each peer that the tessage of <paramref name="command"/> is held for.</summary>
   void AppendHeldTeventInserts(SqlCommand command, ITessagingSqlLayer.HeldDeliveries heldFor)
   {
      command.AddParameter(HeldTable.TypeClosureId, heldFor.TypeClosure.Id);
      heldFor.PeerIds.ForEach(
         (peerId, index) => command.AppendCommandText($"""

                                                       INSERT {_tables.OutboxHeldTevents}
                                                                   ({HeldTable.EndpointId}, {HeldTable.TessageId}, {HeldTable.TypeClosureId})
                                                           VALUES (@HeldFor_{index}, @{HeldTable.TessageId}, @{HeldTable.TypeClosureId})

                                                       """)
                                   .AddParameter($"HeldFor_{index}", peerId.Value));
   }

   public void StoreTypeClosure(TeventTypeClosure typeClosure) =>
      _connectionFactory.UseCommand(
         command => command.SetCommandText(
                               $"""

                                INSERT INTO {_tables.OutboxHeldTeventTypeClosures} ({ClosureTable.TypeClosureId}, {ClosureTable.TypeId})
                                    SELECT @{ClosureTable.TypeClosureId}, types.Id
                                    FROM OPENJSON(@TypeIds) WITH (Id nvarchar(MAX) '$') types
                                    WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxHeldTeventTypeClosures} WHERE {ClosureTable.TypeClosureId} = @{ClosureTable.TypeClosureId})

                                """)
                            .AddParameter(ClosureTable.TypeClosureId, typeClosure.Id)
                            .AddNVarcharMaxParameter("TypeIds", JsonSerializer.Serialize(typeClosure.TypeIds))
                            .ExecuteNonQuery());

   public async Task<IReadOnlyList<string>> GetTypeClosureTypeIdsAsync(Guid typeClosureId, CancellationToken cancellationToken) =>
      await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText($"SELECT {ClosureTable.TypeId} FROM {_tables.OutboxHeldTeventTypeClosures} WHERE {ClosureTable.TypeClosureId} = @{ClosureTable.TypeClosureId}")
                               .AddParameter(ClosureTable.TypeClosureId, typeClosureId),
         reader => reader.GetString(0),
         cancellationToken).caf();

   public async Task<IReadOnlyList<(EndpointId PeerId, long Count)>> CountHeldTeventsAsync(CancellationToken cancellationToken) =>
      await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText($"SELECT {HeldTable.EndpointId}, COUNT_BIG(*) FROM {_tables.OutboxHeldTevents} GROUP BY {HeldTable.EndpointId}"),
         reader => (new EndpointId(reader.GetGuid(0)), reader.GetInt64(1)),
         cancellationToken).caf();

   public Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldTeventsAsync(EndpointId peerId, int maxCount, CancellationToken cancellationToken) =>
      ReadHeldTeventsAsync(command => command.SetCommandText(
                                                 $"""
                                                  SELECT TOP (@Most) {HeldTeventColumns}
                                                  FROM {_tables.OutboxHeldTevents} h WITH (FORCESEEK, INDEX(PK_{_tables.OutboxHeldTevents}))
                                                  {JoinTessages}
                                                  WHERE h.{HeldTable.EndpointId} = @{HeldTable.EndpointId}
                                                  """)
                                             .AddParameter(HeldTable.EndpointId, peerId.Value)
                                             .AddParameter("Most", maxCount),
                           cancellationToken);

   public Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldTeventsAmongAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
      ReadHeldTeventsAsync(command => command.SetCommandText(
                                                 $"""
                                                  SELECT {HeldTeventColumns}
                                                  FROM {TessageIdsFromJson}
                                                  {JoinHeldTevents}
                                                  {JoinTessages}
                                                  """)
                                             .AddParameter(HeldTable.EndpointId, peerId.Value)
                                             .AddNVarcharMaxParameter("Ids", SerializeTessageIds(tessageIds)),
                           cancellationToken);

   static string HeldTeventColumns => $"h.{HeldTable.TessageId}, m.{TessageTable.TypeId}, h.{HeldTable.TypeClosureId}";

   string JoinHeldTevents =>
      $"""
       INNER LOOP JOIN {_tables.OutboxHeldTevents} h WITH (FORCESEEK, INDEX(PK_{_tables.OutboxHeldTevents}))
               ON h.{HeldTable.EndpointId} = @{HeldTable.EndpointId}
              AND h.{HeldTable.TessageId} = ids.TessageId
       """;

   string JoinTessages =>
      $"""
       INNER LOOP JOIN {_tables.OutboxTessages} m WITH (FORCESEEK, INDEX(IX_{_tables.OutboxTessages}_Unique_{TessageTable.TessageId}))
               ON m.{TessageTable.TessageId} = h.{HeldTable.TessageId}
       """;

   async Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> ReadHeldTeventsAsync(Action<SqlCommand> configure, CancellationToken cancellationToken)
   {
      //The types are resolved once the reader has closed: resolving could open a second connection.
      var raw = await _connectionFactory.ReadRowsAsync(configure, reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), TypeClosureId: reader.GetGuid(2)), cancellationToken).caf();
      return [..raw.Select(row => new ITessagingSqlLayer.HeldTevent(row.TessageId, _typeIdInterner.GetTypeId(row.TypeId), row.TypeClosureId))];
   }

   public async Task DeleteHeldTeventMarksAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken)
   {
      if(tessageIds.Count == 0) return;
      await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText($"DELETE h FROM {TessageIdsFromJson} {JoinHeldTevents}")
                                       .AddParameter(HeldTable.EndpointId, peerId.Value)
                                       .AddNVarcharMaxParameter("Ids", SerializeTessageIds(tessageIds))
                                       .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }
}
