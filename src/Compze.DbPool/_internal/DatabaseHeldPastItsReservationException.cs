using System.Globalization;

namespace Compze.DbPool._internal;

///<summary>Thrown by an <see cref="IDbPool"/>'s <see cref="IDisposable.Dispose"/> when the pool held a database past the end of its reservation. Once a reservation has ended,<br/>
/// another pool may reserve the database and reset it while it is still in use, which fails its users in ways that point elsewhere, such as an<br/>
/// unknown database or a missing table. So a pool that held one that long fails loudly, whether or not another pool reserved it meanwhile.</summary>
sealed class DatabaseHeldPastItsReservationException : Exception
{
   internal DatabaseHeldPastItsReservationException(IReadOnlyList<ReservationHeldPastItsEnd> reservationsHeldPastTheirEnd, TimeSpan reservationLength)
      : base(MessageFor(reservationsHeldPastTheirEnd, reservationLength)) {}

   static string MessageFor(IReadOnlyList<ReservationHeldPastItsEnd> reservationsHeldPastTheirEnd, TimeSpan reservationLength) =>
      $"""
       This DbPool held databases past the end of their reservations of {reservationLength.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds: {string.Join(", ", reservationsHeldPastTheirEnd)}.
       Once a reservation has ended, another pool may reserve the database and reset it while it is still in use, which fails its users in ways that point elsewhere, such as an unknown database or a missing table.
       """;
}
