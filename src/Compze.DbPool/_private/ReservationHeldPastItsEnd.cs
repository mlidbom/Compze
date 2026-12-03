using System.Globalization;

namespace Compze.DbPool._private;

///<summary>A database a <see cref="DbPool"/> held past the end of its reservation, as <see cref="DatabaseHeldPastItsReservationException"/> names it.</summary>
sealed class ReservationHeldPastItsEnd
{
   readonly string _databaseName;
   readonly string _reservationName;
   readonly TimeSpan _heldFor;

   internal ReservationHeldPastItsEnd(string databaseName, string reservationName, TimeSpan heldFor)
   {
      _databaseName = databaseName;
      _reservationName = reservationName;
      _heldFor = heldFor;
   }

   public override string ToString() => $"{_databaseName}, reserved as '{_reservationName}', held for {_heldFor.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)} seconds";
}
