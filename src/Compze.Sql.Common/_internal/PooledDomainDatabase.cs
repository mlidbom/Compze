namespace Compze.Sql.Common._internal;

///<summary>A container's domain database drawn from a test database pool: the database reserved for its name, in the pool of the root<br/>
/// container. Only the pool's branch of a domain database declaration registers it, so what registers after the declaration can tell<br/>
/// a pooled domain database from one that production's configuration names.</summary>
sealed class PooledDomainDatabase(PooledDatabaseConnectionStrings pool, string reservationName)
{
   readonly PooledDatabaseConnectionStrings _pool = pool;
   readonly string _reservationName = reservationName;

   ///<summary>The number of the endpoint <paramref name="endpointId"/> among the endpoints that join this database, from 1, or null<br/>
   /// when the pool leaves the schema to the database's users: see <see cref="PooledDatabaseConnectionStrings.NumberOfAnEndpointJoining"/>.</summary>
   internal int? NumberOfAnEndpointJoining(Guid endpointId) => _pool.NumberOfAnEndpointJoining(_reservationName, endpointId);
}
