using System.Text;
using Compze.Contracts;
using Compze.Sql.Common._internal;
using Compze.Sql.MySql._internal;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using MySqlConnector;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

//wip: the third prototype of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
//   on its branch: the numbering in one command. A prototype, not for main.
partial class MySqlOutboxSqlLayer
{
   const string Pending = "compze_outbox_numbering_pending";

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
            text.Append($"INSERT {_tables.OutboxTessages} ({TessageTable.TessageId}, {TessageTable.TypeId}, {TessageTable.SerializedTessage}) VALUES (@Tessage_{index}, @Type_{index}, @Body_{index});\n");
            command.AddParameter($"Tessage_{index}", tessage.TessageId.Value)
                   .AddParameter($"Type_{index}", internedTypeIds[index])
                   .AddMediumTextParameter($"Body_{index}", tessage.SerializedTessage);
            if(tessage.ReceiverEndpointIds.Count == 0) continue;
            text.Append($"INSERT {_tables.OutboxTessageDispatching} ({DispatchingTable.TessageId}, {DispatchingTable.EndpointId}, {DispatchingTable.IsReceived}) VALUES ")
                .Append(string.Join(", ", tessage.ReceiverEndpointIds.Select((_, receiver) => $"(@Tessage_{index}, @Receiver_{index}_{receiver}, 0)")))
                .Append(";\n");
            for(var receiver = 0; receiver < tessage.ReceiverEndpointIds.Count; receiver++) command.AddParameter($"Receiver_{index}_{receiver}", tessage.ReceiverEndpointIds[receiver].Value);
         }
         return text.ToString();
      }, theLock: "FOR UPDATE SKIP LOCKED", numberingsLock, most, cancellationToken).caf();
   }

   public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberInOneCommandAsync(EndpointId numberingsLock, int most, CancellationToken cancellationToken) =>
      (await NumberAsync(_ => "", theLock: "FOR UPDATE", numberingsLock, most, cancellationToken).caf())!;

   ///<summary>Runs, in one command, what <paramref name="before"/> adds, then the numbering, the numbering row's lock taken with<br/>
   /// <paramref name="theLock"/>. Null when it didn't get the lock.</summary>
   async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> NumberAsync(Func<MySqlCommand, string> before, string theLock, EndpointId numberingsLock, int most, CancellationToken cancellationToken)
   {
      var (gotTheLock, rows) = await _connectionFactory.UseReaderAsync(
         command =>
         {
            var statementsBefore = before(command);
            command.SetCommandText(
                       $"""
                        {statementsBefore}
                        SET @got = 0;
                        SELECT 1 INTO @got FROM {_tables.OutboxDeliveryStreamCounters} WHERE {CounterTable.EndpointId} = @NumberingsLock {theLock};
                        CREATE TEMPORARY TABLE IF NOT EXISTS {Pending} (TessageId CHAR(36) NOT NULL, EndpointId CHAR(36) NOT NULL, K BIGINT NOT NULL, Rn BIGINT NOT NULL, Base BIGINT NULL) ENGINE = MEMORY;
                        DELETE FROM {Pending};
                        SET @bound = 0;
                        SELECT COALESCE(MAX(m.{TessageTable.GeneratedId}), 0) INTO @bound
                        FROM {_tables.OutboxTessageDispatching} d
                        INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                        WHERE @got = 1 AND d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = 0;
                        INSERT INTO {Pending} (TessageId, EndpointId, K, Rn)
                           SELECT x.TessageId, x.EndpointId, x.K, ROW_NUMBER() OVER (PARTITION BY x.EndpointId ORDER BY x.K)
                           FROM (SELECT d.{DispatchingTable.TessageId} AS TessageId, d.{DispatchingTable.EndpointId} AS EndpointId, m.{TessageTable.GeneratedId} AS K
                                 FROM {_tables.OutboxTessageDispatching} d
                                 INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                                 WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = 0 AND m.{TessageTable.GeneratedId} <= @bound
                                 ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId}
                                 LIMIT @Most) x;
                        INSERT INTO {_tables.OutboxDeliveryStreamCounters} ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                           SELECT DISTINCT EndpointId, 0 FROM {Pending}
                        ON DUPLICATE KEY UPDATE {CounterTable.LastAssignedSequenceNumber} = {CounterTable.LastAssignedSequenceNumber};
                        UPDATE {Pending} p INNER JOIN {_tables.OutboxDeliveryStreamCounters} c ON c.{CounterTable.EndpointId} = p.EndpointId
                           SET p.Base = c.{CounterTable.LastAssignedSequenceNumber};
                        UPDATE {_tables.OutboxDeliveryStreamCounters} c
                           INNER JOIN (SELECT EndpointId, COUNT(*) AS N FROM {Pending} GROUP BY EndpointId) x ON x.EndpointId = c.{CounterTable.EndpointId}
                           SET c.{CounterTable.LastAssignedSequenceNumber} = c.{CounterTable.LastAssignedSequenceNumber} + x.N;
                        UPDATE {_tables.OutboxTessageDispatching} d
                           INNER JOIN {Pending} p ON p.TessageId = d.{DispatchingTable.TessageId} AND p.EndpointId = d.{DispatchingTable.EndpointId}
                           SET d.{DispatchingTable.DeliveryStreamSequenceNumber} = p.Base + p.Rn;
                        SELECT @got;
                        SELECT p.TessageId, p.EndpointId, p.Base + p.Rn, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}
                        FROM {Pending} p INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = p.TessageId
                        ORDER BY p.K, p.EndpointId;
                        """)
                   .AddParameter("NumberingsLock", numberingsLock.Value)
                   .AddParameter("Most", most);
         },
         async reader =>
         {
            //The result sets of the statements that return rows: the lock's, a column, then the numbered rows', five.
            while(reader.FieldCount != 1) Contract.State.Assert(await reader.NextResultAsync(cancellationToken).caf());
            Contract.State.Assert(await reader.ReadAsync(cancellationToken).caf());
            var got = Convert.ToInt64(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture) == 1;
            while(reader.FieldCount != 5) Contract.State.Assert(await reader.NextResultAsync(cancellationToken).caf());
            var read = new List<(EndpointId ReceiverId, TessageId TessageId, long Sequence, int TypeId, string Body)>();
            while(await reader.ReadAsync(cancellationToken).caf())
               read.Add((new EndpointId(reader.GetGuid(1)), new TessageId(reader.GetGuid(0)), reader.GetInt64(2), reader.GetInt32(3), reader.GetString(4)));
            return (got, read);
         }, cancellationToken).caf();
      if(!gotTheLock) return null;
      return [..rows.Select(it => (it.ReceiverId, new ITessagingSqlLayer.UndeliveredTessage(it.TessageId, it.Sequence, _typeIdInterner.GetTypeId(it.TypeId), it.Body)))];
   }
}
