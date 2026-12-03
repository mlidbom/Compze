using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Ownership;

public class A_second_service_with_the_same_pool_name_on_the_same_instance : DbPoolServiceSpecification
{
   Exception? _refusal;

   protected override TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(3);

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await NewPool().ConnectionStringForAsync("reserved through the first service, which owns the instance from then on");
      await StartAnotherServiceOfThePoolAndPointThePoolsAtItAsync();
      var poolOfTheSecondService = NewPool();
      _refusal = Invoking(() => poolOfTheSecondService.ConnectionStringFor("reserved through the second service")).Must().Throw<Exception>().Which;
   }

   [PCT] public void refuses_a_pools_reservation_saying_that_another_service_holds_the_lock() =>
      _refusal._assert().NotNull().Message.Must().Contain("another DbPool service holds the lock");
}
