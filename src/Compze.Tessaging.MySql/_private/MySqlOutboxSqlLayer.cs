using System.Globalization;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;
using MySqlConnector;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Internals.TypeIdentifiers.Interning;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using HeldTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

partial class MySqlOutboxSqlLayer(IMySqlConnectionPool connectionFactory, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, DeletionSqlDialect dialect, EndpointTableSet tables) : ITessagingSqlLayer.IOutboxSqlLayer
{
   readonly IMySqlConnectionPool _connectionFactory = connectionFactory;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;
   readonly StoredTypes _storedTypes = storedTypes;
   readonly EndpointTableSet _tables = tables;
   readonly UndeliveredTessagesOfGoneTypesSql _goneTypesSql = new(tables, dialect);

   public void SaveTessage(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      _connectionFactory.UseCommand(command => ConfigureTessageAndDispatchInsertCommand(command, tessageWithReceivers, internedTypeId).ExecuteNonQuery());
   }

   public async Task SaveTessageAsync(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, CancellationToken cancellationToken)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      cancellationToken.ThrowIfCancellationRequested();
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      await _connectionFactory.UseCommandAsync(async command => await ConfigureTessageAndDispatchInsertCommand(command, tessageWithReceivers, internedTypeId).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   ///<summary>The insert of the tessage row, and of one dispatching row for each receiver, with no sequence number: the outbox's<br/>
   /// numbering numbers it once it is committed.</summary>
   MySqlCommand ConfigureTessageAndDispatchInsertCommand(MySqlCommand command, ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, int internedTypeId)
   {
      command
        .SetCommandText(
            $"""

             INSERT {_tables.OutboxTessages}
                         ({TessageTable.TessageId},  {TessageTable.TypeId}, {TessageTable.SerializedTessage})
                 VALUES (@{TessageTable.TessageId}, @{TessageTable.TypeId}, @{TessageTable.SerializedTessage});

             """)
        .AddParameter(TessageTable.TessageId, tessageWithReceivers.TessageId.Value)
        .AddParameter(TessageTable.TypeId, internedTypeId)
        .AddMediumTextParameter(TessageTable.SerializedTessage, tessageWithReceivers.SerializedTessage)
        .AddParameter(DispatchingTable.IsReceived, 0);

      tessageWithReceivers.ReceiverEndpointIds.ForEach(
         (endpointId, index)
            => command.AppendCommandText($"""

                                          INSERT {_tables.OutboxTessageDispatching}
                                                      ({DispatchingTable.TessageId},  {DispatchingTable.EndpointId},          {DispatchingTable.IsReceived})
                                              VALUES (@{DispatchingTable.TessageId}, @{DispatchingTable.EndpointId}_{index}, @{DispatchingTable.IsReceived});

                                          """)
                      .AddParameter($"{DispatchingTable.EndpointId}_{index}", endpointId.Value));
      if(tessageWithReceivers.HeldFor is {} heldFor) AppendHeldTeventInserts(command, heldFor);
      return command;
   }

   public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(
         async command => (long)(await command
                   .SetCommandText(
                       $"""

                        SELECT COALESCE(MAX({DispatchingTable.DeliveryStreamSequenceNumber}), 0)
                        FROM {_tables.OutboxTessageDispatching}
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                          AND {DispatchingTable.DeliveryStreamSequenceNumber} < @{DispatchingTable.DeliveryStreamSequenceNumber}
                          AND NOT ({DispatchingTable.IsStranded} = 1 AND {DispatchingTable.IsReceived} = 0) -- An unreceived stranded row awaits explicit resolution and will never reach the receiver.

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecuteScalarAsync(cancellationToken).caf())!, cancellationToken).caf();

   public async Task<int> MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId endpointId) =>
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            //An IN list can scan the receiver's index, locking even the unnumbered rows a round is updating.
            //Drive one lookup of the whole primary key per acknowledged id, in the batch's order.
            var ids = Enumerable.Range(0, tessageIds.Count).Select(index => $"SELECT @{DispatchingTable.TessageId}_{index} AS TessageId");
            command.SetCommandText(
                       $"""
                        UPDATE ({string.Join(" UNION ALL ", ids)}) AS batch
                        STRAIGHT_JOIN {_tables.OutboxTessageDispatching} AS d FORCE INDEX (PRIMARY)
                                   ON d.{DispatchingTable.TessageId} = batch.TessageId
                                  AND d.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            SET d.{DispatchingTable.IsReceived} = 1
                        WHERE d.{DispatchingTable.IsReceived} = 0
                          AND d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NOT NULL
                        """)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value);
            tessageIds.ForEach((tessageId, index) => command.AddParameter($"{DispatchingTable.TessageId}_{index}", tessageId.Value));
            return await command.ExecuteNonQueryAsync().caf();
         }).caf();

   public async Task<IReadOnlyList<TessageId>> GetDeletableReceivedTessageIdsAsync(EndpointId receiverId, int maxCount, CancellationToken cancellationToken) =>
      await _connectionFactory.ReadRowsAsync(
         command =>
         {
            command.SetCommandText(
                       $"""

                        SELECT d.{DispatchingTable.TessageId}
                        FROM {_tables.OutboxTessageDispatching} d
                        WHERE d.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                          AND d.{DispatchingTable.IsReceived} = 1
                          AND d.{DispatchingTable.IsStranded} = 0
                          AND d.{DispatchingTable.DeliveryStreamSequenceNumber} < ({StreamFloorQuery})
                        ORDER BY d.{DispatchingTable.DeliveryStreamSequenceNumber}
                        LIMIT @Most

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter("Most", maxCount);
         },
         reader => new TessageId(reader.GetGuid(0)),
         cancellationToken).caf();

   ///<summary>The pair's floor, as <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeletableReceivedTessageIdsAsync"/> says:<br/>
   /// its last received sequence number below its first unreceived one that isn't stranded. Null when nothing below that one is received.</summary>
   string StreamFloorQuery =>
      $"""
       SELECT MAX(received.{DispatchingTable.DeliveryStreamSequenceNumber})
       FROM {_tables.OutboxTessageDispatching} received
       WHERE received.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
         AND received.{DispatchingTable.IsReceived} = 1
         AND received.{DispatchingTable.DeliveryStreamSequenceNumber} < COALESCE((SELECT MIN(unreceived.{DispatchingTable.DeliveryStreamSequenceNumber})
                                                                              FROM {_tables.OutboxTessageDispatching} unreceived
                                                                              WHERE unreceived.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                                                                                AND unreceived.{DispatchingTable.IsReceived} = 0
                                                                                AND unreceived.{DispatchingTable.IsStranded} = 0
                                                                                AND unreceived.{DispatchingTable.DeliveryStreamSequenceNumber} IS NOT NULL),
                                                                             9223372036854775807)
       """;

   //An IN list can scan the receiver's index, locking even the unnumbered rows a round is updating, as in MarkAsReceivedAsync.
   //Each statement drives one lookup of a whole unique key per id, in the order of the ids.
   public Task DeleteReceivedTessagesAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
      DeleteTessagesAsync(receiverId, tessageIds, $"d.{DispatchingTable.IsReceived} = 1 AND d.{DispatchingTable.IsStranded} = 0", cancellationToken);

   public Task DeleteUndeliveredTessagesAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
      DeleteTessagesAsync(receiverId, tessageIds, $"d.{DispatchingTable.IsReceived} = 0", cancellationToken);

   ///<summary>Deletes those of the dispatching rows <c>d</c> of <paramref name="tessageIds"/> to <paramref name="receiverId"/> that meet<br/>
   /// <paramref name="condition"/>, and each of the tessages that then has no dispatching row.</summary>
   async Task DeleteTessagesAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, string condition, CancellationToken cancellationToken)
   {
      if(tessageIds.Count == 0) return;
      var ordered = tessageIds.OrderBy(it => it.Value).ToList();
      var batch = $"({string.Join(" UNION ALL ", Enumerable.Range(0, ordered.Count).Select(index => $"SELECT @{DispatchingTable.TessageId}_{index} AS TessageId"))}) AS batch";
      var byTessageId = $"IX_{_tables.OutboxTessages}_Unique_{TessageTable.TessageId}";
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command.SetCommandText(
                       $"""

                        SELECT m.{TessageTable.TessageId}
                        FROM {batch}
                        STRAIGHT_JOIN {_tables.OutboxTessages} AS m FORCE INDEX ({byTessageId}) ON m.{TessageTable.TessageId} = batch.TessageId
                        FOR UPDATE OF m;

                        DELETE d
                        FROM {batch}
                        STRAIGHT_JOIN {_tables.OutboxTessageDispatching} AS d FORCE INDEX (PRIMARY)
                                   ON d.{DispatchingTable.TessageId} = batch.TessageId
                                  AND d.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                        WHERE {condition};

                        DELETE m
                        FROM {batch}
                        STRAIGHT_JOIN {_tables.OutboxTessages} AS m FORCE INDEX ({byTessageId}) ON m.{TessageTable.TessageId} = batch.TessageId
                        WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxTessageDispatching} AS d WHERE d.{DispatchingTable.TessageId} = m.{TessageTable.TessageId});

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value);
            ordered.ForEach((tessageId, index) => command.AddParameter($"{DispatchingTable.TessageId}_{index}", tessageId.Value));
            return await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }, cancellationToken).caf();
   }

   public async Task<bool> TryMarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxTessageDispatching}
                            SET {DispatchingTable.IsReceived} = 1
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.DeliveryStreamSequenceNumber} = @{DispatchingTable.DeliveryStreamSequenceNumber}
                            AND {DispatchingTable.IsStranded} = 1
                            AND {DispatchingTable.IsReceived} = 0;

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

      //Read rather than counted from the update: an earlier call may have recorded it, which the update then leaves as it is.
      var (tessages, recordedTessages) = (await _connectionFactory.ReadRowsAsync(
         command =>
         {
            command.SetCommandText(
                       $"""

                        SELECT COUNT(*),
                               COUNT(CASE WHEN {DispatchingTable.IsStranded} = 1 AND {DispatchingTable.IsReceived} = 1 THEN 1 END)
                        FROM {_tables.OutboxTessageDispatching}
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.DeliveryStreamSequenceNumber} = @{DispatchingTable.DeliveryStreamSequenceNumber};

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber);
         },
         reader => (Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture), Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture)),
         cancellationToken).caf()).Single();
      if(tessages == 0) return false;
      Contract.State.Assert(recordedTessages == 1, $"The tessage at sequence number {sequenceNumber} of the delivery stream to endpoint {receiverId.Value} isn't stranded, so its receipt can't be recorded as that of a stranded tessage.");
      return true;
   }

   public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId endpointId, string failureReason, DateTime lastAttemptUtc, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxTessageDispatching} 
                            SET {DispatchingTable.RetryCount} = {DispatchingTable.RetryCount} + 1,
                                {DispatchingTable.LastAttemptTime} = @{DispatchingTable.LastAttemptTime},
                                {DispatchingTable.FailureReason} = @{DispatchingTable.FailureReason}
                        WHERE {DispatchingTable.TessageId} = @{DispatchingTable.TessageId}
                            AND {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}

                        """)
                   .AddParameter(DispatchingTable.TessageId, tessageId.Value)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value)
                   .AddDateTime2Parameter(DispatchingTable.LastAttemptTime, lastAttemptUtc)
                   .AddMediumTextParameter(DispatchingTable.FailureReason, failureReason)
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken)
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      var raw = await _connectionFactory.ReadRowsAsync(
         command =>
         {
            command
               .SetCommandText(
                   $"""

                    SELECT m.{TessageTable.TessageId},
                           d.{DispatchingTable.DeliveryStreamSequenceNumber},
                           m.{TessageTable.TypeId},
                           m.{TessageTable.SerializedTessage}
                    FROM {_tables.OutboxTessages} m
                    INNER JOIN {_tables.OutboxTessageDispatching} d ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                    WHERE d.{DispatchingTable.IsReceived} = 0
                      AND d.{DispatchingTable.IsStranded} = 0 -- A stranded tessage awaits explicit resolution (Tessaging's dev_docs/peers.md), never delivery.
                      AND d.{DispatchingTable.EndpointId} = @endpointId
                      AND NOT EXISTS (SELECT 1 FROM {_tables.OutboxHeldTevents} h WHERE h.{HeldTable.EndpointId} = d.{DispatchingTable.EndpointId} AND h.{HeldTable.TessageId} = d.{DispatchingTable.TessageId}) -- A held tevent isn't bound to the endpoint.
                    ORDER BY d.{DispatchingTable.DeliveryStreamSequenceNumber} -- The pair's stream order: recovery re-establishes in-order delivery. A row yet to be numbered has no place in it yet.

                    """)
               .AddParameter("endpointId", endpointId.Value);
         },
         reader => (TessageId: new TessageId(reader.GetGuid(0)), SequenceNumber: reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1), TypeId: reader.GetInt32(2), Body: reader.GetString(3)),
         cancellationToken).caf();

      return [..raw.Select(row => new ITessagingSqlLayer.UndeliveredTessage(
                              tessageId: row.TessageId,
                              deliveryStreamSequenceNumber: row.SequenceNumber,
                              typeId: _typeIdInterner.GetTypeId(row.TypeId),
                              serializedTessage: row.Body))];
   }

   public async Task<UndeliveredTessagesOfGoneTypes> GetUndeliveredTessagesOfGoneTypesAsync(CancellationToken cancellationToken)
   {
      //The types are resolved once the reader has closed: resolving could open a second connection.
      var internedTypeIds = await _connectionFactory.ReadRowsAsync(command => command.SetCommandText(_goneTypesSql.InternedTypeIdsQuery), reader => reader.GetInt32(0), cancellationToken).caf();
      var goneTypes = _storedTypes.FindGoneTypes(internedTypeIds);
      if(goneTypes.Count == 0) return UndeliveredTessagesOfGoneTypes.None;

      var counts = await _connectionFactory.ReadRowsAsync(command => command.SetCommandText(_goneTypesSql.UndeliveredTessageCountsQuery(goneTypes)), UndeliveredTessagesOfGoneTypesSql.ReadUndeliveredTessageCount, cancellationToken).caf();
      return UndeliveredTessagesOfGoneTypes.Create(goneTypes, counts, _goneTypesSql);
   }

   public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken)
   {
      if(tessageIds.Count == 0) return;
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command
              .SetCommandText(
                  $"""

                   UPDATE {_tables.OutboxTessageDispatching}
                       SET {DispatchingTable.IsStranded} = 1
                   WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                     AND {DispatchingTable.TessageId} IN ( {TessageIdParameterList(tessageIds.Count)} )
                     AND {DispatchingTable.IsReceived} = 0 -- Received between the reconciliation read and this statement: delivered before the shrink took effect, nothing to strand.

                   """)
              .AddParameter(DispatchingTable.EndpointId, endpointId.Value);
            tessageIds.ForEach((tessageId, index) => command.AddParameter($"{DispatchingTable.TessageId}_{index}", tessageId.Value));
            return await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }, cancellationToken).caf();
   }

   static string TessageIdParameterList(int tessageIdCount) =>
      string.Join(", ", Enumerable.Range(0, tessageIdCount).Select(index => $"@{DispatchingTable.TessageId}_{index}"));

   public Task InitAsync()
   {
      _schemaManager.EnsureSchemaInitialized();
      return Task.CompletedTask;
   }
}
