using Compze.Contracts;
using Compze.DbPool.SystemCE;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.DbPool._internal;

#pragma warning disable CA1724 //I don't care that the class uses the same name as the namespace

namespace Compze.DbPool;

public partial class DbPool : StrictlyManagedResourceBase<DbPool>
{
   ///<summary>Registers the pool, whose reservations last <paramref name="reservationLength"/>, and which reserves from the DbPool service at<br/>
   /// <paramref name="service"/>, or where the process finds it when that is null, if its provider's lenders use a service.</summary>
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar, TimeSpan reservationLength, DbPoolServiceAddress? service) =>
      registrar.Register(Singleton.For<DbPool>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy((IDatabaseLenderFactory lenders) => new DbPool(lenders.CreateLender(reservationLength, service))));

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

   ///<summary>Sets the level from which this pool logs, such as <see cref="LogLevel.Warning"/> to leave out its log of each<br/>
   /// reservation. Other pools in the process keep theirs.</summary>
   public void SetLogLevel(LogLevel logLevel) => _reservations.Update(_ => _log = _log.WithLogLevel(logLevel));

   ///<summary>Declares <paramref name="statements"/>, which create tables that a container using the database reserved for<br/>
   /// <paramref name="reservationName"/> leaves to the pool, to the schema the pool sets the database up with as it reserves it.<br/>
   /// Statements declared before are declared once. Once the database is reserved, its schema can't change: statements it lacks throw.</summary>
   internal void DeclareSchema(string reservationName, IReadOnlyList<string> statements) =>
      _reservations.Update(reservations =>
      {
         Contract.State.NotDisposed(Disposed, this);
         reservations.For(reservationName).Declare(reservationName, statements);
      });

   ///<summary>The connection string of the database this pool holds for <paramref name="reservationName"/>: reserved and emptied<br/>
   /// by the first call for the name, the same database on every later call.</summary>
   ///<remarks>A pool that sets the schemas up, as test databases registered with <see cref="TestDatabaseSchemas.SetUpByThePool"/> do,<br/>
   /// has the first call set the database up with the tables of the containers that use it.</remarks>
   ///<remarks>The first call for a name reserves and resets its database without holding the pool's lock, so calls for other names<br/>
   /// don't wait for it: a reset can take seconds on a busy server. Calls for the same name wait until its database is ready.</remarks>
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

   ///<summary><see cref="ConnectionStringFor"/>, for a caller that awaits it: while the database is reserved, or while another call prepares<br/>
   /// it, the caller holds no thread. Through the DbPool service, a reservation is a call across the network.</summary>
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
