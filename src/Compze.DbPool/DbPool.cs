using Compze.Contracts;
using Compze.DbPool.SystemCE;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.DbPool._private;

#pragma warning disable CA1724 //I don't care that the class uses the same name as the namespace

namespace Compze.DbPool;

public partial class DbPool : StrictlyManagedResourceBase<DbPool>
{
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar, TimeSpan reservationLength) =>
      registrar.Register(Singleton.For<DbPool>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy((IDbPoolSqlLayer sqlLayer) => new DbPool(sqlLayer, reservationLength)));

   readonly IDbPoolSqlLayer _sqlLayer;
   readonly DbPoolMachineWideState _machineWideState;

   ///<summary>How long each of this pool's reservations lasts: see <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar, TimeSpan)"/>.</summary>
   readonly TimeSpan _reservationLength;

   DbPool(IDbPoolSqlLayer sqlLayer, TimeSpan reservationLength) : base(forceStackTraceAllocation: false)
   {
      _sqlLayer = sqlLayer;
      _reservationLength = reservationLength;

      _machineWideState = new DbPoolMachineWideState(sqlLayer.GetType().GetFullNameCompilable(), sqlLayer.MaximumNumberOfDatabases, PatienceWithNoFreeDatabase);
   }

   ///<summary>How long a reservation waits for a free database, when every database the SQL layer allows is reserved, before it gives up.</summary>
   static readonly TimeSpan PatienceWithNoFreeDatabase = 45.Seconds();

   ///<summary>How long a call waits for another call that is reserving and resetting the database for the same reservation name, and<br/>
   /// <see cref="Dispose"/> for the calls still doing so: longer than a reservation waits for a free database,<br/>
   /// <see cref="PatienceWithNoFreeDatabase"/>, and<br/>
   /// than a reset takes on a server that a test suite keeps busy.</summary>
   static readonly WaitTimeout WaitForAnotherCallsPreparation = new(2.Minutes());

   ///<summary>The pool's lock: held only to read and change the reservations, never while a database is reserved or reset.</summary>
   readonly IAwaitableThreadShared<Reservations> _reservations = IAwaitableThreadShared.New(new Reservations(), LockTimeout.Seconds(30));
   readonly Guid _poolId = Guid.NewGuid();

   ILogger _log = CompzeLogger.For<DbPool>();

   ///<summary>Sets the level from which this pool logs, such as <see cref="LogLevel.Warning"/> to leave out its log of each<br/>
   /// reservation. Other pools in the process keep theirs.</summary>
   public void SetLogLevel(LogLevel logLevel) => _reservations.Update(_ => _log = _log.WithLogLevel(logLevel));

   ///<summary>The connection string of the database this pool holds for <paramref name="reservationName"/>: reserved and emptied<br/>
   /// by the first call for the name, the same database on every later call.</summary>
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
      return _sqlLayer.ConnectionStringFor(reservation.ReservedDatabase._assert().NotNull());
   }

   ///<summary>Reserves a database for <paramref name="reservation"/>, unless an earlier call did and only its reset failed, and resets it,<br/>
   /// outside the pool's lock. Whether it succeeds or throws, it ends the preparation, so that the calls waiting for it go on.</summary>
   void Prepare(Reservation reservation, string reservationName, CancellationToken cancellationToken)
   {
      var database = reservation.ReservedDatabase;
      var isReset = false;
      try
      {
         database ??= ReserveDatabase(reservationName, cancellationToken);
         cancellationToken.ThrowIfCancellationRequested();
         Reset(database, cancellationToken);
         isReset = true;
      }
      finally
      {
         _reservations.Update(_ => reservation.EndPreparation(database, isReset));
      }
   }

   DbPoolDatabase ReserveDatabase(string reservationName, CancellationToken cancellationToken)
   {
      var reservedDatabase = _machineWideState.ReserveDatabase(reservationName, _poolId, _reservationLength, cancellationToken);
      _log.Info($"Reserved pool database: {reservedDatabase.Name}");
      return reservedDatabase;
   }

   void Reset(DbPoolDatabase database, CancellationToken cancellationToken)
   {
      try
      {
         _log.Debug($"Resetting database {database.Name}");
         TransactionScopeCe.SuppressAmbient(() => _sqlLayer.ResetDatabase(database, cancellationToken));
      }
#pragma warning disable CA1031 //It's hard to know what kind of exception a sql layer may end up throwing, and it's likewise hard to see any other action to take than nuking the database and starting over
      catch(Exception exception) when(exception is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
      {
#pragma warning restore CA1031
         cancellationToken.ThrowIfCancellationRequested();
         _log.Warning(exception, $"Resetting database {database.Name} failed. Calling {nameof(IDbPoolSqlLayer.EnsureDatabaseExistsAndIsEmpty)}");
         TransactionScopeCe.SuppressAmbient(() => _sqlLayer.EnsureDatabaseExistsAndIsEmpty(database, cancellationToken));
      }
   }

   ///<summary>Releases the pool's databases for other pools to reserve, once the calls still reserving or resetting one are done. Throws<br/>
   /// if the pool held any of them past the end of its reservation, since another pool may then have reset it while it was still in use.</summary>
   public override void Dispose()
   {
      var databasesHeldPastTheirReservation = _reservations.UpdateWhen(
         reservations => !reservations.AnyIsBeingPrepared,
         IReadOnlyList<DbPoolDatabase> (reservations) =>
         {
            if(Disposed) return [];
            base.Dispose();
            var reservedDatabases = reservations.ReservedDatabases;
            _sqlLayer.Dispose(reservedDatabases);
            _machineWideState.ReleaseReservationsFor(_poolId);
            return [..reservedDatabases.Where(db => db.ReservationHasExpired)];
         },
         timeout: WaitForAnotherCallsPreparation);
      _machineWideState.Dispose();

      if(databasesHeldPastTheirReservation.Any())
#pragma warning disable CA1065 // Magnus's decision, 2026-11-27: a pool that held a database past its reservation fails loudly here, at its end, since another pool may have reset the database while it was in use. A log entry would go unread.
         throw new DatabaseHeldPastItsReservationException(databasesHeldPastTheirReservation, _reservationLength, disposedAt: DateTime.UtcNow);
#pragma warning restore CA1065
   }
}
