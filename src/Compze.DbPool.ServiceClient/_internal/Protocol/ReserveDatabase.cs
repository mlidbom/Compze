using System.Text.Json.Serialization;
using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Asks the DbPool service for a database reserved for the pool <see cref="DbPoolServiceRequest.PoolId"/> under<br/>
/// <see cref="ReservationName"/>, set up with the tables <see cref="SchemaStatements"/> create, and empty but for them. A pool holds one<br/>
/// database for each reservation name, so asking again, as after an answer that was lost, gets the same database.</summary>
sealed class ReserveDatabase : RequestAnsweredWith<DatabaseReserved>
{
   [JsonConstructor]
   internal ReserveDatabase(SqlEngine engine, Guid poolId, string reservationName, IReadOnlyList<string> schemaStatements) : base(engine, poolId)
   {
      ReservationName = reservationName;
      SchemaStatements = schemaStatements;
   }

   public string ReservationName { get; }

   ///<summary>The statements that create the tables the pool's users leave to the pool, in the order they run: none for an empty database.</summary>
   public IReadOnlyList<string> SchemaStatements { get; }
}
