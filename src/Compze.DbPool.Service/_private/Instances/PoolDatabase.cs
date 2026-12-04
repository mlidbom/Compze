using Compze.Contracts;

namespace Compze.DbPool.Service._private.Instances;

///<summary>A database the service lends, as the service knows it. It doesn't change: each transition is a new <see cref="PoolDatabase"/>,<br/>
/// which replaces it in the <see cref="Ownership"/>.</summary>
sealed class PoolDatabase
{
   internal PoolDatabase(long id, string name, PoolDatabaseState state, Schema setUpWith, Guid? poolId, string? reservationName, DateTime? reservedAt, DateTime? reservedUntil)
   {
      Id = id;
      Name = name;
      State = state;
      SetUpWith = setUpWith;
      PoolId = poolId;
      ReservationName = reservationName;
      ReservedAt = reservedAt;
      ReservedUntil = reservedUntil;
   }

   ///<summary>A database about to be created.</summary>
   internal static PoolDatabase BeingCreated(long id, string name) =>
      new(id, name, PoolDatabaseState.Preparing, Schema.None, poolId: null, reservationName: null, reservedAt: null, reservedUntil: null);

   ///<summary>A database of the pool that the service found on the instance as it took the lock: an earlier ownership's, which it empties<br/>
   /// before lending it again, though a test may still hold it.</summary>
   internal static PoolDatabase Found(long id, string name) =>
      new(id, name, PoolDatabaseState.NeedsReset, Schema.None, poolId: null, reservationName: null, reservedAt: null, reservedUntil: null);

   internal long Id { get; }
   internal string Name { get; }
   internal PoolDatabaseState State { get; }

   ///<summary>The tables it has, empty, when it is ready: <see cref="Schema.None"/> for an empty database.</summary>
   internal Schema SetUpWith { get; }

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
      Contract.State.Assert(State is PoolDatabaseState.Ready or PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Reserved, SetUpWith, pool.Id, reservationName, now, now + pool.ReservationLength);
   }

   ///<summary>Returned by its pool, before its reservation ended.</summary>
   internal PoolDatabase NeedingReset()
   {
      Contract.State.Assert(State == PoolDatabaseState.Reserved);
      return new PoolDatabase(Id, Name, PoolDatabaseState.NeedsReset, SetUpWith, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Being reset, which leaves it empty, or set up, as <see cref="PoolDatabaseState.Ready"/> databases are, for a reservation.</summary>
   internal PoolDatabase BeingPrepared()
   {
      Contract.State.Assert(State is PoolDatabaseState.NeedsReset or PoolDatabaseState.Ready);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Preparing, SetUpWith, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Ready to lend, with the tables of <paramref name="setUpWith"/>, empty.</summary>
   internal PoolDatabase MadeReady(Schema setUpWith)
   {
      Contract.State.Assert(State == PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Ready, setUpWith, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Never lent again. It keeps its pool and reservation name, which the log tells.</summary>
   internal PoolDatabase Retired() => new(Id, Name, PoolDatabaseState.Retired, SetUpWith, PoolId, ReservationName, ReservedAt, ReservedUntil);

   ///<summary>Whether it is lent, or may be: not retired. These count against the most the service may create.</summary>
   internal bool IsInService => State != PoolDatabaseState.Retired;

   public override string ToString() => $"{Name} ({State}, {SetUpWith}{(ReservationName is null ? "" : $", reserved as '{ReservationName}'")})";
}
