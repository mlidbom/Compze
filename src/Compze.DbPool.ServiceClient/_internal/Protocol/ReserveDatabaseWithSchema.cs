using Compze.Tessaging.TessageTypes;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Asks the DbPool service for a database reserved for the pool <see cref="PoolId"/> under <see cref="ReservationName"/>, set up with the<br/>
/// tables <see cref="SchemaStatements"/> create, and empty but for them. A pool holds one database for each reservation name, so asking again,<br/>
/// as after a reply that was lost, gets the same database.</summary>
///<remarks>A tommand of its own, rather than <see cref="ReserveDatabase"/> with the statements added: each end refuses a tommand or answer with<br/>
/// a member it doesn't know, so a service and a client of different versions could reserve nothing. A service that predates this tommand<br/>
/// doesn't advertise it, which tells its client to reserve with <see cref="ReserveDatabase"/> and set the database up itself.</remarks>
sealed class ReserveDatabaseWithSchema : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<DatabaseReserved>
{
   internal ReserveDatabaseWithSchema(SqlEngine engine, Guid poolId, string reservationName, IReadOnlyList<string> schemaStatements)
   {
      Engine = engine;
      PoolId = poolId;
      ReservationName = reservationName;
      SchemaStatements = schemaStatements;
   }

   public SqlEngine Engine { get; private set; }
   public Guid PoolId { get; private set; }
   public string ReservationName { get; private set; } = string.Empty;

   ///<summary>The statements that create the tables the pool's users leave to the pool, in the order they run.</summary>
   public IReadOnlyList<string> SchemaStatements { get; private set; } = [];

   ReserveDatabaseWithSchema() {}
}
