using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>The old instance's tevent 1 is in the subscriber's handler, held there, when the new instance meets the subscriber<br/>
/// and publishes tevent 2. Then the handler of 1 is let finish, and once the subscriber has handled 2, the old instance<br/>
/// publishes 3 and the new instance 4.</summary>
public class When_a_publisher_hands_over_to_a_new_instance_while_the_subscriber_handles_a_tevent_of_the_old_instance : UniversalTestBase
{
   static readonly TimeSpan TheChanceGivenTheNewInstancesTeventToOvertake = TimeSpan.FromSeconds(1);

   HandoverTopology _topology = null!;
   DeliveryRelay _relayOfTheOldInstance = null!;
   DeliveryRelay _relayOfTheNewInstance = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _relayOfTheOldInstance = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);
      _relayOfTheNewInstance = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);

      var oldInstance = await _topology.StartPublisherInstanceAsync();
      await oldInstance.MeetTheSubscriberAsync(_relayOfTheOldInstance.Address);
      await _topology.Happenings.AwaitAsync(StartNotice);
      _topology.HoldTheHandlingOf(1);
      await oldInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Began(1));

      var newInstance = await _topology.StartPublisherInstanceAsync();
      var theNewInstancesTevent = _relayOfTheNewInstance.Interrupt(Exchange.BestEffortTevent, At.Request);
      await newInstance.MeetTheSubscriberAsync(_relayOfTheNewInstance.Address);
      await newInstance.PublishAsync(2);
      await theNewInstancesTevent.Arrived;
      theNewInstancesTevent.Forward();
      await _topology.Happenings.GiveTheChanceToHappenAsync(Began(2), TheChanceGivenTheNewInstancesTeventToOvertake);
      _topology.ReleaseTheHandlingOf(1);
      await _topology.Happenings.AwaitAsync(Handled(2));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);

      //The subscriber's answer to 1 can still be on its way to the old instance, after the handler of 1 has recorded that it
      //handled it. The old instance sends 3 only once it has that answer, so the answer after 3 arrives is the one to 3.
      var theOldInstancesTevent = _relayOfTheOldInstance.Interrupt(Exchange.BestEffortTevent, At.Request);
      await oldInstance.PublishAsync(3);
      await theOldInstancesTevent.Arrived;
      var theSubscribersAnswerToTheOldInstance = _relayOfTheOldInstance.Interrupt(Exchange.BestEffortTevent, At.Reply);
      theOldInstancesTevent.Forward();
      await theSubscribersAnswerToTheOldInstance.Arrived;
      theSubscribersAnswerToTheOldInstance.Forward();
      await newInstance.PublishAsync(4);
      await _topology.Happenings.AwaitAsync(Handled(4));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _relayOfTheNewInstance.DisposeAsync();
      await _relayOfTheOldInstance.DisposeAsync();
   }

   [PCT] public void the_subscriber_handles_the_old_instances_tevent_to_the_end_before_it_begins_the_new_instances_tevent() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.IndexOf(Began(2)));

   [PCT] public void the_start_notice_handler_runs_for_the_new_instance_only_after_the_old_instances_tevent_is_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.LastIndexOf(StartNotice));

   [PCT] public void a_tevent_the_old_instance_publishes_after_the_handover_is_never_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => !it.Contains(Began(3)));
}
