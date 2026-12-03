using Compze.Internals.Logging;

namespace Compze.DbPool._internal;

///<summary>Where one <see cref="DbPool"/> borrows its databases: it lends the pool an empty database for each reservation name,<br/>
/// and takes them all back when the pool is disposed. An <see cref="IDatabaseLenderFactory"/> creates one for each pool.<br/>
/// Disposing it releases what it holds in this process, and takes nothing back.</summary>
interface IDatabaseLender : IDisposable
{
   ///<summary>Lends the pool a reserved, empty database for <paramref name="reservationName"/>. The pool calls it once for each name, and<br/>
   /// again for the name only after a call for it threw. It logs through <paramref name="log"/>, the pool's own logger.</summary>
   LentDatabase Lend(string reservationName, ILogger log, CancellationToken cancellationToken);

   ///<summary><see cref="Lend"/>, for a caller that awaits it: a lender whose lending waits on the network holds no thread meanwhile.</summary>
   Task<LentDatabase> LendAsync(string reservationName, ILogger log, CancellationToken cancellationToken);

   ///<summary>Takes back every database lent, for other pools to reserve. Throws <see cref="DatabaseHeldPastItsReservationException"/><br/>
   /// when the pool held any of them past the end of its reservation, once it has taken them back.</summary>
   void TakeBackEverythingLent();
}
