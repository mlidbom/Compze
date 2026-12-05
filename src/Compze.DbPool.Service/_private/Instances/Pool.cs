namespace Compze.DbPool.Service._private.Instances;

///<summary>A pool the service opened: the identity it issued a <see cref="IDbPool"/>, under which the pool's databases are reserved, each for<br/>
/// <see cref="ReservationLength"/>. Forgotten when the pool is returned, after which the service knows the identity no more, so that nothing<br/>
/// can reserve under it again.</summary>
sealed class Pool
{
   internal Pool(Guid id, TimeSpan reservationLength, DateTime openedAt)
   {
      Id = id;
      ReservationLength = reservationLength;
      OpenedAt = openedAt;
   }

   internal Guid Id { get; }
   internal TimeSpan ReservationLength { get; }

   ///<summary>When it was opened, in UTC.</summary>
   internal DateTime OpenedAt { get; }
}
