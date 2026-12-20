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

///<summary>What the endpoints keep of the exactly-once tessages a Sender sent and its Receiver handled: the Receiver's inbox keeps<br/>
/// nothing of a handled tessage, and the Sender's outbox keeps, of what the Receiver has received, only the last tessage, which the<br/>
/// next tessage's declared predecessor may be. So their storage holds what is still owed, and doesn't grow with what is done.<br/>
/// The outbox forgets in passes a second apart, which the endpoints' clock is advanced past.</summary>
public class When_the_receiver_has_handled_what_the_sender_sent() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero), new RunningFakeTimeProvider())
{
   static readonly TimeSpan TheOutboxsTimeBetweenItsPassesOfForgetting = TimeSpan.FromSeconds(1);

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(1);
      await PublishInOneUnitOfWorkAsync(new NumberedExactlyOnceTevent(1), new NumberedExactlyOnceTevent(2));
      await SendInOneUnitOfWorkAsync(2, 3);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(15));
      await HandledTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
   }

   [PCT] public async Task the_receivers_inbox_keeps_no_row() =>
      await this.PollAwaitAsync(_ => ReceiversDatabase.RowsInTheTableWhoseNameEndsWith("InboxTessages") == 0);

   [PCT] public async Task the_senders_outbox_keeps_one_dispatching_row() =>
      await TheEndpointsClock.AdvanceUntilCompletedAsync(this.PollAwaitAsync(_ => SendersDatabase.RowsInTheTableWhoseNameEndsWith("OutboxTessageDispatching") == 1),
                                                         TheOutboxsTimeBetweenItsPassesOfForgetting);

   [PCT] public async Task the_senders_outbox_keeps_one_tessage() =>
      await TheEndpointsClock.AdvanceUntilCompletedAsync(this.PollAwaitAsync(_ => SendersDatabase.RowsInTheTableWhoseNameEndsWith("OutboxTessages") == 1),
                                                         TheOutboxsTimeBetweenItsPassesOfForgetting);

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
