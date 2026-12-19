using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class Best_effort_tevent_delivery_tests : EndpointHostTestBase
{
   [PCT] public async Task Best_effort_tevent_published_in_a_transaction_reaches_the_remote_subscribers_handler_on_commit()
   {
      PublishBestEffortTeventOnTheBackendInATransaction(sequenceNumber: 1);

      await MyBestEffortTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
   }

   [PCT] public async Task Best_effort_tevent_reaches_the_backends_own_subscriber_through_participation()
   {
      PublishBestEffortTeventOnTheBackendInATransaction(sequenceNumber: 1);

      await MyBestEffortTeventLocalHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
   }

   [PCT] public async Task Best_effort_tevent_published_through_the_independent_publisher_reaches_the_remote_subscribers_handler()
   {
      await BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyBestEffortTevent { SequenceNumber = 1 });

      await MyBestEffortTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
   }

   [PCT] public async Task Best_effort_tevents_reach_the_remote_subscriber_in_the_order_they_were_published()
   {
      1.Through(10).ForEach(PublishBestEffortTeventOnTheBackendInATransaction);

      await MyBestEffortTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(10);
      RemotelyReceivedBestEffortTevents.Select(it => it.SequenceNumber).SequenceEqual(1.Through(10)).Must().BeTrue();
   }

   [PCT] public async Task Best_effort_tevent_published_in_a_transaction_that_rolls_back_never_reaches_the_remote_subscriber()
   {
      Invoking(() => BackendEndPoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
                    {
                       Transaction.Current!.FailOnPrepare();
                       unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyBestEffortTevent { SequenceNumber = 1 });
                    }))
                   .Must().Throw<TransactionAbortedException>();

      (await MyBestEffortTeventRemoteHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(1)))
                                                     .Must()
                                                     .Be(false, "a best-effort tevent is delivered on commit, so a rolled-back transaction must never leak it");
   }
}
