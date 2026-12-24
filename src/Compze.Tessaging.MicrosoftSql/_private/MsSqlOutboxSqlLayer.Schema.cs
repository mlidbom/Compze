using Compze.Tessaging._internal.SqlLayer;
using Outbox = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;
using Dispatching = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using Counter = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using Held = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using Closure = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventTypeClosuresSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlOutboxSqlLayer
{
   public static string SchemaCreationSql(EndpointTableSet tables) =>
      $"""

       IF NOT EXISTS (select name from sys.tables where name = '{tables.OutboxTessages}')
       BEGIN
           CREATE TABLE {tables.OutboxTessages}
           (
               {Outbox.GeneratedId}       bigint IDENTITY(1,1) NOT NULL,
               {Outbox.TypeId}            int                  NOT NULL,
               {Outbox.TessageId}         uniqueidentifier     NOT NULL,
               {Outbox.SerializedTessage} nvarchar(MAX)        NOT NULL,

               CONSTRAINT PK_{tables.OutboxTessages} PRIMARY KEY CLUSTERED ( [{Outbox.GeneratedId}] ASC ),

               CONSTRAINT IX_{tables.OutboxTessages}_Unique_{Outbox.TessageId} UNIQUE ( {Outbox.TessageId} )
           )

           CREATE TABLE {tables.OutboxTessageDispatching}
           (
               {Dispatching.TessageId}                    uniqueidentifier NOT NULL,
               {Dispatching.EndpointId}                   uniqueidentifier NOT NULL,
               {Dispatching.DeliveryStreamSequenceNumber} bigint           NULL,
               {Dispatching.IsReceived}                   bit              NOT NULL,
               {Dispatching.IsStranded}                   bit              NOT NULL DEFAULT 0,
               {Dispatching.RetryCount}                   int              NOT NULL DEFAULT 0,
               {Dispatching.LastAttemptTime}              datetime2        NULL,
               {Dispatching.FailureReason}                nvarchar(MAX)    NULL,

               CONSTRAINT PK_{tables.OutboxTessageDispatching} PRIMARY KEY CLUSTERED( {Dispatching.TessageId}, {Dispatching.EndpointId})
                   WITH (ALLOW_ROW_LOCKS  = ON, ALLOW_PAGE_LOCKS  = OFF),

               CONSTRAINT FK_{tables.OutboxTessageDispatching}_{Dispatching.TessageId} FOREIGN KEY ( {Dispatching.TessageId} )  REFERENCES {tables.OutboxTessages} ({Outbox.TessageId})
           )

           -- One position in a pair's delivery stream is one tessage: the loud backstop for the outbox's numbering. Filtered, since a
           -- unique index holds one null at most, and each row waits for its number with a null.
           CREATE UNIQUE INDEX IX_{tables.Prefix}_OutboxStreamPosition ON {tables.OutboxTessageDispatching} ( {Dispatching.EndpointId}, {Dispatching.DeliveryStreamSequenceNumber} )
               WHERE {Dispatching.DeliveryStreamSequenceNumber} IS NOT NULL

           -- The rows the outbox's numbering has yet to number, which a round reads. It holds the filter's column, so that a read
           -- through it needs no lookup of each row in the table.
           CREATE INDEX IX_{tables.Prefix}_OutboxUnnumbered ON {tables.OutboxTessageDispatching} ( {Dispatching.TessageId}, {Dispatching.EndpointId} )
               INCLUDE ( {Dispatching.IsStranded}, {Dispatching.DeliveryStreamSequenceNumber} )
               WHERE {Dispatching.DeliveryStreamSequenceNumber} IS NULL

           -- One row per receiver peer: the last sequence number assigned in that pair's delivery stream, which a round of the
           -- outbox's numbering advances as it numbers the pair's committed rows.
           CREATE TABLE {tables.OutboxDeliveryStreamCounters}
           (
               {Counter.EndpointId}                 uniqueidentifier NOT NULL,
               {Counter.LastAssignedSequenceNumber} bigint           NOT NULL,

               CONSTRAINT PK_{tables.OutboxDeliveryStreamCounters} PRIMARY KEY CLUSTERED ( {Counter.EndpointId} )
           )
       END

       -- Created apart from the tables above, which a database that an earlier version used has already.
       IF NOT EXISTS (select name from sys.tables where name = '{tables.OutboxHeldTevents}')
       BEGIN
           -- One row, a mark, for each tevent held for a required peer. No foreign key: every deletion of a dispatching row would look for a mark.
           CREATE TABLE {tables.OutboxHeldTevents}
           (
               {Held.EndpointId}    uniqueidentifier NOT NULL,
               {Held.TessageId}     uniqueidentifier NOT NULL,
               {Held.TypeClosureId} uniqueidentifier NOT NULL,

               CONSTRAINT PK_{tables.OutboxHeldTevents} PRIMARY KEY CLUSTERED ( {Held.EndpointId}, {Held.TessageId} )
           )

           -- What could match the type of each held tevent as it was published: one row for each type in a type closure.
           CREATE TABLE {tables.OutboxHeldTeventTypeClosures}
           (
               {Closure.TypeClosureId} uniqueidentifier NOT NULL,
               {Closure.TypeId}        nvarchar(MAX)    NOT NULL
           )
       END

       """;
}
