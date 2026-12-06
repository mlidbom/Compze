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
   const int MostTeventsTheSubscriberDropsBeforeItSeesTheNewerInstancesConnectionEnd = 1_000;

   HandoverTopology _topology = null!;
   DeliveryRelay _relayOfTheOlderInstance = null!;
   int _theFirstTeventHandedBack;

   protected override async Task InitializeAsyncInternal()
   {
      _topology = await HandoverTopology.StartAsync();
      _relayOfTheOlderInstance = await DeliveryRelay.StartAsync(_topology.Subscriber.Address!);
      var olderInstance = await _topology.StartPublisherInstanceAsync();
      await olderInstance.MeetTheSubscriberAsync(_relayOfTheOlderInstance.Address);
      await _topology.Happenings.AwaitAsync(StartNotice);
      _topology.HoldTheHandlingOf(1);
      await olderInstance.PublishAsync(1);
      await _topology.Happenings.AwaitAsync(Began(1));

      var newerInstance = await _topology.StartPublisherInstanceAsync();
      await newerInstance.MeetTheSubscriberAsync();
      await newerInstance.PublishAsync(2);
      _topology.ReleaseTheHandlingOf(1);
      await _topology.Happenings.AwaitAsync(Handled(2));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 2);
      await newerInstance.DisposeAsync();

      _theFirstTeventHandedBack = await PublishFromUntilTheSubscriberHandlesOneAsync(olderInstance, firstNumber: 3);
      await olderInstance.PublishAsync(_theFirstTeventHandedBack + 1);
      await _topology.Happenings.AwaitAsync(Handled(_theFirstTeventHandedBack + 1));
      await _topology.Happenings.AwaitAsync(StartNotice, times: 3);
   }

   ///<summary>Publishes from <paramref name="instance"/> until the subscriber handles a tevent, each one once the subscriber has<br/>
   /// answered the one before: it writes its answer after the handler ran, so whether it handled a tevent is known by then.</summary>
   async Task<int> PublishFromUntilTheSubscriberHandlesOneAsync(PublisherInstance instance, int firstNumber)
   {
      for(var number = firstNumber; number < firstNumber + MostTeventsTheSubscriberDropsBeforeItSeesTheNewerInstancesConnectionEnd; number++)
      {
         var theSubscribersAnswer = _relayOfTheOlderInstance.Interrupt(Exchange.BestEffortTevent, At.Reply);
         await instance.PublishAsync(number);
         await theSubscribersAnswer.Arrived;
         theSubscribersAnswer.Forward();
         if(_topology.Happenings.SoFar.Contains(Handled(number))) return number;
      }
      throw new TimeoutException($"The subscriber dropped {MostTeventsTheSubscriberDropsBeforeItSeesTheNewerInstancesConnectionEnd} tevents of the older instance in a row. What happened: {string.Join(", ", _topology.Happenings.SoFar)}");
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _topology.DisposeAsync();
      await _relayOfTheOlderInstance.DisposeAsync();
   }

   [PCT] public void the_subscriber_handles_the_older_instances_tevents_again() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Contains(Handled(_theFirstTeventHandedBack)) && it.Contains(Handled(_theFirstTeventHandedBack + 1)));

   [PCT] public void the_start_notice_handler_runs_again_though_the_older_instance_sends_no_new_start_notice() =>
      _topology.Happenings.SoFar.Must().Satisfy(it => it.Count(happening => happening == StartNotice) == 3);
}
