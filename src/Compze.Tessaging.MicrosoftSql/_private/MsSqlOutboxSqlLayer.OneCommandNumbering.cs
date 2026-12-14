using System.Text;
using Compze.Contracts;
using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;
using CounterTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using DispatchingTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

//wip: the third prototype of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
//   on its branch: the numbering in one command. A prototype, not for main.
partial class MsSqlOutboxSqlLayer
{
   ///<remarks>A unit of work's reads skip the rows other transactions hold locked (READPAST), which are uncommitted: it numbers only<br/>
   /// committed rows and its own, and waits for no other unit of work. A row whose commit is in doubt is the next round's.</remarks>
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
                   .AddNVarcharMaxParameter($"Body_{index}", tessage.SerializedTessage);
            if(tessage.ReceiverEndpointIds.Count == 0) continue;
            text.Append($"INSERT {_tables.OutboxTessageDispatching} ({DispatchingTable.TessageId}, {DispatchingTable.EndpointId}, {DispatchingTable.IsReceived}) VALUES ")
                .Append(string.Join(", ", tessage.ReceiverEndpointIds.Select((_, receiver) => $"(@Tessage_{index}, @Receiver_{index}_{receiver}, 0)")))
                .Append(";\n");
            for(var receiver = 0; receiver < tessage.ReceiverEndpointIds.Count; receiver++) command.AddParameter($"Receiver_{index}_{receiver}", tessage.ReceiverEndpointIds[receiver].Value);
         }
         return text.ToString();
      }, lockHints: "UPDLOCK, ROWLOCK, READPAST", readHint: "READPAST", numberingsLock, most, cancellationToken).caf();
   }

   ///<remarks>A round's reads lock (READCOMMITTEDLOCK), whether the database reads committed from snapshots or not: they wait for a row<br/>
   /// whose commit is in doubt.</remarks>
   public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberInOneCommandAsync(EndpointId numberingsLock, int most, CancellationToken cancellationToken) =>
      (await NumberAsync(_ => "", lockHints: "UPDLOCK, ROWLOCK", readHint: "READCOMMITTEDLOCK", numberingsLock, most, cancellationToken).caf())!;

   async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> NumberAsync(Func<SqlCommand, string> before, string lockHints, string readHint, EndpointId numberingsLock, int most, CancellationToken cancellationToken)
   {
      var (gotTheLock, rows) = await _connectionFactory.UseReaderAsync(
         command =>
         {
            var statementsBefore = before(command);
            command.SetCommandText(
                       $"""
                        {statementsBefore}
                        DECLARE @got int = 0;
                        SELECT @got = 1 FROM {_tables.OutboxDeliveryStreamCounters} WITH ({lockHints}) WHERE {CounterTable.EndpointId} = @NumberingsLock;
                        DECLARE @pending TABLE (TessageId uniqueidentifier NOT NULL, EndpointId uniqueidentifier NOT NULL, K bigint NOT NULL, Rn bigint NOT NULL);
                        DECLARE @bases TABLE (EndpointId uniqueidentifier NOT NULL, Base bigint NOT NULL);
                        IF @got = 1
                        BEGIN
                           DECLARE @bound bigint;
                           SELECT @bound = COALESCE(MAX(m.{TessageTable.GeneratedId}), 0)
                           FROM {_tables.OutboxTessageDispatching} d WITH ({readHint})
                           INNER JOIN {_tables.OutboxTessages} m WITH ({readHint}) ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                           WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = 0;
                           INSERT @pending (TessageId, EndpointId, K, Rn)
                              SELECT TOP (@Most) d.{DispatchingTable.TessageId}, d.{DispatchingTable.EndpointId}, m.{TessageTable.GeneratedId},
                                     ROW_NUMBER() OVER (PARTITION BY d.{DispatchingTable.EndpointId} ORDER BY m.{TessageTable.GeneratedId})
                              FROM {_tables.OutboxTessageDispatching} d WITH ({readHint})
                              INNER JOIN {_tables.OutboxTessages} m WITH ({readHint}) ON m.{TessageTable.TessageId} = d.{DispatchingTable.TessageId}
                              WHERE d.{DispatchingTable.DeliveryStreamSequenceNumber} IS NULL AND d.{DispatchingTable.IsStranded} = 0 AND m.{TessageTable.GeneratedId} <= @bound
                              ORDER BY m.{TessageTable.GeneratedId}, d.{DispatchingTable.EndpointId};
                           INSERT {_tables.OutboxDeliveryStreamCounters} ({CounterTable.EndpointId}, {CounterTable.LastAssignedSequenceNumber})
                              SELECT DISTINCT p.EndpointId, 0 FROM @pending p
                              WHERE NOT EXISTS (SELECT 1 FROM {_tables.OutboxDeliveryStreamCounters} c WITH (UPDLOCK, HOLDLOCK) WHERE c.{CounterTable.EndpointId} = p.EndpointId);
                           UPDATE c SET c.{CounterTable.LastAssignedSequenceNumber} = c.{CounterTable.LastAssignedSequenceNumber} + x.N
                              OUTPUT inserted.{CounterTable.EndpointId}, deleted.{CounterTable.LastAssignedSequenceNumber} INTO @bases (EndpointId, Base)
                              FROM (SELECT EndpointId, COUNT(*) AS N FROM @pending GROUP BY EndpointId) x
                              INNER JOIN {_tables.OutboxDeliveryStreamCounters} c WITH (FORCESEEK) ON c.{CounterTable.EndpointId} = x.EndpointId;
                           UPDATE d SET d.{DispatchingTable.DeliveryStreamSequenceNumber} = b.Base + p.Rn
                              FROM @pending p
                              INNER JOIN @bases b ON b.EndpointId = p.EndpointId
                              INNER JOIN {_tables.OutboxTessageDispatching} d WITH (FORCESEEK) ON d.{DispatchingTable.TessageId} = p.TessageId AND d.{DispatchingTable.EndpointId} = p.EndpointId;
                        END
                        SELECT @got;
                        SELECT p.TessageId, p.EndpointId, b.Base + p.Rn, m.{TessageTable.TypeId}, m.{TessageTable.SerializedTessage}
                        FROM @pending p
                        INNER JOIN @bases b ON b.EndpointId = p.EndpointId
                        INNER JOIN {_tables.OutboxTessages} m ON m.{TessageTable.TessageId} = p.TessageId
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
            var got = reader.GetInt32(0) == 1;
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
