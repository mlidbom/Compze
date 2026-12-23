using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>The tessages an outbox still has to deliver though their types are gone from this deployment: how many of each type wait for each<br/>
/// receiver, and the SQL that deletes them.</summary>
sealed class UndeliveredTessagesOfGoneTypes
{
   internal static readonly UndeliveredTessagesOfGoneTypes None = new([], []);

   ///<param name="goneTypes">The types that are gone, of tessages the outbox stores: also of those it has delivered already.</param>
   ///<param name="counts">How many undelivered tessages there are of them, by receiver.</param>
   ///<param name="sql">The SQL of the outbox.</param>
   internal static UndeliveredTessagesOfGoneTypes Create(IReadOnlyList<GoneType> goneTypes, IReadOnlyList<(int InternedTypeId, EndpointId ReceiverId, long Count)> counts, UndeliveredTessagesOfGoneTypesSql sql)
   {
      var undeliveredTypes = goneTypes.Where(type => counts.Any(it => it.InternedTypeId == type.InternedId)).ToList();
      if(undeliveredTypes.Count == 0) return None;
      return new UndeliveredTessagesOfGoneTypes([..counts.Select(it => (undeliveredTypes.Single(type => type.InternedId == it.InternedTypeId), it.ReceiverId, it.Count))],
                                                sql.DeletionStatements(undeliveredTypes));
   }

   UndeliveredTessagesOfGoneTypes(IReadOnlyList<(GoneType Type, EndpointId ReceiverId, long Count)> counts, IReadOnlyList<string> deletionStatements)
   {
      Counts = counts;
      DeletionStatements = deletionStatements;
   }

   internal IReadOnlyList<(GoneType Type, EndpointId ReceiverId, long Count)> Counts { get; }

   ///<summary>As <see cref="UndeliveredTessagesOfGoneTypesSql.DeletionStatements"/>: none when there are no such tessages.</summary>
   internal IReadOnlyList<string> DeletionStatements { get; }
}
