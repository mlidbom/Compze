using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>The old instance's tevent 1 is in the subscriber's handler, held there, when the new instance discovers the subscriber<br/>
/// and publishes tevent 2. Then the handler of 1 is let finish, and once the subscriber has handled 2, the old instance<br/>
/// publishes 3 and the new instance 4.</summary>
public class When_a_publisher_hands_over_to_a_new_instance_while_the_subscriber_handles_a_tevent_of_the_old_instance : UniversalTestBase
{
   static readonly TimeSpan NewInstanceOvertakingTimeout = TimeSpan.FromSeconds(1);

   HandoverTopology _topology = null!;
   DeliveryRelay _oldInstanceRelay = null!;
   DeliveryRelay _newInstanceRelay = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _oldInstanceRelay = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);
      _newInstanceRelay = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);

      var oldInstance = await _topology.StartPublisherInstanceAsync();
      await oldInstance.DiscoverSubscriberAsync(_oldInstanceRelay.Address);
      await _topology.Happenings.AwaitAsync(StartNotice);
      _topology.PauseTeventHandling(1);
      await oldInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Began(1));

      var newInstance = await _topology.StartPublisherInstanceAsync();
      var newInstanceTevent = _newInstanceRelay.Interrupt(Exchange.BestEffortTevent, At.Request);
      await newInstance.DiscoverSubscriberAsync(_newInstanceRelay.Address);
      await newInstance.PublishAsync(2);
      await newInstanceTevent.Arrived;
      newInstanceTevent.Forward();
      await _topology.Happenings.WaitForPossibleOccurrenceAsync(Began(2), NewInstanceOvertakingTimeout);
      _topology.ResumeTeventHandling(1);
      await _topology.Happenings.AwaitAsync(Handled(2));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);

      //The reply to tevent 1 can still be in transit after its handler completes. The old instance waits for that
      //reply before sending tevent 3, so we can identify the reply to tevent 3 by intercepting it after the request.
      var oldInstanceTevent = _oldInstanceRelay.Interrupt(Exchange.BestEffortTevent, At.Request);
      await oldInstance.PublishAsync(3);
      await oldInstanceTevent.Arrived;
      var oldInstanceTeventReply = _oldInstanceRelay.Interrupt(Exchange.BestEffortTevent, At.Reply);
      oldInstanceTevent.Forward();
      await oldInstanceTeventReply.Arrived;
      oldInstanceTeventReply.Forward();
      await newInstance.PublishAsync(4);
      await _topology.Happenings.AwaitAsync(Handled(4));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _newInstanceRelay.DisposeAsync();
      await _oldInstanceRelay.DisposeAsync();
   }

   [PCT] public void the_subscriber_finishes_handling_the_old_instances_tevent_before_it_starts_the_new_instances_tevent() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.IndexOf(Began(2)));

   [PCT] public void the_start_notice_handler_runs_for_the_new_instance_only_after_the_old_instances_tevent_is_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.LastIndexOf(StartNotice));

   [PCT] public void a_tevent_the_old_instance_publishes_after_the_handover_is_never_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => !it.Contains(Began(3)));
}
