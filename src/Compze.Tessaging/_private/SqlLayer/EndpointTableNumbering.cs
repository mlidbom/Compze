using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.SqlLayer;

///<summary>The numbers a test database pool gives the exactly-once endpoints that join one of its databases, by which their tables<br/>
/// are named instead of by the endpoints' names (<see cref="EndpointTableSet.Numbered(string, int)"/>), or none, as in production. A Tessaging<br/>
/// provider's SQL layer registers it: see <see cref="EndpointTableNumberingRegistrar.NumberingEndpointTables{TPooledDatabase}"/>.</summary>
class EndpointTableNumbering(Func<EndpointId, int?> numberOf)
{
   ///<summary>The numbering of a domain database that no test database pool sets up, as in production: every endpoint's tables are<br/>
   /// named after it.</summary>
   internal static readonly EndpointTableNumbering NoNumbers = new(_ => null);

   readonly Func<EndpointId, int?> _numberOf = numberOf;

   ///<summary>The tables of <paramref name="endpoint"/>: named by its number when the pool gives it one, and after it when the pool<br/>
   /// leaves the schema to the database's users, as production does.</summary>
   internal EndpointTableSet TableSetFor(EndpointConfiguration endpoint) => TableSetOf(endpoint.Name, endpoint.Id);

   ///<summary>As <see cref="TableSetFor"/>, for the endpoint named <paramref name="endpointName"/> whose id is <paramref name="endpointId"/>, as<br/>
   /// the domain database's endpoint catalog lists it.</summary>
   internal EndpointTableSet TableSetOf(string endpointName, EndpointId endpointId) =>
      _numberOf(endpointId) is {} number ? EndpointTableSet.Numbered(endpointName, number) : EndpointTableSet.Named(endpointName);
}
