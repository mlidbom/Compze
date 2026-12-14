using Compze.Tessaging.Endpoints;
using Compze.Sql.Common._internal;
using Compze.Sql.PostgreSql._internal;
using Compze.Internals.SystemCE.LinqCE;
using Npgsql;
using NpgsqlTypes;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using Compze.TypeIdentifiers.Interning;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlOutboxSqlLayer(IPgSqlConnectionPool connectionFactory, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) : ITessagingSqlLayer.IOutboxSqlLayer
{
   readonly IPgSqlConnectionPool _connectionFactory = connectionFactory;
   readonly PgSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;
   readonly EndpointTableSet _tables = tables;

   //Each statement is a command of its own, on both paths: Npgsql sends a command's statements after the first from the thread pool,
   //so a synchronous command of several statements would wait for a free pool thread. The rows are the same, written in the same
   //transaction, in the same order.
   public IReadOnlyDictionary<EndpointId, long> SaveTessage(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      var assignedSequenceNumbers = new Dictionary<EndpointId, long>();
      foreach(var endpointId in tessageWithReceivers.ReceiverEndpointIds)
         assignedSequenceNumbers[endpointId] = _connectionFactory.UseCommand(command => (long)TheAdvanceOfTheCounterOf(command, endpointId).PrepareStatement().ExecuteScalar()!);
      _connectionFactory.UseCommand(command => TheInsertOfTheTessage(command, tessageWithReceivers, internedTypeId).PrepareStatement().ExecuteNonQuery());
      if(tessageWithReceivers.ReceiverEndpointIds.Count > 0)
         _connectionFactory.UseCommand(command => TheInsertOfTheDispatchingRows(command, tessageWithReceivers, assignedSequenceNumbers).PrepareStatement().ExecuteNonQuery());
      return assignedSequenceNumbers;
   }

   public async Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, CancellationToken cancellationToken)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      cancellationToken.ThrowIfCancellationRequested();
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      var assignedSequenceNumbers = new Dictionary<EndpointId, long>();
      foreach(var endpointId in tessageWithReceivers.ReceiverEndpointIds)
         assignedSequenceNumbers[endpointId] = await _connectionFactory.UseCommandAsync(async command => (long)(await TheAdvanceOfTheCounterOf(command, endpointId).ExecutePreparedScalarAsync(cancellationToken).caf())!, cancellationToken).caf();
      await _connectionFactory.UseCommandAsync(async command => await TheInsertOfTheTessage(command, tessageWithReceivers, internedTypeId).ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      if(tessageWithReceivers.ReceiverEndpointIds.Count > 0)
         await _connectionFactory.UseCommandAsync(async command => await TheInsertOfTheDispatchingRows(command, tessageWithReceivers, assignedSequenceNumbers).ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      return assignedSequenceNumbers;
   }

   ///<summary>The upsert that advances the counter row of the stream to <paramref name="receiverId"/> by one, answering the sequence<br/>
   /// number it assigned.</summary>
   ///<remarks>The counter row's lock, taken by this upsert inside the caller's save transaction and held to its commit, serializes the<br/>
   /// pair's commits: sequence order is commit order. Run for one receiver at a time, in <see cref="ITessagingSqlLayer.OutboxTessageWithReceivers"/>'<br/>
   /// deterministic order: the lock order that keeps concurrent saves to overlapping receiver sets deadlock-free.</remarks>
   NpgsqlCommand TheAdvanceOfTheCounterOf(NpgsqlCommand command, EndpointId receiverId) =>
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxDeliveryStreamCounters}
                              ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                      VALUES (@{CounterTable.EndpointId}, 1)
                  ON CONFLICT ({CounterTable.EndpointId})
                     DO UPDATE SET {CounterTable.LastAssignedSequenceNumber} = {_tables.OutboxDeliveryStreamCounters}.{CounterTable.LastAssignedSequenceNumber} + 1
                  RETURNING {CounterTable.LastAssignedSequenceNumber};

                  """)
             .AddParameter(CounterTable.EndpointId, receiverId.Value);

   NpgsqlCommand TheInsertOfTheTessage(NpgsqlCommand command, ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, int internedTypeId) =>
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxTessages}
                              ({TessageTable.TessageId},  {TessageTable.TypeId}, {TessageTable.SerializedTessage})
                      VALUES (@{TessageTable.TessageId}, @{TessageTable.TypeId}, @{TessageTable.SerializedTessage});

                  """)
             .AddParameter(TessageTable.TessageId, tessageWithReceivers.TessageId.Value)
             .AddParameter(TessageTable.TypeId, internedTypeId)
              //performance: Like with the tevent store, keep all framework properties out of the JSON and put it into separate columns instead. For tevents. Reuse a pre-serialized instance from the persisting to the tevent store.
             .AddMediumTextParameter(TessageTable.SerializedTessage, tessageWithReceivers.SerializedTessage);

   ///<summary>One insert of a dispatching row for each receiver, at the sequence number <paramref name="assignedSequenceNumbers"/> holds<br/>
   /// for it. The number of rows varies with the receivers, but seldom enough for preparing the statement to pay.</summary>
   NpgsqlCommand TheInsertOfTheDispatchingRows(NpgsqlCommand command, ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, IReadOnlyDictionary<EndpointId, long> assignedSequenceNumbers)
   {
      var rows = tessageWithReceivers.ReceiverEndpointIds.Select((_, index) => $"(@{DispatchingTable.TessageId}, @{DispatchingTable.EndpointId}_{index}, @{DispatchingTable.DeliveryStreamSequenceNumber}_{index}, @{DispatchingTable.IsReceived})");
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxTessageDispatching}
                              ({DispatchingTable.TessageId}, {DispatchingTable.EndpointId}, {DispatchingTable.DeliveryStreamSequenceNumber}, {DispatchingTable.IsReceived})
                      VALUES {string.Join(", ", rows)};

                  """)
             .AddParameter(DispatchingTable.TessageId, tessageWithReceivers.TessageId.Value)
             .AddParameter(DispatchingTable.IsReceived, NpgsqlDbType.Boolean, false);
      tessageWithReceivers.ReceiverEndpointIds.ForEach((endpointId, index) => command.AddParameter($"{DispatchingTable.EndpointId}_{index}", endpointId.Value)
                                                                                    .AddParameter($"{DispatchingTable.DeliveryStreamSequenceNumber}_{index}", assignedSequenceNumbers[endpointId]));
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
                          AND NOT ({DispatchingTable.IsStranded} = true AND {DispatchingTable.IsReceived} = false); -- An unreceived stranded row awaits explicit resolution and will never reach the receiver.

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecutePreparedScalarAsync(cancellationToken).caf())!, cancellationToken).caf();

   public async Task<ITessagingSqlLayer.MarkAsReceivedResult> MarkAsReceivedAsync(TessageId tessageId, EndpointId endpointId)
   {
      var affectedRows = await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxTessageDispatching}
                            SET {DispatchingTable.IsReceived} = true
                        WHERE {DispatchingTable.TessageId} = @{DispatchingTable.TessageId}
                            AND {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.IsReceived} = false;

                        """)
                   .AddParameter(DispatchingTable.TessageId, tessageId.Value)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value)
                   .ExecutePreparedNonQueryAsync().caf()).caf();

      return affectedRows == 1
                ? ITessagingSqlLayer.MarkAsReceivedResult.Initial
                : ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked;
   }

   public async Task<bool> RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxTessageDispatching}
                            SET {DispatchingTable.IsReceived} = true
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.DeliveryStreamSequenceNumber} = @{DispatchingTable.DeliveryStreamSequenceNumber}
                            AND {DispatchingTable.IsStranded} = true
                            AND {DispatchingTable.IsReceived} = false;

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

      //Read rather than counted from the update: an earlier call may have recorded it, which the update then leaves as it is.
      var recordedAsReceived = await _connectionFactory.UseCommandAsync(
         async command => Convert.ToInt64(await command
                   .SetCommandText(
                       $"""

                        SELECT COUNT(*)
                        FROM {_tables.OutboxTessageDispatching}
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.DeliveryStreamSequenceNumber} = @{DispatchingTable.DeliveryStreamSequenceNumber}
                            AND {DispatchingTable.IsStranded} = true
                            AND {DispatchingTable.IsReceived} = true;

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecutePreparedScalarAsync(cancellationToken).caf(), System.Globalization.CultureInfo.InvariantCulture), cancellationToken).caf();
      return recordedAsReceived == 1;
   }

   public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId endpointId, string failureReason, CancellationToken cancellationToken)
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
                            AND {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId};

                        """)
                   .AddParameter(DispatchingTable.TessageId, tessageId.Value)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value)
                   .AddTimestampWithTimeZone(DispatchingTable.LastAttemptTime, DateTime.UtcNow)
                   .AddMediumTextParameter(DispatchingTable.FailureReason, failureReason)
                   .ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken)
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      var raw = await _connectionFactory.ReadRowsAsync(
         async command =>
         {
            await command
               .SetCommandText(
                   $"""

                    SELECT m.{TessageTable.TessageId},
                           d.{DispatchingTable.DeliveryStreamSequenceNumber},
                           m.{TessageTable.TypeId},
                           m.{TessageTable.SerializedTessage}
                    FROM {_tables.OutboxTessages} m
                    INNER JOIN {_tables.OutboxTessageDispatching} d ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                    WHERE d.{DispatchingTable.IsReceived} = false
                      AND d.{DispatchingTable.IsStranded} = false -- A stranded tessage awaits explicit resolution (dev_docs/WIP/peer-administration.md), never delivery.
                      AND d.{DispatchingTable.EndpointId} = @endpointId
                    ORDER BY d.{DispatchingTable.DeliveryStreamSequenceNumber}; -- The pair's stream order, which is commit order: recovery re-establishes in-order delivery.

                    """)
               .AddParameter("endpointId", endpointId.Value)
               .PrepareStatementAsync(cancellationToken).caf();
         },
         reader => (TessageId: new TessageId(reader.GetGuid(0)), SequenceNumber: reader.GetInt64(1), TypeId: reader.GetInt32(2), Body: reader.GetString(3)),
         cancellationToken).caf();

      return [..raw.Select(row => new ITessagingSqlLayer.UndeliveredTessage(
                              tessageId: row.TessageId,
                              deliveryStreamSequenceNumber: row.SequenceNumber,
                              typeId: _typeIdInterner.GetTypeId(row.TypeId),
                              serializedTessage: row.Body))];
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
                       SET {DispatchingTable.IsStranded} = true
                   WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                     AND {DispatchingTable.TessageId} IN ( {TessageIdParameterList(tessageIds.Count)} )
                     AND {DispatchingTable.IsReceived} = false; -- Received between the reconciliation read and this statement: delivered before the shrink took effect, nothing to strand.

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
