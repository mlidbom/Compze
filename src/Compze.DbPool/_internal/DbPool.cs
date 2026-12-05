using Compze.DbPool._private;
using Compze.DbPool._internal.Tasks;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

#pragma warning disable CA1724 //I don't care that the class uses the same name as the namespace

namespace Compze.DbPool._internal;

///<summary>The one implementation of <see cref="IDbPool"/>: it reserves its databases from an <see cref="IDatabaseLender"/>, as each<br/>
/// database's package creates it.</summary>
sealed partial class DbPool : IDbPool
{
   ///<summary>How long a pool's reservations last unless its creator says otherwise: 65 seconds, or 10 minutes when a debugger is attached as the<br/>
   /// pool is created, so that a test stopped at a breakpoint keeps its databases.</summary>
   internal static TimeSpan DefaultReservationLength => System.Diagnostics.Debugger.IsAttached ? TimeSpan.FromMinutes(10) : TimeSpan.FromSeconds(65);

   ///<summary>A pool whose reservations last <paramref name="reservationLength"/>, else <see cref="DefaultReservationLength"/>, borrowing its<br/>
   /// databases from the lender <paramref name="lenderFor"/> creates for that length: how each database's package creates its pools.</summary>
   internal static IDbPool ReservingFrom(Func<TimeSpan, IDatabaseLender> lenderFor, TimeSpan? reservationLength)
   {
      var length = reservationLength ?? DefaultReservationLength;
      ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(length, TimeSpan.Zero, nameof(reservationLength));
      return new DbPool(lenderFor(length));
   }

   ///<summary>Where the pool borrows its databases.</summary>
   readonly IDatabaseLender _lender;

   DbPool(IDatabaseLender lender) => _lender = lender;

   readonly NeverDisposedPoolDetector _neverDisposedPoolDetector = new();

   ///<summary>Whether <see cref="Dispose"/> has begun: read and written under the pool's lock.</summary>
   bool _disposed;

   ///<summary>How long a call waits for another call that is reserving and resetting the database for the same reservation name, and<br/>
   /// <see cref="Dispose"/> for the calls still doing so: longer than a reservation waits for a free database, and<br/>
   /// than a reset takes on a server that a test suite keeps busy.</summary>
   static readonly WaitTimeout WaitForAnotherCallsPreparation = new(TimeSpan.FromMinutes(2));

   ///<summary>The pool's lock: held only to read and change the reservations, never while a database is reserved or reset.</summary>
   readonly IAwaitableThreadShared<Reservations> _reservations = IAwaitableThreadShared.New(new Reservations(), LockTimeout.Seconds(30));

   ///<inheritdoc/>
   public void DeclareSchema(string reservationName, IReadOnlyList<string> statements) =>
      _reservations.Update(reservations =>
      {
         ObjectDisposedException.ThrowIf(_disposed, this);
         reservations.For(reservationName).Declare(reservationName, statements);
      });

   ///<inheritdoc/>
   public string ConnectionStringFor(string reservationName, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var (reservation, thisCallPreparesIt) = _reservations.UpdateWhen(
         reservations => !reservations.IsBeingPrepared(reservationName),
         reservations =>
         {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var reservation = reservations.For(reservationName);
            return (reservation, reservation.TryBeginPreparation());
         },
         cancellationToken, timeout: WaitForAnotherCallsPreparation);

      if(thisCallPreparesIt) Prepare(reservation, reservationName, cancellationToken);
      return reservation.ConnectionString;
   }

   ///<inheritdoc/>
   public async Task<string> ConnectionStringForAsync(string reservationName, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var (reservation, thisCallPreparesIt) = await _reservations.UpdateWhenAsync(
         reservations => !reservations.IsBeingPrepared(reservationName),
         reservations =>
         {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var reservation = reservations.For(reservationName);
            return (reservation, reservation.TryBeginPreparation());
         },
         cancellationToken, timeout: WaitForAnotherCallsPreparation).caf();

      if(thisCallPreparesIt) await PrepareAsync(reservation, reservationName, cancellationToken).caf();
      return reservation.ConnectionString;
   }

   ///<summary>Borrows a database for <paramref name="reservation"/> outside the pool's lock. Whether it succeeds or throws, it ends the<br/>
   /// preparation, so that the calls waiting for it go on.</summary>
   void Prepare(Reservation reservation, string reservationName, CancellationToken cancellationToken)
   {
      LentDatabase? lentDatabase = null;
      try
      {
         lentDatabase = _lender.Lend(reservationName, reservation.Schema, cancellationToken);
      }
      finally
      {
         _reservations.Update(_ => reservation.EndPreparation(lentDatabase));
      }
   }

   ///<summary><see cref="Prepare"/>, awaiting the lender.</summary>
   async Task PrepareAsync(Reservation reservation, string reservationName, CancellationToken cancellationToken)
   {
      LentDatabase? lentDatabase = null;
      try
      {
         lentDatabase = await _lender.LendAsync(reservationName, reservation.Schema, cancellationToken).caf();
      }
      finally
      {
         _reservations.Update(_ => reservation.EndPreparation(lentDatabase));
      }
   }

   ///<summary>Returns the pool's databases for other pools to reserve, once the calls still reserving or resetting one are done. Throws<br/>
   /// if the pool held any of them past the end of its reservation, since another pool may then have reset it while it was still in use.</summary>
   public void Dispose()
   {
      using var disposalLock = _reservations.Monitor.TakeUpdateLockWhen(() => _reservations.Read(it => !it.AnyIsBeingPrepared), waitTimeout: WaitForAnotherCallsPreparation);
      if(_disposed) return;
      _disposed = true;
      _neverDisposedPoolDetector.Dispose();
      try
      {
#pragma warning disable CA1065 // Magnus's decision, 2026-11-27: a pool that held a database past its reservation fails loudly here, at its end, since another pool may have reset the database while it was in use. A log entry would go unread.
         _lender.TakeBackEverythingLent();
#pragma warning restore CA1065
      }
      finally { _lender.Dispose(); }
   }
}
