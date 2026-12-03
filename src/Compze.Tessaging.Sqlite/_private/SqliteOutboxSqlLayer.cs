using Compze.Tessaging.Endpoints;
using Microsoft.Data.Sqlite;
using Compze.Sql.Common._internal;
using Compze.Sql.Sqlite._internal;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._internal.SqlLayer;
using Compze.TypeIdentifiers.Interning;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.Sqlite._private;

partial class SqliteOutboxSqlLayer(ISqliteConnectionPool connectionFactory, SqliteSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) : ITessagingSqlLayer.IOutboxSqlLayer
{
   readonly ISqliteConnectionPool _connectionFactory = connectionFactory;
   readonly SqliteSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;
   readonly EndpointTableSet _tables = tables;

   public IReadOnlyDictionary<EndpointId, long> SaveTessage(ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(tessageWithReceivers.TypeId);
      var assignedSequenceNumbers = new Dictionary<EndpointId, long>();
      foreach(var endpointId in tessageWithReceivers.ReceiverEndpointIds)
         assignedSequenceNumbers[endpointId] = (long)_connectionFactory.UseCommand(command => TheAdvanceOfTheCounterOf(command, endpointId).ExecuteScalar())!;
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
         assignedSequenceNumbers[endpointId] = (long)(await _connectionFactory.UseCommandAsync(async command => await TheAdvanceOfTheCounterOf(command, endpointId).ExecuteScalarAsync(cancellationToken).caf(), cancellationToken).caf())!;
      await _connectionFactory.UseCommandAsync(async command => await TheInsertOfTheTessageAndItsDispatchingRows(command, tessageWithReceivers, internedTypeId, assignedSequenceNumbers).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      return assignedSequenceNumbers;
   }

   ///<summary>The upsert that advances the counter row of the stream to <paramref name="receiverId"/> by one, answering the sequence<br/>
   /// number it assigned.</summary>
   ///<remarks>The pair's commits serialize on SQLite's per-database write lock rather than on the counter row, but the effect is the<br/>
   /// same: sequence order is commit order. Run for one receiver at a time, in<br/>
   /// <see cref="ITessagingSqlLayer.OutboxTessageWithReceivers"/>' deterministic order, matching the server engines' counter-row lock<br/>
   /// order.</remarks>
   SqliteCommand TheAdvanceOfTheCounterOf(SqliteCommand command, EndpointId receiverId) =>
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.OutboxDeliveryStreamCounters}
                              ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                      VALUES (@{CounterTable.EndpointId}, 1)
                  ON CONFLICT ({CounterTable.EndpointId})
                     DO UPDATE SET {CounterTable.LastAssignedSequenceNumber} = {CounterTable.LastAssignedSequenceNumber} + 1
                  RETURNING {CounterTable.LastAssignedSequenceNumber};

                  """)
             .AddMediumTextParameter(CounterTable.EndpointId, receiverId.ToString());

   ///<summary>The insert of the tessage row, and of one dispatching row for each receiver, at the sequence number<br/>
   /// <paramref name="assignedSequenceNumbers"/> holds for it.</summary>
   SqliteCommand TheInsertOfTheTessageAndItsDispatchingRows(SqliteCommand command, ITessagingSqlLayer.OutboxTessageWithReceivers tessageWithReceivers, int internedTypeId, IReadOnlyDictionary<EndpointId, long> assignedSequenceNumbers)
   {
      command
        .SetCommandText(
            $"""

             INSERT INTO {_tables.OutboxTessages}
                         ({TessageTable.TessageId},  {TessageTable.TypeId}, {TessageTable.SerializedTessage})
                 VALUES (@{TessageTable.TessageId}, @{TessageTable.TypeId}, @{TessageTable.SerializedTessage});

             """)
        .AddMediumTextParameter(TessageTable.TessageId, tessageWithReceivers.TessageId.ToString())
        .AddParameter(TessageTable.TypeId, internedTypeId)
        .AddMediumTextParameter(TessageTable.SerializedTessage, tessageWithReceivers.SerializedTessage)
        .AddParameter(DispatchingTable.IsReceived, 0);

      tessageWithReceivers.ReceiverEndpointIds.ForEach(
         (endpointId, index)
            => command.AppendCommandText($"""

