using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class When_cancelling_an_exactly_once_publication : EndpointHostTestBase
{
   [PCT] public async Task the_publication_blocked_behind_an_uncommitted_publication_reaches_neither_observers_nor_remote_handlers()
   {
      await WithAnUncommittedPublication(async () =>
      {
         using var cancellation = new CancellationTokenSource();
         var blocked = PublishIndependently(cancellation.Token);
         await MyLocalTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2);
         await cancellation.CancelAsync();
         await AssertCancelledWith(blocked, cancellation.Token);
      });
      await AssertOnlyTheTwoCommittedPublicationsWereDelivered();
   }

   [PCT] public async Task cancellation_as_SqlClient_starts_the_counter_command_interrupts_the_publication()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This cancellation window is in SqlClient.");

      await WithAnUncommittedPublication(async () =>
      {
         using var cancellation = new CancellationTokenSource();
         using var timing = new CancelBeforeSqlClientClearsPendingCancellation(cancellation.Cancel);
         var blocked = timing.Start(() => PublishIndependently(cancellation.Token));
         await AssertCancelledWith(blocked, cancellation.Token);
      });
      await AssertOnlyTheTwoCommittedPublicationsWereDelivered();
   }

   Task WithAnUncommittedPublication(Func<Task> action) =>
      BackendEndPoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async first =>
      {
         //refactor: This publishes MyTaggregate's tevent from outside MyTaggregate (CompzeTeventive0007), as PublishIndependently does, for the
         //   fixture's handlers and observers of exactly-once tevents count only MyTaggregate's. The fixture should give its endpoints handlers
         //   and observers of a plain exactly-once tevent, which this specification would publish instead.
         await first.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyTaggregateTevent.Created(EntityId.New()));
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         await action();
      });

   Task PublishIndependently(CancellationToken cancellationToken) =>
      BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyTaggregateTevent.Created(EntityId.New()), cancellationToken);

   static async Task AssertCancelledWith(Task publication, CancellationToken token)
   {
      var cancelled = await InvokingAsync(() => publication.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<OperationCanceledException>();
      cancelled.Which.CancellationToken.Must().Be(token);
   }

   async Task AssertOnlyTheTwoCommittedPublicationsWereDelivered()
   {
      using var cancellation = new CancellationTokenSource();
      await PublishIndependently(cancellation.Token);
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      await Host.DisposeAsync();
      MyTaggregateTeventBackendObserverThreadGate.Passed.Must().Be(2);
      MyRemoteTaggregateTeventHandlerThreadGate.Passed.Must().Be(2);
   }
}
