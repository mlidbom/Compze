using System.Text.Json;
using Compze.Tessaging._private.SqlLayer;
using Compze.Sql.Common._internal;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Sql.Common.Commands;
using Compze.Sql.MicrosoftSql.Commands;
using Compze.Tessaging._internal.SqlLayer;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlInboxSqlLayer
{
   public async Task<InboxBatch.Admission> AdmitAsync(InboxBatch batch)
   {
      //Intern before taking a connection. A cache miss can need a connection of its own.
      var rows = JsonSerializer.Serialize(batch.Rows.Select(it => new
      {
         TessageId = it.Id.Value,
         TypeId = _typeIdInterner.GetOrInternId(it.Type),
         it.Position.SequenceNumber,
         it.Body
      }));

      return await TransactionScopeBX.ExecuteAsync(async () =>
      {
         var result = await _connectionFactory.ReadRowsAsync(
            command => _ = command.SetCommandText(AdmissionSql())
                                  .AddParameter("Sender", batch.Sender.Value)
                                  .AddParameter("Predecessor", batch.Predecessor)
                                  .AddParameter("First", batch.First)
                                  .AddParameter("Last", batch.Last)
                                  .AddNVarcharMaxParameter("Batch", rows),
            reader => (Previous: reader.GetInt64(0), Inserted: reader.GetInt32(1)),
            CancellationToken.None).caf();
         var admission = result.Single();
         return batch.VerifyAdmission(admission.Previous, admission.Inserted);
      }).caf();
   }

   ///<summary>Holds the mark, or its place on first contact, until the transaction ends. The ordered select assigns the<br/>
   /// generated ids in stream order, which the recovery scan relies on.</summary>
   string AdmissionSql() =>
      $"""
       DECLARE @Previous bigint = (SELECT {Admissions.LastAdmittedSequenceNumber}
                                   FROM {_tables.InboxDeliveryStreamAdmissions} WITH (UPDLOCK, HOLDLOCK)
                                   WHERE {Admissions.SenderEndpointId} = @Sender);
       DECLARE @Inserted int = 0;

       IF @Previous IS NULL AND @Predecessor = 0
       BEGIN
           INSERT INTO {_tables.InboxDeliveryStreamAdmissions} ({Admissions.SenderEndpointId}, {Admissions.LastAdmittedSequenceNumber})
               VALUES (@Sender, 0);
           SET @Previous = 0;
       END;

       IF @Previous = @Predecessor OR (@Previous >= @First AND @Previous < @Last)
       BEGIN
           UPDATE {_tables.InboxDeliveryStreamAdmissions}
               SET {Admissions.LastAdmittedSequenceNumber} = @Last
           WHERE {Admissions.SenderEndpointId} = @Sender;

           INSERT INTO {_tables.InboxTessages}
                       ({TessageTable.TessageId}, {TessageTable.TypeId}, {TessageTable.SenderEndpointId}, {TessageTable.DeliveryStreamSequenceNumber}, {TessageTable.Body}, {TessageTable.Status})
               SELECT TessageId, TypeId, @Sender, SequenceNumber, Body, {(int)InboxTessageStatus.UnHandled}
               FROM OPENJSON(@Batch) WITH (TessageId uniqueidentifier, TypeId int, SequenceNumber bigint, Body nvarchar(max))
               WHERE SequenceNumber > @Previous
               ORDER BY SequenceNumber;
           SET @Inserted = @@ROWCOUNT;
       END;
       SELECT COALESCE(@Previous, 0), @Inserted;
       """;
}
