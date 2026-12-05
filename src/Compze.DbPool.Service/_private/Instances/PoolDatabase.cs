
namespace Compze.DbPool.Service._private.Instances;

///<summary>A database the service lends, as the service knows it. It doesn't change: each transition is a new <see cref="PoolDatabase"/>,<br/>
/// which replaces it in the <see cref="Ownership"/>.</summary>
sealed class PoolDatabase
{
   internal PoolDatabase(long id, string name, PoolDatabaseState state, DatabaseSetUp setUp, Guid? poolId, string? reservationName, DateTime? reservedAt, DateTime? reservedUntil)
   {
      Id = id;
      Name = name;
      State = state;
      SetUp = setUp;
      PoolId = poolId;
      ReservationName = reservationName;
      ReservedAt = reservedAt;
      ReservedUntil = reservedUntil;
   }

   ///<summary>A database about to be created.</summary>
   internal static PoolDatabase BeingCreated(long id, string name) =>
      new(id, name, PoolDatabaseState.Preparing, DatabaseSetUp.None, poolId: null, reservationName: null, reservedAt: null, reservedUntil: null);

   ///<summary>A database of the pool that the service found on the instance as it took the lock: an earlier ownership's, which it empties<br/>
   /// before lending it again, though a test may still hold it.</summary>
   internal static PoolDatabase Found(long id, string name) =>
      new(id, name, PoolDatabaseState.NeedsReset, DatabaseSetUp.None, poolId: null, reservationName: null, reservedAt: null, reservedUntil: null);

   internal long Id { get; }
   internal string Name { get; }
   internal PoolDatabaseState State { get; }

   ///<summary>The tables it has, empty, when it is ready: <see cref="DatabaseSetUp.None"/> for an empty database.</summary>
   internal DatabaseSetUp SetUp { get; }

   ///<summary>The pool it is reserved for, while it is.</summary>
   internal Guid? PoolId { get; }

   internal string? ReservationName { get; }

   ///<summary>When it was last reserved, in UTC: kept after its return, so that the database returned last is lent first.</summary>
   internal DateTime? ReservedAt { get; }

   ///<summary>When its reservation ends, in UTC.</summary>
   internal DateTime? ReservedUntil { get; }

   internal bool IsReservedFor(Guid poolId, string reservationName) => State == PoolDatabaseState.Reserved && PoolId == poolId && ReservationName == reservationName;

   internal bool ReservationHasEndedAt(DateTime now) => State == PoolDatabaseState.Reserved && ReservedUntil < now;

   internal PoolDatabase ReservedFor(Pool pool, string reservationName, DateTime now)
   {
      AssertIsIn(PoolDatabaseState.Ready, PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Reserved, SetUp, pool.Id, reservationName, now, now + pool.ReservationLength);
   }

   ///<summary>Returned by its pool, before its reservation ended: one set up with tables has its tables checked, an empty one needs a reset.</summary>
   internal PoolDatabase Returned()
   {
      AssertIsIn(PoolDatabaseState.Reserved);
      var state = SetUp.Schema.IsNone ? PoolDatabaseState.NeedsReset : PoolDatabaseState.BeingChecked;
      return new PoolDatabase(Id, Name, state, SetUp, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Checked as its pool returned it, and found with the tables it was set up with: emptying it of its rows makes it ready again.</summary>
   internal PoolDatabase FoundAsItWasSetUp() => Checked(PoolDatabaseState.NeedsEmptying);

   ///<summary>Checked as its pool returned it, and found with tables other than it was set up with: it is reset to no tables.</summary>
   internal PoolDatabase FoundChanged() => Checked(PoolDatabaseState.NeedsReset);

   PoolDatabase Checked(PoolDatabaseState state)
   {
      AssertIsIn(PoolDatabaseState.BeingChecked);
      return new PoolDatabase(Id, Name, state, SetUp, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Being reset or emptied, as it needs, or set up for a reservation, as a <see cref="PoolDatabaseState.Ready"/> database is.</summary>
   internal PoolDatabase BeingPrepared()
   {
      AssertIsIn(PoolDatabaseState.NeedsReset, PoolDatabaseState.NeedsEmptying, PoolDatabaseState.Ready);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Preparing, SetUp, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Ready to lend, with the tables of <paramref name="setUp"/>, empty.</summary>
   internal PoolDatabase MadeReady(DatabaseSetUp setUp)
   {
      AssertIsIn(PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Ready, setUp, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Never lent again. It keeps its pool and reservation name, which the log tells.</summary>
   internal PoolDatabase Retired() => new(Id, Name, PoolDatabaseState.Retired, SetUp, PoolId, ReservationName, ReservedAt, ReservedUntil);

   ///<summary>Whether it is lent, or may be: not retired. These count against the most the service may create.</summary>
   internal bool IsInService => State != PoolDatabaseState.Retired;

   public override string ToString() => $"{Name} ({State}, {SetUp.Schema}{(ReservationName is null ? "" : $", reserved as '{ReservationName}'")})";

   ///<summary>Throws unless this database is in one of <paramref name="states"/>: a change of state that its state doesn't allow is a bug.</summary>
   void AssertIsIn(params PoolDatabaseState[] states)
   {
      if(!states.Contains(State)) throw new InvalidOperationException($"{this} is {State}, not {string.Join(" or ", states)}.");
   }
}
