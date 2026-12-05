using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.Matrix;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Refusals;

///<summary>A pool reserving from a service whose configuration names no SQL instance: the service refuses it at once, saying so, which tells a<br/>
/// refusal from a service that is unreachable.</summary>
public class A_pool_of_an_engine_its_service_owns_no_instance_of : DbPoolServiceSpecification
{
   string _refusal = "";

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      PointThePoolsAt(await StartAServiceOwningNoInstanceAsync());
      _refusal = (await InvokingAsync(() => NewPool().ConnectionStringForAsync("reserved from a service owning no instance")).Must().ThrowAsync<Exception>()).Which.Message;
   }

   [PCT] public void the_reservation_is_refused_saying_that_the_service_owns_no_instance_of_the_engine() =>
      _refusal.Must().StartWith("The DbPool service refused: The DbPool service owns no").Contain("instance: its configuration names none.");
}
