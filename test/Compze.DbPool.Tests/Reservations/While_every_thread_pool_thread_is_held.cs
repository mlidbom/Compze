using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Tests.Reservations;

///<summary>The pool's synchronous <see cref="DbPool.ConnectionStringFor"/>, run while every thread-pool thread is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread. One that waits for one stalls whenever the<br/>
/// pool is busy, as it is under load, and a test's database reservation with it.</summary>
[Collection(nameof(NonParallelCollection))]
public class While_every_thread_pool_thread_is_held : DbPoolTestBase
{
   const string ReservationName = "reserved-while-every-thread-pool-thread-is-held";

   ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: resetting a database takes seconds on a<br/>
   /// busy database server.</summary>
   static readonly TimeSpan PatienceForReservingAndResettingADatabase = TimeSpan.FromSeconds(30);

   [PCT] public void the_first_synchronous_ConnectionStringFor_a_reservation_name_reserves_and_resets_a_database_and_returns_its_connection_string() =>
      EveryThreadPoolThreadHeld.Run(() => Pool.ConnectionStringFor(ReservationName), PatienceForReservingAndResettingADatabase).Must().Be(Pool.ConnectionStringFor(ReservationName));

   public class after_a_first_ConnectionStringFor_a_reservation_name : While_every_thread_pool_thread_is_held
   {
      readonly string _connectionString;

      public after_a_first_ConnectionStringFor_a_reservation_name() => _connectionString = Pool.ConnectionStringFor(ReservationName);

      [PCT] public void a_synchronous_ConnectionStringFor_the_same_name_returns_the_same_connection_string() =>
         EveryThreadPoolThreadHeld.Run(() => Pool.ConnectionStringFor(ReservationName)).Must().Be(_connectionString);
   }
}
