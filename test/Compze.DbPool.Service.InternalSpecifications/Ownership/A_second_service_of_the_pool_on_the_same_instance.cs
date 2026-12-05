using Compze.DbPool.Service._private.Instances;
using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Ownership;

///<summary>A SQL instance has one DbPool service: a second service of the pool refuses to start while the first owns the instance, as a<br/>
/// second service a consumer starts does, every such service being of the one pool a configuration file can have.</summary>
public class A_second_service_of_the_pool_on_the_same_instance : DbPoolServiceSpecification
{
   AnotherServiceOwnsTheInstanceException _refusal = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await NewPool().ConnectionStringForAsync("reserved through the first service, which owns the instance from then on");
      _refusal = (await InvokingAsync(StartAnotherServiceOfThePoolAsync).Must().ThrowAsync<AnotherServiceOwnsTheInstanceException>()).Which;
   }

   [PCT] public void refuses_to_start_naming_the_machine_and_process_of_the_service_that_owns_the_instance() =>
      _refusal.Message.Must().Contain($"on {Environment.MachineName}, process {Environment.ProcessId}");
}
