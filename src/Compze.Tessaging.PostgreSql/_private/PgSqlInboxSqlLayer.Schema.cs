using Compze.Tessaging._internal.SqlLayer;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlInboxSqlLayer
{
   const string PgSqlGuidType = "UUID";

   public static IReadOnlyList<string> SchemaCreationStatements(EndpointTableSet tables) =>
   [
      $"""
       CREATE TABLE IF NOT EXISTS {tables.TommandRunnerOwnership}
       (
           {Runner.Slot}         int             NOT NULL PRIMARY KEY CHECK ({Runner.Slot} = 1),
           {Runner.StoreId}      {PgSqlGuidType} NOT NULL,
           {Runner.LockDomainId} {PgSqlGuidType} NULL,
           {Runner.Generation}   {PgSqlGuidType} NULL,
           {Runner.Location}     text            NULL,
           {Runner.MachineId}    text            NULL
       )
       """,
      $"""
       CREATE TABLE IF NOT EXISTS {tables.InboxTessages}
       (
           {Tessage.GeneratedId}                  bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
           {Tessage.TypeId}                       int                                 NOT NULL,
           {Tessage.TessageId}                    {PgSqlGuidType}                     NOT NULL,
           {Tessage.SenderEndpointId}             {PgSqlGuidType}                     NOT NULL,
           {Tessage.DeliveryStreamSequenceNumber} bigint                              NOT NULL,
           {Tessage.Status}                       smallint                            NOT NULL,
           {Tessage.Body}                         text                                NOT NULL,
           {Tessage.ExceptionCount}               int                                 NOT NULL  DEFAULT 0,
           {Tessage.ExceptionType}                varchar(500)                        NULL,
           {Tessage.ExceptionStackTrace}          text                                NULL,
           {Tessage.ExceptionMessage}             text                                NULL,
           {Tessage.FailingDurationMilliseconds}      bigint                              NOT NULL  DEFAULT 0,
           {Tessage.FailedWrappedTeventTypeId}    int                                 NULL,
           {Tessage.MarkedFailedUtc}              timestamptz                         NULL,
           {Tessage.AttemptNumber}                int                                 NULL,
           {Tessage.AttemptGeneration}            {PgSqlGuidType}                     NULL,
           {Tessage.AttemptPhase}                 smallint                            NULL,
           {Tessage.RetryDueUtc}                  timestamptz                         NULL,
           {Tessage.LastFailureUtc}               timestamptz                         NULL,
           {Tessage.LastFailureWasTimeout}       boolean                             NULL,


           PRIMARY KEY ( {Tessage.GeneratedId} ),

           CONSTRAINT IX_{tables.InboxTessages}_Unique_{Tessage.TessageId} UNIQUE ( {Tessage.TessageId} ),

           -- One position in a pair's delivery stream is one admitted tessage: the loud backstop for the admission gate.
           CONSTRAINT IX_{tables.Prefix}_InboxStreamPosition UNIQUE ( {Tessage.SenderEndpointId}, {Tessage.DeliveryStreamSequenceNumber} )
       )
       """,
      $"CREATE INDEX IF NOT EXISTS IX_{tables.Prefix}_InboxFailedMarks ON {tables.InboxTessages} ({Tessage.Status}, {Tessage.MarkedFailedUtc}, {Tessage.GeneratedId})",
      //One row per sender peer: the pair's admission high-water mark. The inbox admits only the next sequence number, first contact
      //starting at 1 - what makes exactly-once in-order admission hold by construction.
      $"""
       CREATE TABLE IF NOT EXISTS {tables.InboxDeliveryStreamAdmissions}
       (
           {Admissions.SenderEndpointId}           {PgSqlGuidType} NOT NULL,
           {Admissions.LastAdmittedSequenceNumber} bigint          NOT NULL,

           PRIMARY KEY ( {Admissions.SenderEndpointId} )
       )
       """
   ];
}
