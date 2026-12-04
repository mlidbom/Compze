using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;

namespace Compze.Tessaging.Specifications.BestEffort;

public class When_best_effort_delivery_is_interrupted
{
   [PCT] public Task a_subscriber_not_queued_for_rereads_after_a_lost_last_publication() => LoseDataAsync(queueWhileDown: false, tail: false);
   [PCT] public Task an_opt_out_subscriber_rereads_after_the_queued_tail_is_discarded() => LoseDataAsync(queueWhileDown: false, tail: true);
   [PCT] public Task an_ordinary_subscriber_rereads_and_receives_its_queued_tail_in_order() => LoseDataAsync(queueWhileDown: true, tail: true);

   static async Task LoseDataAsync(bool queueWhileDown, bool tail)
   {
      await using var topology = new BaselineTopology(queueWhileDown);
      await topology.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      await topology.ConnectPublisherAsync(relay.Address);
      (await topology.NextReadAsync()).Must().Be(0);
      var interrupted = relay.Interrupt(Exchange.BestEffortTevent, At.Request);
      await topology.PublishAsync(1);
      await interrupted.Arrived;
      if(tail)
      {
         await topology.PublishAsync(2);
         await topology.PublishAsync(3);
      }
      interrupted.Drop();
      (await topology.NextReadAsync()).Must().Be(tail ? 3 : 1);
      if(tail && queueWhileDown)
      {
         (await topology.NextTeventAsync()).Must().Be(2);
         (await topology.NextTeventAsync()).Must().Be(3);
      }
      await topology.PublishAsync(4);
      (await topology.NextTeventAsync()).Must().Be(4);
   }

   [PCT] public async Task losing_a_data_reply_and_a_notice_reply_preserves_a_second_loss_during_the_read()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      var startup = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.ConnectPublisherAsync(relay.Address);
      await startup.Arrived;
      startup.Forward();
      (await topology.NextReadAsync()).Must().Be(0);
      var releaseRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      topology.DuringRead = (state, stopping) => state == 1 ? releaseRead.Task.WaitAsync(stopping) : Task.CompletedTask;
      var dataReply = relay.Interrupt(Exchange.BestEffortTevent, At.Reply);
      var noticeReply = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.PublishAsync(1);
      await dataReply.Arrived;
      (await topology.NextTeventAsync()).Must().Be(1);
      dataReply.Drop();
      (await topology.NextReadAsync()).Must().Be(1);
      await noticeReply.Arrived;
      var repeatedNotice = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      noticeReply.Drop();
      await repeatedNotice.Arrived;
      repeatedNotice.Forward();

