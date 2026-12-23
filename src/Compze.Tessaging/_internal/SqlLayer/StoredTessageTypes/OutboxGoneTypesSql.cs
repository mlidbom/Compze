using System.Data.Common;
using System.Globalization;
using Compze.Tessaging.Endpoints;
using Dispatching = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessageDispatchingTableSchemaStrings;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.OutboxTessagesDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>The SQL that finds and deletes the tessages an outbox still has to deliver, for any receiver, though their types are gone from this<br/>
/// deployment: those that <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetUndeliveredTessagesForEndpointAsync"/> selects for one<br/>
/// receiver. The database engines share it, except how each writes false.</summary>
sealed class OutboxGoneTypesSql(EndpointTableSet tables, string falseLiteral)
{
   readonly EndpointTableSet _tables = tables;
   readonly string _falseLiteral = falseLiteral;

   ///<summary>Selects the interned ID of the type of every tessage in the outbox. It reads the tessages alone, whatever became of them: that costs<br/>
   /// less than half of what it does to leave out those already delivered.</summary>
   internal string InternedTypeIdsQuery => $"SELECT DISTINCT {Tessage.TypeId} FROM {_tables.OutboxTessages}";

   ///<summary>Counts the undelivered tessages of each of <paramref name="goneTypes"/>, by receiver. <see cref="ReadUndeliveredTessageCount"/> reads its rows.</summary>
   internal string UndeliveredTessageCountsQuery(IReadOnlyList<GoneType> goneTypes) =>
      $"""
       SELECT t.{Tessage.TypeId}, d.{Dispatching.EndpointId}, COUNT(*)
       FROM {_tables.OutboxTessages} t
       INNER JOIN {_tables.OutboxTessageDispatching} d ON d.{Dispatching.TessageId} = t.{Tessage.TessageId}
       WHERE t.{Tessage.TypeId} IN ({SqlList(goneTypes)})
         AND d.{Dispatching.IsReceived} = {_falseLiteral}
         AND d.{Dispatching.IsStranded} = {_falseLiteral}
       GROUP BY t.{Tessage.TypeId}, d.{Dispatching.EndpointId}
       """;

   internal static (int InternedTypeId, EndpointId ReceiverId, long Count) ReadUndeliveredTessageCount(DbDataReader reader) =>
      (reader.GetInt32(0), new EndpointId(reader.GetGuid(1)), Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture));

   ///<summary>Deletes the undelivered tessages of <paramref name="goneTypes"/>: first their deliveries, and then each tessage that no receiver's<br/>
   /// delivery needs any more. It leaves the received deliveries, one of which can be the predecessor of the next tessage to its receiver, and<br/>
   /// the stranded ones, which await explicit resolution.</summary>
   internal IReadOnlyList<string> DeletionStatements(IReadOnlyList<GoneType> goneTypes) =>
   [
      $"DELETE FROM {_tables.OutboxTessageDispatching} WHERE {Dispatching.IsReceived} = {_falseLiteral} AND {Dispatching.IsStranded} = {_falseLiteral} "
    + $"AND {Dispatching.TessageId} IN (SELECT {Tessage.TessageId} FROM {_tables.OutboxTessages} WHERE {Tessage.TypeId} IN ({SqlList(goneTypes)}));",
      $"DELETE FROM {_tables.OutboxTessages} WHERE {Tessage.TypeId} IN ({SqlList(goneTypes)}) "
    + $"AND NOT EXISTS (SELECT 1 FROM {_tables.OutboxTessageDispatching} d WHERE d.{Dispatching.TessageId} = {_tables.OutboxTessages}.{Tessage.TessageId});"
   ];

   static string SqlList(IReadOnlyList<GoneType> types) => string.Join(", ", types.Select(it => it.InternedId.ToString(CultureInfo.InvariantCulture)));
}
