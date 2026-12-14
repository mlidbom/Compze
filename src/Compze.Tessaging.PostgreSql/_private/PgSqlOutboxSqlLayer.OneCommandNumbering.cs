using System.Text;
using Compze.Contracts;
using Compze.Sql.Common._internal;
using Compze.Sql.PostgreSql._internal;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using Npgsql;
using NpgsqlTypes;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

//wip: the third prototype of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
//   on its branch: the numbering in one command. A prototype, not for main.
partial class PgSqlOutboxSqlLayer
{
   public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> SaveAndTryToNumberInOneCommandAsync(IReadOnlyList<ITessagingSqlLayer.OutboxTessageWithReceivers> tessages, EndpointId numberingsLock, int most, CancellationToken cancellationToken)
   {
      //Intern before opening a connection: interning may hit the database, and nesting a second connection inside a held one deadlocks the pool.
      var internedTypeIds = tessages.Select(it => _typeIdInterner.GetOrInternId(it.TypeId)).ToList();
      return await NumberAsync(command =>
      {
         var text = new StringBuilder();
         for(var index = 0; index < tessages.Count; index++)
         {
            var tessage = tessages[index];
            text.Append($"INSERT INTO {_tables.OutboxTessages} ({TessageTable.TessageId}, {TessageTable.TypeId}, {TessageTable.SerializedTessage}) VALUES (@Tessage_{index}, @Type_{index}, @Body_{index});\n");
            command.AddParameter($"Tessage_{index}", tessage.TessageId.Value)
                   .AddParameter($"Type_{index}", internedTypeIds[index])
                   .AddMediumTextParameter($"Body_{index}", tessage.SerializedTessage);
            if(tessage.ReceiverEndpointIds.Count == 0) continue;
            text.Append($"INSERT INTO {_tables.OutboxTessageDispatching} ({DispatchingTable.TessageId}, {DispatchingTable.EndpointId}, {DispatchingTable.IsReceived}) VALUES ")
                .Append(string.Join(", ", tessage.ReceiverEndpointIds.Select((_, receiver) => $"(@Tessage_{index}, @Receiver_{index}_{receiver}, false)")))
                .Append(";\n");
            for(var receiver = 0; receiver < tessage.ReceiverEndpointIds.Count; receiver++) command.AddParameter($"Receiver_{index}_{receiver}", tessage.ReceiverEndpointIds[receiver].Value);
         }
         //The try for the lock is a statement of its own, before the numbering's, as a round's wait is: see NumberInOneCommandAsync.
         text.Append($"SELECT set_config('{GotTheLock}', (SELECT COUNT(*) FROM (SELECT 1 FROM {_tables.OutboxDeliveryStreamCounters} WHERE {CounterTable.EndpointId} = @NumberingsLock FOR UPDATE SKIP LOCKED) locked)::text, true);\n");
         return text.ToString();
      }, numberingsLock, most, cancellationToken).caf();
   }

   ///<remarks>The wait for the numbering's lock is a statement of its own, before the numbering's: the numbering's statement reads from a<br/>
   /// snapshot taken as it starts, which must be after the lock is held, or it would read as unnumbered rows that the lock's last holder<br/>
   /// numbered, and number them again. A unit of work's try for the lock is a statement of its own for the same reason: a holder that<br/>
   /// commits between the snapshot and the try would leave the lock free to a numbering that doesn't see its numbers.</remarks>
   public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberInOneCommandAsync(EndpointId numberingsLock, int most, CancellationToken cancellationToken) =>
      (await NumberAsync(_ => $"SELECT 1 FROM {_tables.OutboxDeliveryStreamCounters} WHERE {CounterTable.EndpointId} = @NumberingsLock FOR UPDATE;\nSELECT set_config('{GotTheLock}', '1', true);\n", numberingsLock, most, cancellationToken).caf())!;

   ///<summary>The setting, local to the transaction, by which the statement that takes the numbering's lock tells the numbering's whether it did.</summary>
   const string GotTheLock = "compze.numbering_got_the_lock";

