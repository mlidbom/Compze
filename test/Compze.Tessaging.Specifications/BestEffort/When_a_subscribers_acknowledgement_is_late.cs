using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;

namespace Compze.Tessaging.Specifications.BestEffort;

public class When_a_subscribers_acknowledgement_is_late
{
   [PCT] public async Task the_publishers_clock_ends_the_attempt_and_releases_the_retry()
   {
      var clock = new PublisherClock();
      await using var topology = new BaselineTopology(publisherClock: clock);
      await topology.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(topology.Receiving.Address!);
      var held = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Reply);
      await topology.ConnectPublisherAsync(relay.Address);
      await held.Arrived;

      var retry = relay.Interrupt(Exchange.DeliveryStartedOrResumedNotice, At.Request);
      clock.AttemptTimed.Must().BeTrue();
      clock.Advance(TimeSpan.FromSeconds(5));
      await clock.BackoffStarted.WaitAsync(BaselineTopology.WaitTimeout);
      held.Forward();
      var retryArrived = retry.Arrived;
      retryArrived.IsCompleted.Must().BeFalse();
      clock.Advance(TimeSpan.FromMilliseconds(100));
      await retryArrived;
      retry.Forward();
   }

   sealed class PublisherClock : FakeTimeProvider
   {
      readonly TaskCompletionSource _backoffStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal Task BackoffStarted => _backoffStarted.Task;
      internal bool AttemptTimed { get; private set; }

      public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
      {
         var timer = base.CreateTimer(callback, state, dueTime, period);
         if(dueTime == TimeSpan.FromSeconds(5)) AttemptTimed = true;
         if(dueTime == TimeSpan.FromMilliseconds(100)) _backoffStarted.TrySetResult();
         return timer;
      }
   }
}
