using System.Globalization;
using Compze.Contracts;

namespace Compze.DbPool.Service._private.Instances;

///<summary>A database the service lends, as a row of its reservation table records it. It doesn't change: each transition is a new<br/>
/// <see cref="PoolDatabase"/>, which the service writes to the table before it keeps it, so that what it keeps is what the table says.</summary>
sealed class PoolDatabase
{
   internal PoolDatabase(long id, string name, PoolDatabaseState state, Guid? poolId, string? reservationName, DateTime? reservedAt, DateTime? reservedUntil)
   {
      Id = id;
      Name = name;
      State = state;
      PoolId = poolId;
      ReservationName = reservationName;
      ReservedAt = reservedAt;
      ReservedUntil = reservedUntil;
   }

   ///<summary>A database about to be created for the pool named <paramref name="poolName"/>: its name is the pool name and its id.</summary>
   internal static PoolDatabase BeingCreated(string poolName, long id) =>
      new(id, NameOf(poolName, id), PoolDatabaseState.Preparing, poolId: null, reservationName: null, reservedAt: null, reservedUntil: null);

   internal static string NameOf(string poolName, long id) => $"{poolName}_{id.ToString("000000", CultureInfo.InvariantCulture)}";

   internal long Id { get; }
   internal string Name { get; }
   internal PoolDatabaseState State { get; }

   ///<summary>The pool it is reserved for, while it is.</summary>
   internal Guid? PoolId { get; }

   internal string? ReservationName { get; }

   ///<summary>When it was last reserved, by the SQL server's clock: kept after its return, so that the database returned last is lent first.</summary>
   internal DateTime? ReservedAt { get; }

   ///<summary>When its reservation ends, by the SQL server's clock.</summary>
   internal DateTime? ReservedUntil { get; }

   internal bool IsReservedFor(Guid poolId, string reservationName) => State == PoolDatabaseState.Reserved && PoolId == poolId && ReservationName == reservationName;

   internal bool ReservationHasEndedAt(DateTime serverNow) => State == PoolDatabaseState.Reserved && ReservedUntil < serverNow;

   internal PoolDatabase ReservedFor(Pool pool, string reservationName, DateTime serverNow)
   {
      Contract.State.Assert(State is PoolDatabaseState.Ready or PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Reserved, pool.Id, reservationName, serverNow, serverNow + pool.ReservationLength);
   }

   ///<summary>Returned by its pool, before its reservation ended.</summary>
   internal PoolDatabase NeedingReset()
   {
      Contract.State.Assert(State == PoolDatabaseState.Reserved);
      return new PoolDatabase(Id, Name, PoolDatabaseState.NeedsReset, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   internal PoolDatabase BeingPrepared()
   {
      Contract.State.Assert(State == PoolDatabaseState.NeedsReset);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Preparing, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   internal PoolDatabase MadeReady()
   {
      Contract.State.Assert(State == PoolDatabaseState.Preparing);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Ready, poolId: null, reservationName: null, ReservedAt, reservedUntil: null);
   }

   ///<summary>Never lent again. It keeps its pool and reservation name, which the log tells.</summary>
   internal PoolDatabase Retired() => new(Id, Name, PoolDatabaseState.Retired, PoolId, ReservationName, ReservedAt, ReservedUntil);

   internal PoolDatabase Dropped()
   {
      Contract.State.Assert(State == PoolDatabaseState.Retired);
      return new PoolDatabase(Id, Name, PoolDatabaseState.Dropped, PoolId, ReservationName, ReservedAt, ReservedUntil);
   }

   ///<summary>Whether it is lent, or may be: neither retired nor dropped. These count against the most the service may create.</summary>
   internal bool IsInService => State is not (PoolDatabaseState.Retired or PoolDatabaseState.Dropped);

   public override string ToString() => $"{Name} ({State}{(ReservationName is null ? "" : $", reserved as '{ReservationName}'")})";
}
