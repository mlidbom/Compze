namespace Compze.DbPool.Service._private.Instances;

///<summary>A pool the service opened, as a row of its reservation table records it: the identity it issued a <see cref="DbPool"/>, under<br/>
/// which the pool's databases are reserved, each for <see cref="ReservationLength"/>. Deleted when the pool is returned, after which the<br/>
/// service knows the identity no more, so that nothing can reserve under it again.</summary>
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

   ///<summary>When it was opened, by the SQL server's clock.</summary>
   internal DateTime OpenedAt { get; }
}
