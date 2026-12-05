using Compze.DbPool._private;

namespace Compze.DbPool._internal;

///<summary>Creates the <see cref="IDatabaseLender"/>s of pools that share their databases with every pool on this machine, reserved in the<br/>
/// machine-wide state and reset in the pool's own process through an <see cref="IDbPoolSqlLayer"/>: the SQLite providers'.</summary>
static class MachineWideDatabaseLenders
{
   ///<summary>The lender of a pool whose databases <paramref name="sqlLayer"/> creates and resets, and whose reservations last<br/>
   /// <paramref name="reservationLength"/>.</summary>
   internal static IDatabaseLender For(IDbPoolSqlLayer sqlLayer, TimeSpan reservationLength) => new MachineWideDatabaseLender(sqlLayer, reservationLength);
}
