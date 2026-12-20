using Compze.Tessaging._internal.SqlLayer;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlInboxSqlLayer
{
   public static string SchemaCreationSql(EndpointTableSet tables) =>
      $"""

       IF NOT EXISTS(select name from sys.tables where name = '{tables.InboxTessages}')
       BEGIN
           CREATE TABLE {tables.InboxTessages}
           (
               {Tessage.GeneratedId}                  bigint IDENTITY(1,1) NOT NULL,
               {Tessage.TypeId}                       int                  NOT NULL,
               {Tessage.TessageId}                    uniqueidentifier     NOT NULL,
               {Tessage.SenderEndpointId}             uniqueidentifier     NOT NULL,
               {Tessage.DeliveryStreamSequenceNumber} bigint               NOT NULL,
               {Tessage.Status}                       smallint             NOT NULL,
               {Tessage.Body}                         nvarchar(MAX)        NOT NULL,
               {Tessage.ExceptionCount}               int                  NOT NULL  DEFAULT 0,
               {Tessage.ExceptionType}                nvarchar(500)        NULL,
               {Tessage.ExceptionStackTrace}          nvarchar(MAX)        NULL,
               {Tessage.ExceptionMessage}             nvarchar(MAX)        NULL,
               {Tessage.FailingDurationMilliseconds}      bigint               NOT NULL  DEFAULT 0,
               {Tessage.FailedWrappedTeventTypeId}    int                  NULL,
               {Tessage.MarkedFailedUtc}              datetime2            NULL,
               {Tessage.AttemptNumber}                int                  NULL,
               {Tessage.AttemptGeneration}            uniqueidentifier     NULL,
               {Tessage.AttemptPhase}                 smallint             NULL,
               {Tessage.RetryDueUtc}                  datetime2            NULL,
               {Tessage.LastFailureUtc}               datetime2            NULL,
               {Tessage.LastFailureWasTimeout}       bit                  NULL,


               CONSTRAINT PK_{tables.InboxTessages} PRIMARY KEY CLUSTERED ( [{Tessage.GeneratedId}] ASC ),

               CONSTRAINT IX_{tables.InboxTessages}_Unique_{Tessage.TessageId} UNIQUE ( {Tessage.TessageId} ),

               -- One position in a pair's delivery stream is one admitted tessage: the loud backstop for the admission gate.
               CONSTRAINT IX_{tables.Prefix}_InboxStreamPosition UNIQUE ( {Tessage.SenderEndpointId}, {Tessage.DeliveryStreamSequenceNumber} )
           )

           -- One row per sender peer: the pair's admission high-water mark. The inbox admits only the next sequence
           -- number, first contact starting at 1 - what makes exactly-once in-order admission hold by construction.
           CREATE TABLE {tables.InboxDeliveryStreamAdmissions}
           (
               {Admissions.SenderEndpointId}           uniqueidentifier NOT NULL,
               {Admissions.LastAdmittedSequenceNumber} bigint           NOT NULL,

               CONSTRAINT PK_{tables.InboxDeliveryStreamAdmissions} PRIMARY KEY CLUSTERED ( {Admissions.SenderEndpointId} )
           )
       END
       IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('{tables.InboxTessages}') AND name = 'IX_{tables.Prefix}_InboxFailedMarks')
           CREATE INDEX IX_{tables.Prefix}_InboxFailedMarks ON {tables.InboxTessages} ({Tessage.Status}, {Tessage.MarkedFailedUtc}, {Tessage.GeneratedId})

       IF OBJECT_ID('{tables.TommandRunnerOwnership}', 'U') IS NULL
           CREATE TABLE {tables.TommandRunnerOwnership}
           (
               {Runner.Slot}         int              NOT NULL PRIMARY KEY CHECK ({Runner.Slot} = 1),
               {Runner.StoreId}      uniqueidentifier NOT NULL,
               {Runner.LockDomainId} uniqueidentifier NULL,
               {Runner.Generation}   uniqueidentifier NULL,
               {Runner.Location}     nvarchar(max)    NULL,
               {Runner.MachineId}    nvarchar(max)    NULL
           );
       """;
}
