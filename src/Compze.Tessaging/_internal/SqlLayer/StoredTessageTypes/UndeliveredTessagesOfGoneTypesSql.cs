using System.Data.Common;
using System.Globalization;
using Compze.Tessaging.Endpoints;
using Dispatching = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using Held = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxHeldTeventsSchemaStrings;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>The SQL that finds and deletes the tessages an outbox still has to deliver, for any receiver, though their types are gone from this<br/>
/// deployment: those that <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetUndeliveredTessagesForEndpointAsync"/> selects for one<br/>
/// receiver, and those that are held for one (<see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetHeldTeventsAsync"/>).</summary>
sealed class UndeliveredTessagesOfGoneTypesSql(EndpointTableSet tables, DeletionSqlDialect dialect)
{
   readonly EndpointTableSet _tables = tables;
   readonly string _falseLiteral = dialect.FalseLiteral;

   ///<summary>Selects the interned ID of the type of every tessage in the outbox. It reads the tessages alone, whatever became of them:<br/>
   /// reading their deliveries too, to leave out the received ones, takes several times as long.</summary>
   internal string InternedTypeIdsQuery => $"SELECT DISTINCT {Tessage.TypeId} FROM {_tables.OutboxTessages}";

   ///<summary>Counts the undelivered tessages of each of <paramref name="goneTypes"/>, by receiver, and how many of them are held.<br/>
   /// <see cref="ReadUndeliveredTessageCount"/> reads its rows.</summary>
   internal string UndeliveredTessageCountsQuery(IReadOnlyList<GoneType> goneTypes) =>
      $"""
       SELECT t.{Tessage.TypeId}, d.{Dispatching.EndpointId}, COUNT(*), COUNT(h.{Held.TessageId})
       FROM {_tables.OutboxTessages} t
       INNER JOIN {_tables.OutboxTessageDispatching} d ON d.{Dispatching.TessageId} = t.{Tessage.TessageId}
       LEFT JOIN {_tables.OutboxHeldTevents} h ON h.{Held.EndpointId} = d.{Dispatching.EndpointId} AND h.{Held.TessageId} = d.{Dispatching.TessageId}
       WHERE t.{Tessage.TypeId} IN ({GoneType.SqlListOfInternedIds(goneTypes)})
         AND d.{Dispatching.IsReceived} = {_falseLiteral}
         AND d.{Dispatching.IsStranded} = {_falseLiteral}
       GROUP BY t.{Tessage.TypeId}, d.{Dispatching.EndpointId}
       """;

   internal static (int InternedTypeId, EndpointId ReceiverId, long Count, long HeldCount) ReadUndeliveredTessageCount(DbDataReader reader) =>
      (reader.GetInt32(0), new EndpointId(reader.GetGuid(1)), ReadCount(reader, 2), ReadCount(reader, 3));

   static long ReadCount(DbDataReader reader, int column) => Convert.ToInt64(reader.GetValue(column), CultureInfo.InvariantCulture);

   ///<summary>Deletes the undelivered tessages of <paramref name="goneTypes"/>: first what marks some of them as held, then their deliveries,<br/>
   /// and then each tessage that no receiver's delivery needs any more. It leaves the received deliveries, one of which can be the predecessor<br/>
   /// of the next tessage to its receiver, and the stranded ones, which await explicit resolution.</summary>
   ///<remarks>The marks come first: while a delivery is left, the endpoint doesn't start without its type.</remarks>
   ///<param name="goneTypes">The types that are gone.</param>
   ///<param name="anyIsHeld">Whether any of the tessages is held.</param>
   internal IReadOnlyList<string> DeletionStatements(IReadOnlyList<GoneType> goneTypes, bool anyIsHeld)
   {
      var internedTypeIds = GoneType.SqlListOfInternedIds(goneTypes);
      var tessageIds = $"SELECT {Tessage.TessageId} FROM {_tables.OutboxTessages} WHERE {Tessage.TypeId} IN ({internedTypeIds})";
      string[] deleteMarks = anyIsHeld ? [$"DELETE FROM {_tables.OutboxHeldTevents} WHERE {Held.TessageId} IN ({tessageIds});"] : [];
      return
      [
         ..deleteMarks,
         $"DELETE FROM {_tables.OutboxTessageDispatching} WHERE {Dispatching.IsReceived} = {_falseLiteral} AND {Dispatching.IsStranded} = {_falseLiteral} "
       + $"AND {Dispatching.TessageId} IN ({tessageIds});",
         $"DELETE FROM {_tables.OutboxTessages} WHERE {Tessage.TypeId} IN ({internedTypeIds}) "
       + $"AND NOT EXISTS (SELECT 1 FROM {_tables.OutboxTessageDispatching} d WHERE d.{Dispatching.TessageId} = {_tables.OutboxTessages}.{Tessage.TessageId});"
      ];
   }
}
