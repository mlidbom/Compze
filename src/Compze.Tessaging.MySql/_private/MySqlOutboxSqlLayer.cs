using Compze.Tessaging.Endpoints;
using MySqlConnector;
using Compze.Sql.Common._internal;
using Compze.Sql.MySql._internal;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Threading.Tasks;
using Compze.Tessaging._internal.SqlLayer;
using Compze.TypeIdentifiers.Interning;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

partial class MySqlOutboxSqlLayer(IMySqlConnectionPool connectionFactory, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) : ITessagingSqlLayer.IOutboxSqlLayer
{
   readonly IMySqlConnectionPool _connectionFactory = connectionFactory;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;
   readonly EndpointTableSet _tables = tables;

   public IReadOnlyDictionary<EndpointId, long> SaveTessage(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      var assignedSequenceNumbers = new Dictionary<EndpointId, long>();
      foreach(var endpointId in tessageWithReceivers.ReceiverEndpointIds)
      {
         _connectionFactory.UseCommand(command => TheAdvanceOfTheCounterOf(command, endpointId).ExecuteNonQuery());
         assignedSequenceNumbers[endpointId] = _connectionFactory.UseCommand(command => (long)TheReadOfTheCounterOf(command, endpointId).ExecuteScalar()!);
      }
      _connectionFactory.UseCommand(command => TheInsertOfTheTessageAndItsDispatchingRows(command, tessageWithReceivers, internedTypeId, assignedSequenceNumbers).ExecuteNonQuery());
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
      {
         await _connectionFactory.UseCommandAsync(async command => await TheAdvanceOfTheCounterOf(command, endpointId).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
         assignedSequenceNumbers[endpointId] = await _connectionFactory.UseCommandAsync(async command => (long)(await TheReadOfTheCounterOf(command, endpointId).ExecuteScalarAsync(cancellationToken).caf())!, cancellationToken).caf();
      }
      await _connectionFactory.UseCommandAsync(async command => await TheInsertOfTheTessageAndItsDispatchingRows(command, tessageWithReceivers, internedTypeId, assignedSequenceNumbers).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      return assignedSequenceNumbers;
   }

   ///<summary>The upsert that advances the counter row of the stream to <paramref name="receiverId"/> by one.</summary>
   ///<remarks>The counter row's lock, taken by this upsert inside the caller's save transaction and held to its commit, serializes the<br/>
   /// pair's commits: sequence order is commit order. Run for one receiver at a time, in<br/>
   /// <see cref="ITessagingSqlLayer.OutboxTessageWithReceivers"/>' deterministic order: the lock order that keeps concurrent saves to<br/>
   /// overlapping receiver sets deadlock-free.</remarks>
   MySqlCommand TheAdvanceOfTheCounterOf(MySqlCommand command, EndpointId receiverId) =>
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxDeliveryStreamCounters}
                              ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                      VALUES (@{CounterTable.EndpointId}, 1)
                  ON DUPLICATE KEY UPDATE {CounterTable.LastAssignedSequenceNumber} = {CounterTable.LastAssignedSequenceNumber} + 1;

                  """)
             .AddParameter(CounterTable.EndpointId, receiverId.Value);

   ///<summary>The read of the sequence number the advance just assigned, on the same transaction-affine connection: the row is ours<br/>
   /// until commit, so the upsert's lock guarantees the value read is the one just assigned.</summary>
   MySqlCommand TheReadOfTheCounterOf(MySqlCommand command, EndpointId receiverId) =>
      command.SetCommandText(
                 $"""

                  SELECT {CounterTable.LastAssignedSequenceNumber}
                  FROM {_tables.OutboxDeliveryStreamCounters}
                  WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};

                  """)
             .AddParameter(CounterTable.EndpointId, receiverId.Value);

   ///<summary>The insert of the tessage row, and of one dispatching row for each receiver, at the sequence number<br/>
   /// <paramref name="assignedSequenceNumbers"/> holds for it.</summary>
   MySqlCommand TheInsertOfTheTessageAndItsDispatchingRows(MySqlCommand command, ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, int internedTypeId, IReadOnlyDictionary<EndpointId, long> assignedSequenceNumbers)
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
         //performance: Like with the tevent store, keep all framework properties out of the JSON and put it into separate columns instead. For tevents. Reuse a pre-serialized instance from the persisting to the tevent store.
        .AddMediumTextParameter(TessageTable.SerializedTessage, tessageWithReceivers.SerializedTessage)
        .AddParameter(DispatchingTable.IsReceived, 0);

      tessageWithReceivers.ReceiverEndpointIds.ForEach(
         (endpointId, index)
            => command.AppendCommandText($"""

                                          INSERT {_tables.OutboxTessageDispatching}
                                                      ({DispatchingTable.TessageId},  {DispatchingTable.EndpointId},          {DispatchingTable.DeliveryStreamSequenceNumber},          {DispatchingTable.IsReceived})
                                              VALUES (@{DispatchingTable.TessageId}, @{DispatchingTable.EndpointId}_{index}, @{DispatchingTable.DeliveryStreamSequenceNumber}_{index}, @{DispatchingTable.IsReceived});

                                          """)
                      .AddParameter($"{DispatchingTable.EndpointId}_{index}", endpointId.Value)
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
                          AND NOT ({DispatchingTable.IsStranded} = 1 AND {DispatchingTable.IsReceived} = 0) -- An unreceived stranded row awaits explicit resolution and will never reach the receiver.

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecuteScalarAsync(cancellationToken).caf())!, cancellationToken).caf();

   public async Task<ITessagingSqlLayer.MarkAsReceivedResult> MarkAsReceivedAsync(TessageId tessageId, EndpointId endpointId)
   {
      var affectedRows = await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxTessageDispatching}
                            SET {DispatchingTable.IsReceived} = 1
                        WHERE {DispatchingTable.TessageId} = @{DispatchingTable.TessageId}
                            AND {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.IsReceived} = 0

                        """)
                   .AddParameter(DispatchingTable.TessageId, tessageId.Value)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value)
                   .ExecuteNonQueryAsync().caf()).caf();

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
      var recordedAsReceived = await _connectionFactory.UseCommandAsync(
         async command => Convert.ToInt64(await command
                   .SetCommandText(
                       $"""

                        SELECT COUNT(*)
                        FROM {_tables.OutboxTessageDispatching}
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                            AND {DispatchingTable.DeliveryStreamSequenceNumber} = @{DispatchingTable.DeliveryStreamSequenceNumber}
                            AND {DispatchingTable.IsStranded} = 1
                            AND {DispatchingTable.IsReceived} = 1;

                        """)
                   .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                   .AddParameter(DispatchingTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .ExecuteScalarAsync(cancellationToken).caf(), System.Globalization.CultureInfo.InvariantCulture), cancellationToken).caf();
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
                            AND {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}

                        """)
                   .AddParameter(DispatchingTable.TessageId, tessageId.Value)
                   .AddParameter(DispatchingTable.EndpointId, endpointId.Value)
                   .AddDateTime2Parameter(DispatchingTable.LastAttemptTime, DateTime.UtcNow)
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
                      AND d.{DispatchingTable.IsStranded} = 0 -- A stranded tessage awaits explicit resolution (dev_docs/WIP/peer-administration.md), never delivery.
                      AND d.{DispatchingTable.EndpointId} = @endpointId
                    ORDER BY d.{DispatchingTable.DeliveryStreamSequenceNumber} -- The pair's stream order, which is commit order: recovery re-establishes in-order delivery.

                    """)
               .AddParameter("endpointId", endpointId.Value);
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
