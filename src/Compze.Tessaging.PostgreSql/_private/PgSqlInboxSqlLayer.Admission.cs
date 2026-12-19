using Compze.Tessaging._private.SqlLayer;
using Compze.Sql.Common._internal;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Sql.Common.Commands;
using Compze.Sql.PostgreSql.Commands;
using Compze.Tessaging._internal.SqlLayer;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlInboxSqlLayer
{
   public async Task<InboxBatch.Admission> AdmitAsync(InboxBatch batch)
   {
      //Intern before taking a connection. A cache miss can need a connection of its own.
      var types = batch.Rows.Select(it => _typeIdInterner.GetOrInternId(it.Type)).ToArray();
      return await TransactionScopeBX.ExecuteAsync(async () =>
      {
         var result = await _connectionFactory.ReadRowsAsync(
            async command =>
            {
               command.SetCommandText(AdmissionSql())
                      .AddParameter("Sender", batch.Sender.Value)
                      .AddParameter("Predecessor", batch.Predecessor)
                      .AddParameter("First", batch.First)
                      .AddParameter("Last", batch.Last);
               command.Parameters.AddWithValue("Ids", batch.Rows.Select(it => it.Id.Value).ToArray());
               command.Parameters.AddWithValue("Types", types);
               command.Parameters.AddWithValue("Bodies", batch.Rows.Select(it => it.Body).ToArray());
               await command.PrepareStatementAsync(CancellationToken.None).caf();
            },
            reader => (Previous: reader.GetInt64(0), Inserted: reader.GetInt32(1)),
            CancellationToken.None).caf();
         var admission = result.Single();
         return batch.VerifyAdmission(admission.Previous, admission.Inserted);
      }).caf();
   }

   ///<summary>The insert reads the advance's RETURNING row. Without it nothing may be inserted. The ordered select gives<br/>
   /// recovery the new suffix in stream order.</summary>
   string AdmissionSql() =>
      $"""
       WITH previous AS (
           SELECT COALESCE((SELECT {Admissions.LastAdmittedSequenceNumber}
                            FROM {_tables.InboxDeliveryStreamAdmissions}
                            WHERE {Admissions.SenderEndpointId} = @Sender FOR UPDATE), 0) AS mark
       ), advanced AS (
           INSERT INTO {_tables.InboxDeliveryStreamAdmissions} AS stream ({Admissions.SenderEndpointId}, {Admissions.LastAdmittedSequenceNumber})
               SELECT @Sender, @Last FROM previous
               WHERE mark = @Predecessor OR (mark >= @First AND mark < @Last)
           ON CONFLICT ({Admissions.SenderEndpointId}) DO UPDATE
               SET {Admissions.LastAdmittedSequenceNumber} = @Last
               WHERE stream.{Admissions.LastAdmittedSequenceNumber} = (SELECT mark FROM previous)
           RETURNING {Admissions.SenderEndpointId}
       ), inserted AS (
           INSERT INTO {_tables.InboxTessages}
                       ({TessageTable.TessageId}, {TessageTable.TypeId}, {TessageTable.SenderEndpointId}, {TessageTable.DeliveryStreamSequenceNumber}, {TessageTable.Body}, {TessageTable.Status})
               SELECT id, type_id, @Sender, @First + (position - 1), body, {(int)InboxTessageStatus.UnHandled}
               FROM unnest(@Ids, @Types, @Bodies) WITH ORDINALITY AS batch(id, type_id, body, position)
               CROSS JOIN previous CROSS JOIN advanced
               WHERE @First + (position - 1) > mark
               ORDER BY position
           RETURNING 1
       )
       SELECT mark, (SELECT count(*)::int FROM inserted) FROM previous;
       """;
}
