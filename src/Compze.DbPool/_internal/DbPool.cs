using Compze.Contracts;
using Compze.DbPool.SystemCE;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

#pragma warning disable CA1724 //I don't care that the class uses the same name as the namespace

namespace Compze.DbPool._internal;

///<summary>The one implementation of <see cref="IDbPool"/>: it reserves its databases from an <see cref="IDatabaseLender"/>, as each<br/>
/// database's package creates it.</summary>
sealed partial class DbPool : StrictlyManagedResourceBase<DbPool>, IDbPool
{
   ///<summary>How long a pool's reservations last unless its creator says otherwise: 65 seconds, or 10 minutes when a debugger is attached as the<br/>
   /// pool is created, so that a test stopped at a breakpoint keeps its databases.</summary>
   internal static TimeSpan DefaultReservationLength => System.Diagnostics.Debugger.IsAttached ? 10.Minutes() : 65.Seconds();

   ///<summary>A pool whose reservations last <paramref name="reservationLength"/>, else <see cref="DefaultReservationLength"/>, borrowing its<br/>
   /// databases from the lender <paramref name="lenderFor"/> creates for that length: how each database's package creates its pools.</summary>
   internal static IDbPool ReservingFrom(Func<TimeSpan, IDatabaseLender> lenderFor, TimeSpan? reservationLength)
   {
      var length = reservationLength ?? DefaultReservationLength;
      Contract.Argument.Assert(length > TimeSpan.Zero);
      return new DbPool(lenderFor(length));
   }

   ///<summary>Where the pool borrows its databases.</summary>
   readonly IDatabaseLender _lender;

   DbPool(IDatabaseLender lender) : base(forceStackTraceAllocation: false) => _lender = lender;

   ///<summary>How long a call waits for another call that is reserving and resetting the database for the same reservation name, and<br/>
   /// <see cref="Dispose"/> for the calls still doing so: longer than a reservation waits for a free database, and<br/>
   /// than a reset takes on a server that a test suite keeps busy.</summary>
   static readonly WaitTimeout WaitForAnotherCallsPreparation = new(2.Minutes());

   ///<summary>The pool's lock: held only to read and change the reservations, never while a database is reserved or reset.</summary>
   readonly IAwaitableThreadShared<Reservations> _reservations = IAwaitableThreadShared.New(new Reservations(), LockTimeout.Seconds(30));

   ILogger _log = CompzeLogger.For<DbPool>();

   ///<inheritdoc/>
   public void SetLogLevel(LogLevel logLevel) => _reservations.Update(_ => _log = _log.WithLogLevel(logLevel));

   ///<inheritdoc/>
   public void DeclareSchema(string reservationName, IReadOnlyList<string> statements) =>
      _reservations.Update(reservations =>
      {
         Contract.State.NotDisposed(Disposed, this);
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
            Contract.State.NotDisposed(Disposed, this);
            var reservation = reservations.For(reservationName);
            return (reservation, reservation.TryBeginPreparation());
         },
         cancellationToken, timeout: WaitForAnotherCallsPreparation);

      if(thisCallPreparesIt) Prepare(reservation, reservationName, cancellationToken);
      return reservation.LentDatabase._assert().NotNull().ConnectionString;
   }

   ///<inheritdoc/>
   public async Task<string> ConnectionStringForAsync(string reservationName, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var (reservation, thisCallPreparesIt) = await _reservations.UpdateWhenAsync(
         reservations => !reservations.IsBeingPrepared(reservationName),
         reservations =>
         {
            Contract.State.NotDisposed(Disposed, this);
            var reservation = reservations.For(reservationName);
            return (reservation, reservation.TryBeginPreparation());
         },
         cancellationToken, timeout: WaitForAnotherCallsPreparation).caf();

      if(thisCallPreparesIt) await PrepareAsync(reservation, reservationName, cancellationToken).caf();
      return reservation.LentDatabase._assert().NotNull().ConnectionString;
   }

   ///<summary>Borrows a database for <paramref name="reservation"/> outside the pool's lock. Whether it succeeds or throws, it ends the<br/>
   /// preparation, so that the calls waiting for it go on.</summary>
   void Prepare(Reservation reservation, string reservationName, CancellationToken cancellationToken)
   {
      LentDatabase? lentDatabase = null;
      try
      {
         lentDatabase = _lender.Lend(reservationName, reservation.Schema, _log, cancellationToken);
         _log.Info($"Reserved pool database: {lentDatabase.Name}");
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
         lentDatabase = await _lender.LendAsync(reservationName, reservation.Schema, _log, cancellationToken).caf();
         _log.Info($"Reserved pool database: {lentDatabase.Name}");
      }
      finally
      {
         _reservations.Update(_ => reservation.EndPreparation(lentDatabase));
      }
   }

   ///<summary>Returns the pool's databases for other pools to reserve, once the calls still reserving or resetting one are done. Throws<br/>
   /// if the pool held any of them past the end of its reservation, since another pool may then have reset it while it was still in use.</summary>
   public override void Dispose()
   {
      using var disposalLock = _reservations.Monitor.TakeUpdateLockWhen(() => _reservations.Read(it => !it.AnyIsBeingPrepared), waitTimeout: WaitForAnotherCallsPreparation);
      if(Disposed) return;
      base.Dispose();
      try
      {
#pragma warning disable CA1065 // Magnus's decision, 2026-11-27: a pool that held a database past its reservation fails loudly here, at its end, since another pool may have reset the database while it was in use. A log entry would go unread.
         _lender.TakeBackEverythingLent();
#pragma warning restore CA1065
      }
      finally { _lender.Dispose(); }
   }
}