                                          INSERT INTO {_tables.OutboxTessageDispatching}
                                                      ({DispatchingTable.TessageId},  {DispatchingTable.EndpointId},          {DispatchingTable.DeliveryStreamSequenceNumber},          {DispatchingTable.IsReceived})
                                              VALUES (@{DispatchingTable.TessageId}, @{DispatchingTable.EndpointId}_{index}, @{DispatchingTable.DeliveryStreamSequenceNumber}_{index}, @{DispatchingTable.IsReceived});

                                          """)
                      .AddMediumTextParameter($"{DispatchingTable.EndpointId}_{index}", endpointId.ToString())
                      .AddParameter($"{DispatchingTable.DeliveryStreamSequenceNumber}_{index}", assignedSequenceNumbers[endpointId]));
      return command;
   }

   public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
      await _connectionFactory.UseReadOnlyCommandAsync(
         async command => (long)(await command
                   .SetCommandText(
                       $"""

                        SELECT COALESCE(MAX({DispatchingTable.DeliveryStreamSequenceNumber}), 0)
                        FROM {_tables.OutboxTessageDispatching}
                        WHERE {DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                          AND {DispatchingTable.DeliveryStreamSequenceNumber} < @{DispatchingTable.DeliveryStreamSequenceNumber}
                          AND NOT ({DispatchingTable.IsStranded} = 1 AND {DispatchingTable.IsReceived} = 0) --An unreceived stranded row awaits explicit resolution and will never reach the receiver.

                        """)
                   .AddMediumTextParameter(DispatchingTable.EndpointId, receiverId.ToString())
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
                   .AddMediumTextParameter(DispatchingTable.TessageId, tessageId.ToString())
                   .AddMediumTextParameter(DispatchingTable.EndpointId, endpointId.ToString())
                   .ExecuteNonQueryAsync().caf()).caf();

      return affectedRows == 1
                ? ITessagingSqlLayer.MarkAsReceivedResult.Initial
                : ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked;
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
                   .AddMediumTextParameter(DispatchingTable.TessageId, tessageId.ToString())
                   .AddMediumTextParameter(DispatchingTable.EndpointId, endpointId.ToString())
                   .AddMediumTextParameter(DispatchingTable.LastAttemptTime, DateTime.UtcNow.ToString("O"))
                   .AddMediumTextParameter(DispatchingTable.FailureReason, failureReason)
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken)
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      var raw = await _connectionFactory.UseReadOnlyCommandAsync(
         async command =>
         {
            var rows = new List<(TessageId TessageId, long SequenceNumber, int TypeId, string Body)>();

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
                      AND d.{DispatchingTable.IsStranded} = 0 --A stranded tessage awaits explicit resolution (dev_docs/WIP/peer-administration.md), never delivery.
                      AND d.{DispatchingTable.EndpointId} = @endpointId
                    ORDER BY d.{DispatchingTable.DeliveryStreamSequenceNumber} --The pair's stream order, which is commit order: recovery re-establishes in-order delivery.

                    """)
               .AddMediumTextParameter("endpointId", endpointId.ToString());

            var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync(cancellationToken).caf())
            {
               rows.Add((new TessageId(reader.GetGuidFromString(0)),
                         reader.GetInt64(1),
                         reader.GetInt32(2),
                         reader.GetString(3)));
            }

            return rows;
         }, cancellationToken).caf();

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
                     AND {DispatchingTable.IsReceived} = 0 --Received between the reconciliation read and this statement: delivered before the shrink took effect, nothing to strand.

                   """)
              .AddMediumTextParameter(DispatchingTable.EndpointId, endpointId.ToString());
            tessageIds.ForEach((tessageId, index) => command.AddMediumTextParameter($"{DispatchingTable.TessageId}_{index}", tessageId.ToString()));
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
