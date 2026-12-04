using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.SqlLayer;

///<summary>The numbers a test database pool gives the exactly-once endpoints that join one of its databases, by which their tables<br/>
/// are named instead of by the endpoints' names (<see cref="EndpointTableSet.Numbered"/>). A Tessaging provider's SQL layer registers it<br/>
/// when the container's domain database comes from such a pool: see <see cref="EndpointTableNumberingRegistrar.NumberEndpointTablesWhenPooled{TPooledDatabase}"/>.</summary>
class EndpointTableNumbering(Func<EndpointId, int?> numberOf)
{
   readonly Func<EndpointId, int?> _numberOf = numberOf;

   ///<summary>The tables of <paramref name="endpoint"/>: named by its number when the pool gives it one, and after it when the pool<br/>
   /// leaves the schema to the database's users, as production does.</summary>
   internal EndpointTableSet TableSetFor(EndpointConfiguration endpoint) =>
      _numberOf(endpoint.Id) is {} number ? EndpointTableSet.Numbered(endpoint, number) : EndpointTableSet.For(endpoint);
}
