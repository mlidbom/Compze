using System.Net;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Lending;

///<summary>An application takes the address of its DbPool service from its own settings, and names it in its pool's registration, while<br/>
/// <c>COMPOSABLE_DBPOOL_SERVICE</c> points elsewhere: at an address where nothing listens.</summary>
public class A_pool_whose_registration_names_the_services_address : DbPoolServiceSpecification
{
   string _reserved = "";

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      PointThePoolsAt(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 9));
      _reserved = await NewPool(service: TheServicesAddress).ConnectionStringForAsync("reserved from the service the registration names");
   }

   [PCT] public void is_given_a_database_of_that_services_pool_whatever_COMPOSABLE_DBPOOL_SERVICE_names() =>
      Instance.DatabaseNamed(_reserved).Must().Satisfy(it => it.StartsWith($"{PoolName}_", StringComparison.Ordinal));
}