      var secondLoss = relay.Interrupt(Exchange.BestEffortTevent, At.Request);
      var followUpNotice = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.PublishAsync(2);
      await secondLoss.Arrived;
      secondLoss.Drop();
      await followUpNotice.Arrived;
      followUpNotice.Forward();
      releaseRead.SetResult();
      (await topology.NextReadAsync()).Must().Be(2);
      await topology.PublishAsync(3);
      (await topology.NextTeventAsync()).Must().Be(3);
   }

   [PCT] public async Task the_acknowledgement_of_an_earlier_notice_cannot_discharge_a_newer_obligation()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      var firstReply = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.Sending.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async work =>
      {
         await work.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new CountedPublication());
         await topology.ConnectPublisherAsync(relay.Address);
         await firstReply.Arrived;
         (await topology.NextReadAsync()).Must().Be(0);
         topology.State = 1;
      });
      // The publisher now owes another read on this very attachment while its first exchange is still awaiting a reply.
      var nextReply = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      firstReply.Forward();
      await nextReply.Arrived;
      nextReply.Forward();
      (await topology.NextReadAsync()).Must().Be(1);
   }

   [PCT] public async Task loss_at_one_subscriber_leaves_a_healthy_subscribers_baseline_alone()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      var healthy = new HealthySubscriber();
      await using var listening = healthy.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());
      await listening.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      await topology.PublisherDiscovery.DiscoverAsync(topology.Sending, new(topology.Receiving, typeof(AddTuery), relay.Address), new(listening, typeof(TueryOnlyTheSecondEndpointHandles)));
      await healthy.FirstBaseline.Task.WaitAsync(BaselineTopology.Patience);
      (await topology.NextReadAsync()).Must().Be(0);
      var interrupted = relay.Interrupt(Exchange.BestEffortTevent, At.Request);
      await topology.PublishAsync(1);
      await interrupted.Arrived;
      interrupted.Drop();
      (await topology.NextReadAsync()).Must().Be(1);
      await healthy.Received.Task.WaitAsync(BaselineTopology.Patience);
      healthy.Baselines.Must().Be(1);
   }

   sealed class HealthySubscriber : BestEffortEndpointDeclaration<HealthySubscriber>, IEndpointIdentity
   {
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((TueryOnlyTheSecondEndpointHandles _) => new TueryAnswer());
      public static string Name => nameof(HealthySubscriber);
      public static EndpointId Id { get; } = new(Guid.Parse("d318edd6-d1a0-4b6c-a6e5-2f92ac931d5c"));
      internal TaskCompletionSource FirstBaseline { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Received { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal int Baselines;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((ICountedPublication _) => { Received.TrySetResult(); });
      protected override void Declare(BestEffortEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(BaselineTopology.PublisherId, (_, _) =>
         {
            Interlocked.Increment(ref Baselines);
            FirstBaseline.TrySetResult();
            return Task.CompletedTask;
         });
   }

   [PCT] public async Task a_subscriber_restarting_behind_the_same_address_receives_its_own_confirmation()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      await topology.ConnectPublisherAsync(relay.Address);
      (await topology.NextReadAsync()).Must().Be(0);
      var lastPublication = relay.Interrupt(Exchange.BestEffortTevent, At.Request);
      await topology.PublishAsync(1);
      await lastPublication.Arrived;
      await topology.Receiving.StopAsync();
      await topology.RestartSubscriberAsync();
      relay.Destination = topology.Receiving.Address!;
      lastPublication.Drop();
      (await topology.NextReadAsync()).Must().Be(1);
      await topology.PublishAsync(2);
      (await topology.NextTeventAsync()).Must().Be(2);
   }

   [PCT] public async Task a_retired_routes_delayed_reply_cannot_acknowledge_its_replacements_notice()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await using var original = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      var retiredReply = original.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.ConnectPublisherAsync(original.Address);
      await retiredReply.Arrived;
      (await topology.NextReadAsync()).Must().Be(0);

      await topology.RestartSubscriberAsync();
      await using var successor = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      var newReply = successor.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.ConnectPublisherAsync(successor.Address);
      await newReply.Arrived;
      (await topology.NextReadAsync()).Must().Be(0);
      retiredReply.Forward();

      var retry = successor.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      newReply.Drop();
      await retry.Arrived;
      retry.Forward();
   }

   [PCT] public async Task a_publisher_that_restarts_under_its_stable_id_requests_a_new_baseline()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await topology.ConnectPublisherAsync();
      (await topology.NextReadAsync()).Must().Be(0);
      topology.State = 1;
      await topology.RestartPublisherAsync();
      (await topology.NextReadAsync()).Must().Be(1);
   }

   [PCT] public async Task a_failed_baseline_retries_while_the_publisher_is_idle_and_stop_cancels_the_active_read()
   {
      await using var topology = new BaselineTopology(registerOtherCallbacks: false);
      var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      topology.DuringRead = async (_, stopping) =>
      {
         try { await Task.Delay(Timeout.InfiniteTimeSpan, stopping); }
         finally { if(stopping.IsCancellationRequested) cancelled.SetResult(); }
      };
      await topology.StartAsync();
      topology.FailTheNextBaselineTuery();
      await topology.ConnectPublisherAsync();
      await topology.FailedBaselineTuery.Task.WaitAsync(BaselineTopology.Patience);
      (await topology.NextReadAsync()).Must().Be(0);
      await topology.Receiving.StopAsync();
      cancelled.Task.IsCompletedSuccessfully.Must().BeTrue();
   }
}
