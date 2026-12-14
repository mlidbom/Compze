using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

//wip: the numbering of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
//   on its branch. A prototype, not for main.
partial class MsSqlOutboxSqlLayer
{
   ///<remarks>UPDLOCK+HOLDLOCK serializes racing first numberings of the same receiver on the not-yet-existing row's range, as the<br/>
   /// endpoint catalog's TryInsertEntryAsync does, and the row's update lock is held to the end of the transaction.</remarks>
   public async Task<long> LockTheCounterOfAsync(EndpointId receiverId, CancellationToken cancellationToken) =>
      (long)(await _connectionFactory.UseCommandAsync(
                async command => await command.SetCommandText(
                                                 $"""

                                                  DECLARE @last bigint;
                                                  SELECT @last = {CounterTable.LastAssignedSequenceNumber}
                                                  FROM {_tables.OutboxDeliveryStreamCounters} WITH (UPDLOCK, HOLDLOCK)
                                                  WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};
                                                  IF @last IS NULL
                                                  BEGIN
                                                      INSERT INTO {_tables.OutboxDeliveryStreamCounters} ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                                                           VALUES (@{CounterTable.EndpointId}, 0);
                                                      SET @last = 0;
                                                  END
                                                  SELECT @last;

                                                  """)
                                              .AddParameter(CounterTable.EndpointId, receiverId.Value)
                                              .ExecuteCancellableScalarAsync(cancellationToken).caf(), cancellationToken).caf())!;

   public async Task<bool> TryLockTheCounterOfAsync(EndpointId receiverId, CancellationToken cancellationToken) =>
      null != await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText(
                                          $"""

                                           SELECT 1 FROM {_tables.OutboxDeliveryStreamCounters} WITH (UPDLOCK, ROWLOCK, READPAST) WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};

                                           """)
                                       .AddParameter(CounterTable.EndpointId, receiverId.Value)
                                       .ExecuteCancellableScalarAsync(cancellationToken).caf(), cancellationToken).caf();

   ///<remarks>A locking read, whether the database reads committed from snapshots or not: it waits for a row whose commit is in doubt.</remarks>
   public async Task<long> GetTheBoundOfTheUnnumberedAsync(CancellationToken cancellationToken) =>
      Convert.ToInt64(await _connectionFactory.UseCommandAsync(
                         async command => await command.SetCommandText(
                                                          $"""

                                                           SELECT COALESCE(MAX(m.{TessageTable.GeneratedId}), 0)
                                                           FROM {_tables.OutboxTessageDispatching} d WITH (READCOMMITTEDLOCK)
                                                           INNER JOIN {_tables.OutboxTessages} m WITH (READCOMMITTEDLOCK) ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                                             AND d.{DispatchingTable.IsStranded} = 0;

                                                           """)
                                                       .ExecuteScalarAsync(cancellationToken).caf(), cancellationToken).caf(),
                      System.Globalization.CultureInfo.InvariantCulture);

   public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> GetTheUnnumberedUpToAsync(long bound, int most, CancellationToken cancellationToken)
   {
      var raw = await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText(
                                  $"""

                                   SELECT TOP (@Most) m.{TessageTable.TessageId}, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}, d.{DispatchingTable.EndpointId}
                                   FROM {_tables.OutboxTessageDispatching} d WITH (READCOMMITTEDLOCK)
                                   INNER JOIN {_tables.OutboxTessages} m WITH (READCOMMITTEDLOCK) ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                   WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                     AND d.{DispatchingTable.IsStranded} = 0
                                     AND m.{TessageTable.GeneratedId} <= @Bound
                                   ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId};

                                   """)
                               .AddParameter("Bound", bound)
                               .AddParameter("Most", most),
         reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), Body: reader.GetString(2), ReceiverId: new EndpointId(reader.GetGuid(3))),
         cancellationToken).caf();
      return [..raw.Select(row => (row.ReceiverId, new ITessagingSqlLayer.UndeliveredTessage(row.TessageId, null, _typeIdInterner.GetTypeId(row.TypeId), row.Body)))];
   }

   public async Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command.SetCommandText(
                       $"""

                        UPDATE {_tables.OutboxDeliveryStreamCounters}
                            SET {CounterTable.LastAssignedSequenceNumber} = @LastAssigned
                        WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};

                        """)
                   .AddParameter(CounterTable.EndpointId, receiverId.Value)
                   .AddParameter("LastAssigned", lastAssigned);
            for(var index = 0; index < numbers.Count; index++)
               command.AppendCommandText($"""

                                          UPDATE {_tables.OutboxTessageDispatching}
                                              SET {DispatchingTable.DeliveryStreamSequenceNumber} = @Sequence_{index}
                                          WHERE {DispatchingTable.TessageId} = @Tessage_{index}
                                            AND {DispatchingTable.EndpointId} = @{CounterTable.EndpointId}
                                            AND {DispatchingTable.DeliveryStreamSequenceNumber} IS NULL;

                                          """)
                      .AddParameter($"Sequence_{index}", numbers[index].SequenceNumber)
                      .AddParameter($"Tessage_{index}", numbers[index].TessageId.Value);
            return await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }, cancellationToken).caf();
}
