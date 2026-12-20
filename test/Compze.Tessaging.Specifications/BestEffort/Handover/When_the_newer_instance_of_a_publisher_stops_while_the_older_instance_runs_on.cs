using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;
using static Compze.Tessaging.Specifications.BestEffort.Handover.HandoverTopology;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>The publisher handed over from the older instance to a newer one, which then stopped, closing its connection, while<br/>
/// the older instance runs on and publishes again: tevent after tevent, until the subscriber handles one, which it does once<br/>
/// it has seen the newer instance's connection end. Then the older instance publishes one more.</summary>
public class When_the_newer_instance_of_a_publisher_stops_while_the_older_instance_runs_on : UniversalTestBase
{
   const int MaxDroppedTeventsBeforeDisconnectDetection = 1_000;

   HandoverTopology _topology = null!;
   DeliveryRelay _olderInstanceRelay = null!;
   int _firstTeventAfterDeliveryResumes;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _olderInstanceRelay = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);
      var olderInstance = await _topology.StartPublisherInstanceAsync();
      await olderInstance.DiscoverSubscriberAsync(_olderInstanceRelay.Address);
      await _topology.Happenings.AwaitAsync(StartNotice);
      _topology.PauseTeventHandling(1);
      await olderInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Began(1));

      var newerInstance = await _topology.StartPublisherInstanceAsync();
      await newerInstance.DiscoverSubscriberAsync();
      await newerInstance.PublishAsync(2);
      _topology.ResumeTeventHandling(1);
      await _topology.Happenings.AwaitAsync(Handled(2));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);
      await newerInstance.DisposeAsync();

      _firstTeventAfterDeliveryResumes = await PublishUntilHandlingResumesAsync(olderInstance, firstNumber: 3);
      await olderInstance.PublishAsync(_firstTeventAfterDeliveryResumes + 1);
      await _topology.Happenings.AwaitAsync(Handled(_firstTeventAfterDeliveryResumes + 1));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 3);
   }

   ///<summary>Publishes from <paramref name="instance"/> until the subscriber handles a tevent. Waits for each reply<br/>
   /// before publishing again because the subscriber responds only after handling or dropping the tevent.</summary>
   async Task<int> PublishUntilHandlingResumesAsync(PublisherInstance instance, int firstNumber)
   {
      for(var number = firstNumber; number < firstNumber + MaxDroppedTeventsBeforeDisconnectDetection; number++)
      {
         var subscriberReply = _olderInstanceRelay.Interrupt(Exchange.BestEffortTevent, At.Reply);
         await instance.PublishAsync(number);
         await subscriberReply.Arrived;
         subscriberReply.Forward();
         if(_topology.Happenings.SoFar.Contains(Handled(number))) return number;
      }
      throw new TimeoutException($"The subscriber dropped {MaxDroppedTeventsBeforeDisconnectDetection} tevents of the older instance in a row. What happened: {string.Join(", ", _topology.Happenings.SoFar)}");
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _olderInstanceRelay.DisposeAsync();
   }

   [PCT] public void the_subscriber_handles_the_older_instances_tevents_again() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Contains(Handled(_firstTeventAfterDeliveryResumes)) && it.Contains(Handled(_firstTeventAfterDeliveryResumes + 1)));

   [PCT] public void the_start_notice_handler_runs_again_though_the_older_instance_sends_no_new_start_notice() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Count(happening => happening == StartNotice) == 3);
}
