using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The inbox deletes handled tessages. Outbox cleanup retains the last received tessage as the possible<br/>
/// predecessor of the next delivery. The specification advances the clock past the interval between cleanup passes.</summary>
public class When_the_receiver_has_handled_what_the_sender_sent() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero), new RunningFakeTimeProvider())
{
   static readonly TimeSpan OutboxCleanupInterval = TimeSpan.FromSeconds(1);

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(1);
      await PublishInUnitOfWorkAsync(new NumberedExactlyOnceTevent(1), new NumberedExactlyOnceTevent(2));
      await SendInUnitOfWorkAsync(2, 3);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(15));
      await HandledTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
   }

   [PCT] public async Task the_receivers_inbox_stores_no_row() =>
      await this.PollAwaitAsync(_ => ReceiversDatabase.RowsInTheTableWhoseNameEndsWith("InboxTessages") == 0);

   [PCT] public async Task the_senders_outbox_stores_one_dispatching_row() =>
      await EndpointClock.AdvanceUntilCompletedAsync(this.PollAwaitAsync(_ => SendersDatabase.RowsInTheTableWhoseNameEndsWith("OutboxTessageDispatching") == 1),
                                                         OutboxCleanupInterval);

   [PCT] public async Task the_senders_outbox_stores_one_tessage() =>
      await EndpointClock.AdvanceUntilCompletedAsync(this.PollAwaitAsync(_ => SendersDatabase.RowsInTheTableWhoseNameEndsWith("OutboxTessages") == 1),
                                                         OutboxCleanupInterval);

   public class and_then_the_receiver_publishes_a_tevent_the_sender_does_not_subscribe_to : When_the_receiver_has_handled_what_the_sender_sent
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Receiver.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
            await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new NumberedExactlyOnceTevent(3)));
      }

      [PCT] public void the_receivers_outbox_has_no_tessage() => ReceiversDatabase.RowsInTheTableWhoseNameEndsWith("OutboxTessages").Must().Be(0L);
   }
}
