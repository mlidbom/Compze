using System.Globalization;

namespace Compze.DbPool._internal;

///<summary>A database a <see cref="IDbPool"/> held past the end of its reservation, as <see cref="DatabaseHeldPastItsReservationException"/> names it.</summary>
sealed class ReservationHeldPastItsEnd
{
   internal ReservationHeldPastItsEnd(string databaseName, string reservationName, TimeSpan heldFor)
   {
      DatabaseName = databaseName;
      ReservationName = reservationName;
      HeldFor = heldFor;
   }

   string DatabaseName { get; }
   string ReservationName { get; }

   ///<summary>How long from the start of the reservation the pool held the database.</summary>
   TimeSpan HeldFor { get; }

   public override string ToString() => $"{DatabaseName}, reserved as '{ReservationName}', held for {HeldFor.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)} seconds";
}
