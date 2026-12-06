using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>Two instances of the publisher run, the older one started first. The newer one meets the subscriber and publishes<br/>
/// tevent 1. Only then does the older one meet the subscriber, and publish tevent 2, and after it the newer one publishes 3.</summary>
public class When_an_older_instance_of_a_publisher_first_meets_the_subscriber_after_a_newer_instance : UniversalTestBase
{
   HandoverTopology _topology = null!;
   DeliveryRelay _relayOfTheOlderInstance = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _relayOfTheOlderInstance = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);
      var olderInstance = await _topology.StartPublisherInstanceAsync();
      var newerInstance = await _topology.StartPublisherInstanceAsync();

      await newerInstance.MeetTheSubscriberAsync();
      await _topology.Happenings.AwaitAsync(StartNotice);
      await newerInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Handled(1));

      var theSubscribersAnswerToTheOlderInstancesStartNotice = _relayOfTheOlderInstance.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await olderInstance.MeetTheSubscriberAsync(_relayOfTheOlderInstance.Address);
      await theSubscribersAnswerToTheOlderInstancesStartNotice.Arrived;
      theSubscribersAnswerToTheOlderInstancesStartNotice.Forward();
      var theSubscribersAnswerToTheOlderInstancesTevent = _relayOfTheOlderInstance.Interrupt(Exchange.BestEffortTevent, At.Reply);
      await olderInstance.PublishAsync(2);
      await theSubscribersAnswerToTheOlderInstancesTevent.Arrived;
      theSubscribersAnswerToTheOlderInstancesTevent.Forward();

      await newerInstance.PublishAsync(3);
      await _topology.Happenings.AwaitAsync(Handled(3));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _relayOfTheOlderInstance.DisposeAsync();
   }

   [PCT] public void the_older_instances_tevent_is_never_handled() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => !it.Contains(Began(2)));

   [PCT] public void the_newer_instances_tevents_are_handled_before_and_after_it() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Contains(Handled(1)) && it.Contains(Handled(3)));

   [PCT] public void the_start_notice_handler_runs_for_the_newer_instance_alone() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Count(happening => happening == StartNotice) == 1);
}
