using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlOutboxSqlLayer
{
   Task<long> AdvanceTheCounterAsync(EndpointId receiverId, CancellationToken cancellationToken) =>
      _connectionFactory.UseCommandAsync(async command =>
         (long)(await TheAdvanceOfTheCounterOf(command, receiverId).ExecuteCancellableScalarAsync(cancellationToken).caf())!, cancellationToken);

   ///<summary>The batch that advances the counter row of the stream to <paramref name="receiverId"/> by one, answering the sequence<br/>
   /// number it assigned.</summary>
   ///<remarks>The counter row's lock, taken by this increment inside the caller's save transaction and held to its commit, serializes<br/>
   /// the pair's commits: sequence order is commit order. Run for one receiver at a time, in<br/>
   /// <see cref="ITessagingSqlLayer.OutboxTessageWithReceivers"/>' deterministic order: the lock order that keeps concurrent saves to<br/>
   /// overlapping receiver sets deadlock-free.</remarks>
   SqlCommand TheAdvanceOfTheCounterOf(SqlCommand command, EndpointId receiverId) =>
      command.SetCommandText(
                 //UPDLOCK+HOLDLOCK serializes racing first contacts for the same receiver on the not-yet-existing
                 //row's range, exactly as in the endpoint catalog's TryInsertEntryAsync - the loser's NOT EXISTS
                 //sees the winner's row and it falls through to the increment.
                 $"""

                  DECLARE @assigned bigint;
                  UPDATE {_tables.OutboxDeliveryStreamCounters}
                      SET @assigned = {CounterTable.LastAssignedSequenceNumber} = {CounterTable.LastAssignedSequenceNumber} + 1
                  WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};
                  IF @assigned IS NULL
                  BEGIN
                      INSERT INTO {_tables.OutboxDeliveryStreamCounters}
                                  ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                           SELECT @{CounterTable.EndpointId}, 1
                      WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxDeliveryStreamCounters} WITH (UPDLOCK, HOLDLOCK) WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId});
                      IF @@ROWCOUNT = 1 SET @assigned = 1;
                      ELSE UPDATE {_tables.OutboxDeliveryStreamCounters}
                               SET @assigned = {CounterTable.LastAssignedSequenceNumber} = {CounterTable.LastAssignedSequenceNumber} + 1
                           WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};
                  END
                  SELECT @assigned;

                  """)
             .AddParameter(CounterTable.EndpointId, receiverId.Value);
}
