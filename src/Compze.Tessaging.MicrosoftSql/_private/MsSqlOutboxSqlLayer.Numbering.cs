using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

///<summary>The outbox's numbering, on SQL Server: the statements of a round, which gives the committed dispatching rows that have no<br/>
/// sequence number theirs, in the order they were written.</summary>
partial class MsSqlOutboxSqlLayer
{
   //todo: The rounds rely on the tessage row's IDENTITY being allocated in increasing order across transactions, which SQL
   //   Server doesn't promise: its documentation promises unique values only. A rowversion column on the tessage's row, never
   //   updated, is documented to increase, and would make the order rest on a promise. MySQL's AUTO_INCREMENT, in InnoDB's
   //   interleaved mode, and PostgreSQL's identity, with a cache of 1, are documented to.
   ///<remarks>UPDLOCK+HOLDLOCK serializes racing first numberings of the same receiver on the not-yet-existing row's range, as the<br/>
   /// endpoint catalog's TryInsertEntryAsync does, and the row's update lock is held to the end of the transaction.</remarks>
   public async Task<long> LockDeliveryStreamCounterAsync(EndpointId receiverId, CancellationToken cancellationToken) =>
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

   ///<remarks>A locking read, whether the database reads committed from snapshots or not: it waits for a row whose commit is in doubt,<br/>
   /// such as one a stranding is changing. Cancellable while it waits, as the counter's lock is, so that it cannot block shutdown.<br/>
   /// It reads the unnumbered rows through their index, and finds each one's tessage by a seek, as <see cref="GetUnnumberedTessagesUpToAsync"/><br/>
   /// does, whatever the plan SQL Server compiled: one compiled while the tables were small scanned them whole, numbered rows included,<br/>
   /// and waited for every row the delivery streams were marking as received.</remarks>
   public async Task<long> GetUnnumberedUpperBoundAsync(CancellationToken cancellationToken) =>
      Convert.ToInt64(await _connectionFactory.UseCommandAsync(
                         async command => await command.SetCommandText(
                                                          $"""

                                                           SELECT COALESCE(MAX(m.{TessageTable.GeneratedId}), 0)
                                                           FROM {_tables.OutboxTessageDispatching} d WITH (READCOMMITTEDLOCK, INDEX(IX_{_tables.Prefix}_OutboxUnnumbered))
                                                           INNER LOOP JOIN {_tables.OutboxTessages} m WITH (READCOMMITTEDLOCK) ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                                             AND d.{DispatchingTable.IsStranded} = 0;

                                                           """)
                                                       .ExecuteCancellableScalarAsync(cancellationToken).caf(), cancellationToken).caf(),
                      System.Globalization.CultureInfo.InvariantCulture);

   ///<remarks>Finds the tessages by a scan of the index of the unnumbered rows, and then, for each tessage found, seeks all of its rows. So a<br/>
   /// round has all the rows of a tessage or none. The scan alone could return a tessage's row for one receiver and miss the one for<br/>
   /// another: it waits at the row that it comes upon first, for the commit, and may have passed the place of the other by then. But a<br/>
   /// tessage of which it returned a row has committed, and the seek comes after that. The hints force the order of the joins.</remarks>
   public async Task<IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage>> GetUnnumberedTessagesUpToAsync(long bound, int maxCount, CancellationToken cancellationToken)
   {
      var raw = await _connectionFactory.ReadRowsAsync(
         command => _ = command.SetCommandText(
                                  $"""

                                   SELECT TOP (@Most) m.{TessageTable.TessageId}, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}, d.{DispatchingTable.EndpointId}
                                   FROM (SELECT DISTINCT {DispatchingTable.TessageId}
                                         FROM {_tables.OutboxTessageDispatching} WITH (READCOMMITTEDLOCK, INDEX(IX_{_tables.Prefix}_OutboxUnnumbered))
                                         WHERE {DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                           AND {DispatchingTable.IsStranded} = 0) found
                                   INNER LOOP JOIN {_tables.OutboxTessages} m WITH (READCOMMITTEDLOCK) ON m.{TessageTable.TessageId} = found.{DispatchingTable.TessageId}
                                   INNER LOOP JOIN {_tables.OutboxTessageDispatching} d WITH (READCOMMITTEDLOCK, FORCESEEK(IX_{_tables.Prefix}_OutboxUnnumbered ({DispatchingTable.TessageId}))) ON d.{DispatchingTable.TessageId} = found.{DispatchingTable.TessageId}
                                   WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL
                                     AND d.{DispatchingTable.IsStranded} = 0
                                     AND m.{TessageTable.GeneratedId} <= @Bound
                                   ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId};

                                   """)
                               .AddParameter("Bound", bound)
                               .AddParameter("Most", maxCount),
         reader => (TessageId: new TessageId(reader.GetGuid(0)), TypeId: reader.GetInt32(1), Body: reader.GetString(2), ReceiverId: new EndpointId(reader.GetGuid(3))),
         cancellationToken).caf();
      return [..raw.Select(row => new ITessagingSqlLayer.UnnumberedTessage(row.ReceiverId, row.TessageId, _typeIdInterner.GetTypeId(row.TypeId), row.Body))];
   }

   ///<remarks>One statement whatever the count, with the numbers as a JSON array: SQL Server compiles a command's text before it runs it, and a<br/>
   /// statement for each row made a text for each count, each compiled anew, a tenth of a second for a round of a hundred.<br/>
   /// Each row is found by a seek, whatever the plan SQL Server compiled: one compiled while the table was small scanned it, and kept<br/>
   /// scanning it for each row of the numbers as the table grew, 1.4 seconds for a round of 500 on threadripper.</remarks>
   public async Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(
         async command => await command.SetCommandText(
                                          $"""

                                           UPDATE {_tables.OutboxDeliveryStreamCounters}
                                               SET {CounterTable.LastAssignedSequenceNumber} = @LastAssigned
                                           WHERE {CounterTable.EndpointId} = @{CounterTable.EndpointId};

                                           UPDATE d
                                               SET d.{DispatchingTable.DeliveryStreamSequenceNumber} = numbers.SequenceNumber
                                           FROM OPENJSON(@Numbers) WITH (TessageId uniqueidentifier '$[0]', SequenceNumber bigint '$[1]') numbers
                                           INNER JOIN {_tables.OutboxTessageDispatching} d WITH (FORCESEEK)
                                                   ON d.{DispatchingTable.TessageId} = numbers.TessageId
                                                  AND d.{DispatchingTable.EndpointId} = @{CounterTable.EndpointId}
                                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL;

                                           """)
                                       .AddParameter(CounterTable.EndpointId, receiverId.Value)
                                       .AddParameter("LastAssigned", lastAssigned)
                                       .AddNVarcharMaxParameter("Numbers", SerializeSequenceNumbers(numbers))
                                       .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

   static string SerializeSequenceNumbers(IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers) =>
      $"[{string.Join(",", numbers.Select(it => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[\"{it.TessageId.Value:D}\",{it.SequenceNumber}]")))}]";
}
