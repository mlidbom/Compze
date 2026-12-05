using Compze.Internals.Logging;

namespace Compze.DbPool._internal;

///<summary>Where one <see cref="IDbPool"/> borrows its databases: it lends the pool a database for each reservation name, empty but for the<br/>
/// tables of the <see cref="DatabaseSchema"/> the pool declared for it, and takes them all back when the pool is disposed. An<br/>
/// <see cref="IDatabaseLenderFactory"/> creates one for each pool. Disposing it releases what it holds in this process, and takes nothing back.</summary>
interface IDatabaseLender : IDisposable
{
   ///<summary>Lends the pool a reserved database for <paramref name="reservationName"/>, set up with <paramref name="schema"/> and otherwise<br/>
   /// empty. The pool calls it once for each name, and again for the name only after a call for it threw. It logs through<br/>
   /// <paramref name="log"/>, the pool's own logger.</summary>
   LentDatabase Lend(string reservationName, DatabaseSchema schema, ILogger log, CancellationToken cancellationToken);

   ///<summary><see cref="Lend"/>, for a caller that awaits it: a lender whose lending waits on the network holds no thread meanwhile.</summary>
   Task<LentDatabase> LendAsync(string reservationName, DatabaseSchema schema, ILogger log, CancellationToken cancellationToken);

   ///<summary>Takes back every database lent, for other pools to reserve. Throws <see cref="DatabaseHeldPastItsReservationException"/><br/>
   /// when the pool held any of them past the end of its reservation, once it has taken them back.</summary>
   void TakeBackEverythingLent();
}
