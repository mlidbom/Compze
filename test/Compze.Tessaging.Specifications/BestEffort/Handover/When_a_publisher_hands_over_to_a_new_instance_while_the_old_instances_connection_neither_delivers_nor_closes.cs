using System.Diagnostics;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>The old instance's tevent 1 is held in a relay in front of the subscriber, so the old instance's connection stays<br/>
/// open and delivers nothing, when the new instance meets the subscriber and publishes tevent 2. Once the subscriber has<br/>
/// handled 2, the relay lets 1 through, and the new instance publishes 3.</summary>
public class When_a_publisher_hands_over_to_a_new_instance_while_the_old_instances_connection_neither_delivers_nor_closes : UniversalTestBase
{
   static readonly TimeSpan TheHandoverLimit = TimeSpan.FromSeconds(10);
   //The limit's timer measures from when the handover started, which is after the stopwatch started.
   static readonly TimeSpan TheTimersGranularity = TimeSpan.FromMilliseconds(100);

   HandoverTopology _topology = null!;
   DeliveryRelay _relayOfTheOldInstance = null!;
   TimeSpan _timeUntilTheNewInstancesStartNoticeHandlerRan;
   TimeSpan _timeUntilTheNewInstancesTeventWasHandled;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _relayOfTheOldInstance = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);

      var oldInstance = await _topology.StartPublisherInstanceAsync();
      await oldInstance.MeetTheSubscriberAsync(_relayOfTheOldInstance.Address);
      await _topology.Happenings.AwaitAsync(StartNotice);
      var heldInTheOldInstancesConnection = _relayOfTheOldInstance.Interrupt(Exchange.BestEffortTevent, At.Request);
      await oldInstance.PublishAsync(1);
      await heldInTheOldInstancesConnection.Arrived;

      var newInstance = await _topology.StartPublisherInstanceAsync();
      var sinceTheNewInstanceBeganToMeetTheSubscriber = Stopwatch.StartNew();
      await newInstance.MeetTheSubscriberAsync();
      await newInstance.PublishAsync(2);
      //Each is measured once it happened, or later, so neither is measured shorter than it was.
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);
      _timeUntilTheNewInstancesStartNoticeHandlerRan = sinceTheNewInstanceBeganToMeetTheSubscriber.Elapsed;
      await _topology.Happenings.AwaitAsync(Handled(2));
      _timeUntilTheNewInstancesTeventWasHandled = sinceTheNewInstanceBeganToMeetTheSubscriber.Elapsed;

      var theSubscribersAnswerToTheOldInstance = _relayOfTheOldInstance.Interrupt(Exchange.BestEffortTevent, At.Reply);
      heldInTheOldInstancesConnection.Forward();
      await theSubscribersAnswerToTheOldInstance.Arrived;
      theSubscribersAnswerToTheOldInstance.Forward();
      await newInstance.PublishAsync(3);
      await _topology.Happenings.AwaitAsync(Handled(3));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _relayOfTheOldInstance.DisposeAsync();
   }

   [PCT] public void the_new_instances_tevent_is_handled_only_once_the_handover_limit_of_ten_seconds_has_passed() =>
      _timeUntilTheNewInstancesTeventWasHandled.Must().BeGreaterThanOrEqualTo(TheHandoverLimit - TheTimersGranularity);

   [PCT] public void the_start_notice_handler_runs_for_the_new_instance_only_once_the_handover_limit_has_passed() =>
      _timeUntilTheNewInstancesStartNoticeHandlerRan.Must().BeGreaterThanOrEqualTo(TheHandoverLimit - TheTimersGranularity);

   [PCT] public void the_old_instances_tevent_that_its_connection_delivers_after_the_handover_is_never_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => !it.Contains(Began(1)));
}
