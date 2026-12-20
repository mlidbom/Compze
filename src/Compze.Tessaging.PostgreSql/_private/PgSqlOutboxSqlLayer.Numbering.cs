using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using NpgsqlTypes;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

///<summary>The outbox's numbering, on PostgreSQL: the statements of a round, which gives the committed dispatching rows that have no<br/>
/// sequence number theirs, in the order they were written.</summary>
partial class PgSqlOutboxSqlLayer
{
   public async Task<long> LockDeliveryStreamCounterAsync(EndpointId receiverId, CancellationToken cancellationToken) =>
      (long)(await _connectionFactory.UseCommandAsync(
                async command => await command.SetCommandText(
                                                 $"""

                                                  INSERT INTO {_tables.OutboxDeliveryStreamCounters}
                                                              ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                                                      VALUES (@{CounterTable.EndpointId}, 0)
                                                  ON CONFLICT ({CounterTable.EndpointId})
                                                     DO UPDATE SET {CounterTable.LastAssignedSequenceNumber} = {_tables.OutboxDeliveryStreamCounters}.{CounterTable.LastAssignedSequenceNumber}
                                                  RETURNING {CounterTable.LastAssignedSequenceNumber};

                                                  """)
                                              .AddParameter(CounterTable.EndpointId, receiverId.Value)
                                              .ExecutePreparedScalarAsync(cancellationToken).caf(), cancellationToken).caf())!;

   public async Task<long> GetUnnumberedUpperBoundAsync(CancellationToken cancellationToken) =>
      Convert.ToInt64(await _connectionFactory.UseCommandAsync(
                         async command => await command.SetCommandText(
                                                          $"""

                                                           SELECT COALESCE(MAX(m.{TessageTable.GeneratedId}), 0)
                                                           FROM {_tables.OutboxTessageDispatching} d
                                                           INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                                             AND d.{DispatchingTable.IsStranded} = false;

                                                           """)
                                                       .ExecutePreparedScalarAsync(cancellationToken).caf(), cancellationToken).caf(),
                      System.Globalization.CultureInfo.InvariantCulture);

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage>> GetUnnumberedTessagesUpToAsync(long bound, int maxCount, CancellationToken cancellationToken)
   {
      var raw = await _connectionFactory.ReadRowsAsync(
         async command => await command.SetCommandText(
                                          $"""

                                           SELECT m.{TessageTable.TessageId}, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}, d.{DispatchingTable.EndpointId}
                                           FROM {_tables.OutboxTessageDispatching} d
                                           INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                             AND d.{DispatchingTable.IsStranded} = false
                                             AND m.{TessageTable.GeneratedId} <= @Bound
                                           ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId}
                                           LIMIT @Most;

                                           """)
                                       .AddParameter("Bound", bound)
                                       .AddParameter("Most", maxCount)
                                       .PrepareStatementAsync(cancellationToken).caf(),
         reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), Body: reader.GetString(2), ReceiverId: new EndpointId(reader.GetGuid(3))),
         cancellationToken).caf();
      return [..raw.Select(row => new ITessagingSqlLayer.UnnumberedTessage(row.ReceiverId, row.TessageId, _typeIdInterner.GetTypeId(row.TypeId), row.Body))];
   }

   public async Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken)
   {
      await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText(
                                          $"""

                                           UPDATE {_tables.OutboxDeliveryStreamCounters}
                                               SET {CounterTable.LastAssignedSequenceNumber} = @LastAssigned
                                           WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};

                                           """)
                                       .AddParameter(CounterTable.EndpointId, receiverId.Value)
                                       .AddParameter("LastAssigned", lastAssigned)
                                       .ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      if(numbers.Count == 0) return;
      await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText(
                                          $"""

                                           UPDATE {_tables.OutboxTessageDispatching} d
                                               SET {DispatchingTable.DeliveryStreamSequenceNumber} = numbers.sequence
                                           FROM unnest(@Tessages, @Sequences) AS numbers(tessage, sequence)
                                           WHERE d.{DispatchingTable.TessageId} = numbers.tessage
                                             AND d.{DispatchingTable.EndpointId} = @{DispatchingTable.EndpointId}
                                             AND d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL;

                                           """)
                                       .AddParameter(DispatchingTable.EndpointId, receiverId.Value)
                                       .AddParameter("Tessages", NpgsqlDbType.Array | NpgsqlDbType.Uuid, numbers.Select(it => it.TessageId.Value).ToArray())
                                       .AddParameter("Sequences", NpgsqlDbType.Array | NpgsqlDbType.Bigint, numbers.Select(it => it.SequenceNumber).ToArray())
                                       .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }
}
