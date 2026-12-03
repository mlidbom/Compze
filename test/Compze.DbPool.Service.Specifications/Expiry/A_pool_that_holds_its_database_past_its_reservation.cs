using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.Specifications.Expiry;

///<summary>The service may create one database only, so a pool that reserves after the reservation ended would be given the database that<br/>
/// pool held, were it not retired.</summary>
public class A_pool_that_holds_its_database_past_its_reservation : DbPoolServiceSpecification
{
   static readonly TimeSpan ReservationLength = TimeSpan.FromSeconds(2);
   const string ReservationName = "held past its reservation";
   DbPool _holder = null!;
   string _held = "", _reservedAfterTheEnd = "";

   protected override int MaximumNumberOfDatabases => 1;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _holder = NewPool(ReservationLength);
      _held = Instance.DatabaseNamed(_holder.ConnectionStringFor(ReservationName));
      await Task.Delay(ReservationLength + TimeSpan.FromSeconds(2));
      _reservedAfterTheEnd = Instance.DatabaseNamed(NewPool().ConnectionStringFor("reserved after the other's reservation ended"));
   }

   [PCT] public void a_pool_that_reserves_after_the_end_is_given_another_database() => _reservedAfterTheEnd.Must().NotBe(_held);

   public class when_the_pool_is_disposed : A_pool_that_holds_its_database_past_its_reservation
   {
      Exception? _disposal;
      IReadOnlyList<string> _remaining = [];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _disposal = Invoking(_holder.Dispose).Must().Throw<Exception>().Which;
         var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
         do
         {
            await Task.Delay(TimeSpan.FromMilliseconds(250));
            _remaining = await Instance.DatabasesNamedStartingWithAsync(_held);
         } while(_remaining.Count != 0 && DateTime.UtcNow < deadline);
      }

      [PCT] public void the_disposal_throws_naming_the_reservation() => _disposal._assert().NotNull().Message.Must().Contain(ReservationName);
      [PCT] public void the_service_drops_the_database_once_nothing_is_connected_to_it() => _remaining.Must().BeEmpty();
   }
}
