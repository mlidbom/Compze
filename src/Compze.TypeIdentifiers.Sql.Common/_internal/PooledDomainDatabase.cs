namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>A container's domain database drawn from a test database pool: the database reserved for its name, in the pool of the root<br/>
/// container. Only the pool's branch of a domain database declaration registers it, so what registers after the declaration can tell<br/>
/// a pooled domain database from a production one, which application configuration or the declaration's connection string names.</summary>
sealed class PooledDomainDatabase(PooledDatabases pool, string reservationName)
{
   readonly PooledDatabases _pool = pool;
   readonly string _reservationName = reservationName;

   ///<summary>The number of the endpoint <paramref name="endpointId"/> among the endpoints that join this database, from 1, or null<br/>
   /// when the pool leaves the schema to the database's users: see <see cref="PooledDatabases.NumberOfAnEndpointJoining"/>.</summary>
   internal int? NumberOfAnEndpointJoining(Guid endpointId) => _pool.NumberOfAnEndpointJoining(_reservationName, endpointId);

   ///<summary>Hands <paramref name="statements"/>, which create the tables of a container that uses this database, to the pool when it sets<br/>
   /// the schema up, and returns those the container's schema manager runs itself: see<br/>
   /// <see cref="PooledDatabases.StatementsLeftToTheContainer"/>.</summary>
   internal IReadOnlyList<string> StatementsLeftToTheContainer(IReadOnlyList<string> statements) => _pool.StatementsLeftToTheContainer(_reservationName, statements);
}
