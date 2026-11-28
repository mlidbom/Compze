using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Tests.Reservations;

///<summary>Each pool's reservations last as long as its own registration says, whatever the other pools in the process were registered with.</summary>
///<remarks>Both pools are created before either reserves a database: a reservation's length is fixed when it is made, so only then could the<br/>
/// pool created last decide the length of the other pool's reservation too.<br/>
/// On one SQL layer and one container, not on every component combination: the reservation is the pool's own, whatever it runs on, and the<br/>
/// wait past its end would otherwise come once for each combination.</remarks>
public class Two_pools_in_one_process_one_with_a_short_reservation_length_and_one_with_a_long_one : UniversalTestBase
{
   static readonly TimeSpan ShortReservationLength = TimeSpan.FromSeconds(2);
   static readonly TimeSpan LongReservationLength = TimeSpan.FromMinutes(10);
   const string ShortReservationName = "reserved by the pool with the short reservation length";
   const string LongReservationName = "reserved by the pool with the long reservation length";

   readonly IDependencyInjectionContainer _containerOfThePoolWithTheShortReservationLength = ContainerWithAPoolWhoseReservationsLast(ShortReservationLength);
   readonly IDependencyInjectionContainer _containerOfThePoolWithTheLongReservationLength = ContainerWithAPoolWhoseReservationsLast(LongReservationLength);
   readonly DbPool _poolWithTheShortReservationLength;
   readonly DbPool _poolWithTheLongReservationLength;

   public Two_pools_in_one_process_one_with_a_short_reservation_length_and_one_with_a_long_one()
   {
      _poolWithTheShortReservationLength = _containerOfThePoolWithTheShortReservationLength.Resolve<DbPool>();
      _poolWithTheLongReservationLength = _containerOfThePoolWithTheLongReservationLength.Resolve<DbPool>();

      _poolWithTheShortReservationLength.ConnectionStringFor(ShortReservationName);
      _poolWithTheLongReservationLength.ConnectionStringFor(LongReservationName);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _containerOfThePoolWithTheShortReservationLength.DisposeAsync();
      await _containerOfThePoolWithTheLongReservationLength.DisposeAsync();
   }

   static IDependencyInjectionContainer ContainerWithAPoolWhoseReservationsLast(TimeSpan reservationLength) =>
      DIContainer.Microsoft.CreateTestingContainerBuilder()
                 ._mutate(it => it.Registrar.DbPool(reservationLength).SqliteMemoryDbPoolSqlLayer())
                 .Build();

   public class after_each_has_held_its_database_past_the_end_of_the_short_reservation_length : Two_pools_in_one_process_one_with_a_short_reservation_length_and_one_with_a_long_one
   {
      protected override async Task InitializeAsyncInternal() => await Task.Delay(ShortReservationLength + TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

      ///<summary>One fact rather than one for each pool: a pool left undisposed by a fact is disposed with its container at the end, where the<br/>
      /// pool with the short reservation length would throw.</summary>
      [XF] public void only_the_pool_with_the_short_reservation_length_throws_when_they_are_disposed()
      {
         //review: two statements, where the specification conventions want a single assertion expression: the summary says why.
         _poolWithTheLongReservationLength.Dispose();
         Invoking(_poolWithTheShortReservationLength.Dispose).Must().Throw<Exception>().Which.Message.Must().Contain(ShortReservationName);
      }
   }
}
