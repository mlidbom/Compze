using System.Globalization;
using Compze.DbPool._private;
using JetBrains.Annotations;
using MemoryPack;

namespace Compze.DbPool._internal;

[MemoryPackable]
partial class DbPoolDatabase
{
   const string PoolDatabaseNamePrefix = $"Compze_DbPool_{DbPoolMachineWideState.FormatVersion}_";

   public int Id { get; private set; }
   public bool IsReserved { get; private set; }
   public DateTime ReservationExpirationTime { get; private set; } = DateTime.MinValue;
   public string ReservationName { get; private set; } = string.Empty;
   public Guid? ReservedByPoolId { get; private set; } = null;

   ///<summary>The process this database is reserved in, while it is reserved.</summary>
   [MemoryPackInclude] internal ReservingProcess? ReservedInProcess { get; private set; }

   ///<summary><see cref="ReservedInProcess"/>, of a database that is reserved, as every reserved database is in a process.</summary>
   internal ReservingProcess ProcessItIsReservedIn => ReservedInProcess ?? throw new InvalidOperationException($"Database {Name} names no process it is reserved in: {this}");

   public string Name => $"{PoolDatabaseNamePrefix}{Id:0000}";

   [UsedImplicitly][MemoryPackConstructor]public DbPoolDatabase() { }
   public DbPoolDatabase(int id) => Id = id;
   public DbPoolDatabase(string name) : this(IdFromName(name)) { }

   internal bool ReservationHasExpired => ReservationExpirationTime < DateTime.UtcNow;

   static int IdFromName(string name)
   {
      var nameIndex = name.Replace(PoolDatabaseNamePrefix, "", StringComparison.Ordinal);
      return int.Parse(nameIndex, CultureInfo.InvariantCulture);
   }

   internal DbPoolDatabase Release()
   {
      if(!IsReserved) throw new InvalidOperationException($"Database {Name} isn't reserved, so it can't be released: {this}");
      IsReserved = false;
      ReservationName = string.Empty;
      ReservedByPoolId = null;
      ReservedInProcess = null;
      return this;
   }

   internal DbPoolDatabase Reserve(string reservationName, Guid poolId, TimeSpan reservationLength)
   {
      if(IsReserved) throw new InvalidOperationException($"Database {Name} is reserved already, so it can't be reserved for '{reservationName}': {this}");

      IsReserved = true;
      ReservationName = reservationName;
      ReservationExpirationTime = DateTime.UtcNow + reservationLength;
      ReservedByPoolId = poolId;
      ReservedInProcess = ReservingProcess.Current;
      return this;
   }

   public override string ToString() => $"{nameof(Id)}: {Id}, {nameof(IsReserved)}: {IsReserved}, {nameof(ReservationExpirationTime)}: {ReservationExpirationTime}, {nameof(ReservationName)}:{ReservationName}, {nameof(ReservedByPoolId)}:{ReservedByPoolId}, {nameof(ReservedInProcess)}:{ReservedInProcess}";
}
