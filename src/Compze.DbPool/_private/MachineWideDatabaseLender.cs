using System.Transactions;
using Compze.DbPool._internal;
using Compze.Threading.ResourceAccess;

namespace Compze.DbPool._private;

///<summary>The <see cref="IDatabaseLender"/> of a <see cref="IDbPool"/> whose databases every pool on this machine shares: it reserves them in<br/>
/// the <see cref="DbPoolMachineWideState"/> and resets them in this process, through the pool's <see cref="IDbPoolSqlLayer"/>.</summary>
sealed class MachineWideDatabaseLender : IDatabaseLender
{
   readonly IDbPoolSqlLayer _sqlLayer;
   readonly TimeSpan _reservationLength;
   readonly DbPoolMachineWideState _machineWideState;
   readonly Guid _poolId = Guid.NewGuid();

   ///<summary>The database reserved for each reservation name. A database stays reserved for its name when its reset fails, so that the next<br/>
   /// call for the name resets it again, and <see cref="TakeBackEverythingLent"/> releases it.</summary>
   readonly IThreadShared<Dictionary<string, DbPoolDatabase>> _reservedDatabases = IThreadShared.New(new Dictionary<string, DbPoolDatabase>());

   internal MachineWideDatabaseLender(IDbPoolSqlLayer sqlLayer, TimeSpan reservationLength)
   {
      _sqlLayer = sqlLayer;
      _reservationLength = reservationLength;
      _machineWideState = new DbPoolMachineWideState(sqlLayer.MachineWideStateName, sqlLayer.MaximumNumberOfDatabases, PatienceWithNoFreeDatabase);
   }

   ///<summary>How long a reservation waits for a free database, when every database the SQL layer allows is reserved, before it gives up.</summary>
   static readonly TimeSpan PatienceWithNoFreeDatabase = TimeSpan.FromSeconds(45);

   ///<summary>Lends an empty database: SQLite's pools set no schema up, since creating a SQLite table costs next to nothing.</summary>
   public LentDatabase Lend(string reservationName, DatabaseSchema schema, CancellationToken cancellationToken)
   {
      if(schema != DatabaseSchema.None) throw new ArgumentException("SQLite's pools set no schema up: they lend empty databases.", nameof(schema));
      var database = _reservedDatabases.Locked(it => it.GetValueOrDefault(reservationName)) ?? Reserve(reservationName, cancellationToken);
      cancellationToken.ThrowIfCancellationRequested();
      Reset(database, cancellationToken);
      return new LentDatabase(database.Name, _sqlLayer.ConnectionStringFor(database));
   }

   ///<summary>Lends as <see cref="Lend"/> does, on the calling thread: the machine-wide state and the SQLite databases it lends are on this<br/>
   /// machine, and their locks and resets are synchronous.</summary>
   public Task<LentDatabase> LendAsync(string reservationName, DatabaseSchema schema, CancellationToken cancellationToken) =>
      Task.FromResult(Lend(reservationName, schema, cancellationToken));

   DbPoolDatabase Reserve(string reservationName, CancellationToken cancellationToken)
   {
      var database = _machineWideState.ReserveDatabase(reservationName, _poolId, _reservationLength, cancellationToken);
      _reservedDatabases.Locked(it => it[reservationName] = database);
      return database;
   }

   ///<summary>Empties <paramref name="database"/> for its new reservation. A reset that fails is redone from scratch, and said so on standard<br/>
   /// error: the database is created anew, empty.</summary>
   void Reset(DbPoolDatabase database, CancellationToken cancellationToken)
   {
      try
      {
         OutsideTheCallersAmbientTransaction(() => _sqlLayer.ResetDatabase(database, cancellationToken));
      }
#pragma warning disable CA1031 //It's hard to know what kind of exception a sql layer may end up throwing, and it's likewise hard to see any other action to take than nuking the database and starting over
      catch(Exception exception) when(exception is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
      {
#pragma warning restore CA1031
         cancellationToken.ThrowIfCancellationRequested();
         Console.Error.WriteLine($"Compze.DbPool: resetting database {database.Name} failed, so it is created anew, empty. The reset failed with:{Environment.NewLine}{exception}");
         OutsideTheCallersAmbientTransaction(() => _sqlLayer.EnsureDatabaseExistsAndIsEmpty(database, cancellationToken));
      }

      static void OutsideTheCallersAmbientTransaction(Action reset)
      {
         using var suppressingTheCallersAmbientTransaction = new TransactionScope(TransactionScopeOption.Suppress);
         reset();
         suppressingTheCallersAmbientTransaction.Complete();
      }
   }

   public void TakeBackEverythingLent()
   {
      var reservedDatabases = _reservedDatabases.Locked(it => it.Values.ToList());
      _sqlLayer.Dispose(reservedDatabases);
      _machineWideState.ReleaseReservationsFor(_poolId);
      var heldPastTheirReservation = reservedDatabases.Where(db => db.ReservationHasExpired).ToList();
      if(heldPastTheirReservation.Count != 0)
         throw new DatabaseHeldPastItsReservationException([..heldPastTheirReservation.Select(HeldPastItsEnd)], _reservationLength);

      ReservationHeldPastItsEnd HeldPastItsEnd(DbPoolDatabase database) =>
         new(database.Name, database.ReservationName, heldFor: DateTime.UtcNow - (database.ReservationExpirationTime - _reservationLength));
   }

   ///<summary>Releases this lender's handles to the machine-wide state. The reservations stay.</summary>
   public void Dispose() => _machineWideState.Dispose();
}
