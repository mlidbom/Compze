using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Restarts;

///<summary>The process has found the service, which then stops: a new pool's first reservation, made while nothing listens at the service's<br/>
/// address, tries again until the service is back at it, three seconds later, well within the 30 seconds a reservation waits for a<br/>
/// service it has found before.</summary>
public class A_pool_reserving_while_its_service_restarts : DbPoolServiceSpecification
{
   string _reserved = "";

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await NewPool().ConnectionStringForAsync("reserved as the process finds the service");
      await ReturnThePoolsAsync();
      await StopTheServiceAsync();
      var reservation = NewPool().ConnectionStringForAsync("reserved while the service restarts");
      await Task.Delay(TimeSpan.FromSeconds(3));
      await StartTheServiceAsync();
      _reserved = Instance.DatabaseNamed(await reservation.WaitAsync(TimeSpan.FromSeconds(30)));
   }

   [PCT] public void the_reservation_is_given_a_database_of_the_services_pool() => _reserved.Must().StartWith($"{PoolName}_");
}
