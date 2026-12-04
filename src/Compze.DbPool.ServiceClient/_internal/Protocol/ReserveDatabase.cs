using Compze.Tessaging.TessageTypes;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Asks the DbPool service for a database reserved for the pool <see cref="PoolId"/> under <see cref="ReservationName"/>, empty but for<br/>
/// the tables <see cref="SchemaStatements"/> create. A pool holds one database for each reservation name, so asking again, as after a<br/>
/// reply that was lost, gets the same database.</summary>
sealed class ReserveDatabase : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<DatabaseReserved>
{
   internal ReserveDatabase(SqlEngine engine, Guid poolId, string reservationName, IReadOnlyList<string> schemaStatements)
   {
      Engine = engine;
      PoolId = poolId;
      ReservationName = reservationName;
      SchemaStatements = schemaStatements;
   }

   public SqlEngine Engine { get; private set; }
   public Guid PoolId { get; private set; }
   public string ReservationName { get; private set; } = string.Empty;

   ///<summary>The statements that create the tables the pool's users leave to the pool, in the order they run: none for an empty database,<br/>
   /// as from a client of version 0.3.0 or older, which sends none.</summary>
   public IReadOnlyList<string> SchemaStatements { get; private set; } = [];

   ReserveDatabase() {}
}
