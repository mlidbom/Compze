using Compze.Tessaging._internal.SqlLayer;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;
using Dispatch = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using Counter = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxDeliveryStreamCountersSchemaStrings;
using Held = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using Closure = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventTypeClosuresSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlOutboxSqlLayer
{
   const string PgSqlGuidType = "UUID";

   public static IReadOnlyList<string> SchemaCreationStatements(EndpointTableSet tables) =>
   [
      $"""
       CREATE TABLE IF NOT EXISTS {tables.OutboxTessages}
       (
         {Tessage.GeneratedId}       bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
         {Tessage.TypeId}            int                                 NOT NULL,
         {Tessage.TessageId}         {PgSqlGuidType}                     NOT NULL,
         {Tessage.SerializedTessage} TEXT                                NOT NULL,

         PRIMARY KEY ({Tessage.GeneratedId}),

         CONSTRAINT IX_{tables.OutboxTessages}_Unique_{Tessage.TessageId} UNIQUE ( {Tessage.TessageId} )
       )
       """,
      $"""
       CREATE TABLE  IF NOT EXISTS {tables.OutboxTessageDispatching}
       (
        {Dispatch.TessageId}                    {PgSqlGuidType} NOT NULL,
        {Dispatch.EndpointId}                   {PgSqlGuidType} NOT NULL,
        {Dispatch.DeliveryStreamSequenceNumber} bigint          NULL,
        {Dispatch.IsReceived}                   boolean         NOT NULL,
        {Dispatch.IsStranded}                   boolean         NOT NULL DEFAULT false,
        {Dispatch.RetryCount}                   integer         NOT NULL DEFAULT 0,
        {Dispatch.LastAttemptTime}              timestamptz     NULL,
        {Dispatch.FailureReason}                TEXT            NULL,


        PRIMARY KEY ( {Dispatch.TessageId}, {Dispatch.EndpointId}),
         FOREIGN KEY ({Dispatch.TessageId}) REFERENCES {tables.OutboxTessages} ({Tessage.TessageId}),

         -- One position in a pair's delivery stream is one tessage: the loud backstop for the outbox's numbering.
         CONSTRAINT IX_{tables.Prefix}_OutboxStreamPosition UNIQUE ( {Dispatch.EndpointId}, {Dispatch.DeliveryStreamSequenceNumber} )
       )
       """,
      //The rows the outbox's numbering has yet to number, which a round reads.
      $"""
       CREATE INDEX IF NOT EXISTS IX_{tables.Prefix}_OutboxUnnumbered ON {tables.OutboxTessageDispatching} ( {Dispatch.TessageId} )
           WHERE {Dispatch.DeliveryStreamSequenceNumber} IS NULL
       """,
      //One row per receiver peer: the last sequence number assigned in that pair's delivery stream, which a round of the outbox's
      //numbering advances as it numbers the pair's committed rows.
      $"""
       CREATE TABLE IF NOT EXISTS {tables.OutboxDeliveryStreamCounters}
       (
        {Counter.EndpointId}                 {PgSqlGuidType} NOT NULL,
        {Counter.LastAssignedSequenceNumber} bigint          NOT NULL,

        PRIMARY KEY ( {Counter.EndpointId} )
       )
       """,
      //One row, a mark, for each tevent held for a required peer. No foreign key: every deletion of a dispatching row would look for a mark.
      $"""
       CREATE TABLE IF NOT EXISTS {tables.OutboxHeldTevents}
       (
        {Held.EndpointId}    {PgSqlGuidType} NOT NULL,
        {Held.TessageId}     {PgSqlGuidType} NOT NULL,
        {Held.TypeClosureId} {PgSqlGuidType} NOT NULL,

        PRIMARY KEY ( {Held.EndpointId}, {Held.TessageId} )
       )
       """,
      //What could match the type of each held tevent as it was published: one row for each type in a type closure.
      $"""
       CREATE TABLE IF NOT EXISTS {tables.OutboxHeldTeventTypeClosures}
       (
        {Closure.TypeClosureId} {PgSqlGuidType} NOT NULL,
        {Closure.TypeId}        TEXT            NOT NULL
       )
       """
   ];
}
