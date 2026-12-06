using System.Diagnostics;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>The subscriber handled the old instance's tevent 1, and the old instance stopped, closing its connection, before<br/>
/// the new instance meets the subscriber and publishes tevent 2.</summary>
public class When_a_publisher_hands_over_to_a_new_instance_after_the_old_instance_stopped : UniversalTestBase
{
   //Far below the ten-second handover limit, which only an old instance that stays connected makes the subscriber wait.
   static readonly TimeSpan NoWaitForTheHandoverLimit = TimeSpan.FromSeconds(5);

   HandoverTopology _topology = null!;
   TimeSpan _timeUntilTheNewInstancesStartNoticeHandlerRan;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      var oldInstance = await _topology.StartPublisherInstanceAsync();
      await oldInstance.MeetTheSubscriberAsync();
      await _topology.Happenings.AwaitAsync(StartNotice);
      await oldInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Handled(1));
      await oldInstance.DisposeAsync();

      var newInstance = await _topology.StartPublisherInstanceAsync();
      var sinceTheNewInstanceBeganToMeetTheSubscriber = Stopwatch.StartNew();
      await newInstance.MeetTheSubscriberAsync();
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);
      _timeUntilTheNewInstancesStartNoticeHandlerRan = sinceTheNewInstanceBeganToMeetTheSubscriber.Elapsed;
      await newInstance.PublishAsync(2);
      await _topology.Happenings.AwaitAsync(Handled(2));
   }

   protected override async Task DisposeAsyncInternal() => await _topology.DisposeAsync();

   [PCT] public void the_start_notice_handler_runs_for_the_new_instance_without_waiting_for_the_handover_limit() =>
      _timeUntilTheNewInstancesStartNoticeHandlerRan.Must().BeLessThan(NoWaitForTheHandoverLimit);

   [PCT] public void the_subscriber_handles_the_old_instances_tevent_and_then_the_new_instances() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.IndexOf(Handled(1)) < it.IndexOf(Began(2)));
}
