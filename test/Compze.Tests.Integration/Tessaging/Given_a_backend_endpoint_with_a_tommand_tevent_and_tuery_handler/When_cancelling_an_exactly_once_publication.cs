using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class When_cancelling_an_exactly_once_publication : EndpointHostTestBase
{
   [PCT] public async Task the_publication_blocked_behind_an_uncommitted_publication_reaches_neither_observers_nor_remote_handlers()
   {
      var publisher = BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      await BackendEndPoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async first =>
      {
         await first.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyTaggregateTevent.Created(EntityId.New()));
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         using var cancellation = new CancellationTokenSource();
         var blocked = publisher.PublishAsync(new MyTaggregateTevent.Created(EntityId.New()), cancellation.Token);
         await MyLocalTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2);
         await cancellation.CancelAsync();
         var cancelled = await InvokingAsync(() => blocked.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<OperationCanceledException>();
         cancelled.Which.CancellationToken.Must().Be(cancellation.Token);
      });

      await publisher.PublishAsync(new MyTaggregateTevent.Created(EntityId.New()));
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      await Host.DisposeAsync();
      MyTaggregateTeventBackendObserverThreadGate.Passed.Must().Be(2);
      MyRemoteTaggregateTeventHandlerThreadGate.Passed.Must().Be(2);
   }
}