   ///<summary>Runs, in one command, what <paramref name="before"/> adds, then the numbering, which takes the numbering's lock unless another<br/>
   /// transaction holds it. Null when it didn't get the lock.</summary>
   async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> NumberAsync(Func<NpgsqlCommand, string> before, EndpointId numberingsLock, int most, CancellationToken cancellationToken)
   {
      var counters = _tables.OutboxDeliveryStreamCounters;
      var (gotTheLock, rows) = await _connectionFactory.UseReaderAsync(
         command =>
         {
            var statementsBefore = before(command);
            command.SetCommandText(
                       $"""
                        {statementsBefore}
                        WITH got AS MATERIALIZED (SELECT 1 WHERE current_setting('{GotTheLock}') = '1'),
                        bound AS (SELECT COALESCE(MAX(m.{TessageTable.GeneratedId}), 0) AS b
                                  FROM {_tables.OutboxTessageDispatching} d INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                  WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = false AND EXISTS (SELECT 1 FROM got)),
                        pending AS (SELECT d.{DispatchingTable.TessageId} AS tessage, d.{DispatchingTable.EndpointId} AS receiver, m.{TessageTable.GeneratedId} AS k
                                    FROM {_tables.OutboxTessageDispatching} d INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                    WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = false AND m.{TessageTable.GeneratedId} <= (SELECT b FROM bound)
                                    ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId}
                                    LIMIT @Most),
                        counts AS (SELECT receiver, COUNT(*) AS n FROM pending GROUP BY receiver),
                        advanced AS (INSERT INTO {counters} ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                                     SELECT receiver, n FROM counts
                                     ON CONFLICT ({CounterTable.EndpointId}) DO UPDATE SET {CounterTable.LastAssignedSequenceNumber} = {counters}.{CounterTable.LastAssignedSequenceNumber} + EXCLUDED.{CounterTable.LastAssignedSequenceNumber}
                                     RETURNING {CounterTable.EndpointId} AS receiver, {CounterTable.LastAssignedSequenceNumber} AS last),
                        numbered AS (SELECT p.tessage, p.receiver, p.k, a.last - c.n + ROW_NUMBER() OVER (PARTITION BY p.receiver ORDER BY p.k) AS sequence
                                     FROM pending p INNER JOIN counts c ON c.receiver = p.receiver INNER JOIN advanced a ON a.receiver = p.receiver),
                        updated AS (UPDATE {_tables.OutboxTessageDispatching} AS target SET {DispatchingTable.DeliveryStreamSequenceNumber} = numbered.sequence
                                    FROM numbered
                                    WHERE target.{DispatchingTable.TessageId} = numbered.tessage AND target.{DispatchingTable.EndpointId} = numbered.receiver
                                    RETURNING target.{DispatchingTable.TessageId})
                        SELECT (SELECT COUNT(*) FROM got) AS got, n.tessage, n.receiver, n.sequence, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}
                        FROM (SELECT 1) one
                        LEFT JOIN (numbered n INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = n.tessage) ON true
                        ORDER BY n.k, n.receiver;
                        """)
                   .AddParameter("NumberingsLock", numberingsLock.Value)
                   .AddParameter("Most", most);
            return Task.CompletedTask;
         },
         async reader =>
         {
            //The result set of the numbering's statement: six columns, after the lock's, of one, in a round.
            while(reader.FieldCount != 6) Contract.State.Assert(await reader.NextResultAsync(cancellationToken).caf());
            var got = false;
            var read = new List<(EndpointId ReceiverId, TessageId TessageId, long Sequence, int TypeId, string Body)>();
            while(await reader.ReadAsync(cancellationToken).caf())
            {
               got = reader.GetInt64(0) == 1;
               if(reader.IsDBNull(1)) continue;
               read.Add((new EndpointId(reader.GetGuid(2)), new TessageId(reader.GetGuid(1)), reader.GetInt64(3), reader.GetInt32(4), reader.GetString(5)));
            }
            return (got, read);
         }, cancellationToken).caf();
      if(!gotTheLock) return null;
      return [..rows.Select(it => (it.ReceiverId, new ITessagingSqlLayer.UndeliveredTessage(it.TessageId, it.Sequence, _typeIdInterner.GetTypeId(it.TypeId), it.Body)))];
   }
}
