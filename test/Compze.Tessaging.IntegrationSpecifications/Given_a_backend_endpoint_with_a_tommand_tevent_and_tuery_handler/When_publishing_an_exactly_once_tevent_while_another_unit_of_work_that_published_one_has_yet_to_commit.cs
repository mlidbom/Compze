using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class When_publishing_an_exactly_once_tevent_while_another_unit_of_work_that_published_one_has_yet_to_commit : EndpointHostTestBase
{
   [PCT] public async Task the_publication_is_not_held_up_and_both_reach_the_observers_and_the_remote_handlers()
   {
      await BackendEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async first =>
      {
         await first.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyExactlyOnceTevent());
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         await BackendEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyExactlyOnceTevent()).WaitAsync(TimeSpan.FromSeconds(10));
      });

      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      await Host.DisposeAsync();
      MyExactlyOnceTeventBackendObserverThreadGate.Passed.Must().Be(2);
      MyExactlyOnceTeventRemoteHandlerThreadGate.Passed.Must().Be(2);
   }
}
