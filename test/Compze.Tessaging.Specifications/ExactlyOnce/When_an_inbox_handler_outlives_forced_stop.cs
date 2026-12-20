using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_an_inbox_handler_outlives_forced_stop() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   [PCT] public async Task the_attempt_times_out_and_only_the_completed_transaction_allows_handover()
   {
      await StartHostAsync();
      HandlingAttemptsGate.Close();
      await SendAsync(1);
      TimeoutException failure;
      try
      {
         await HandlingAttemptsGate.AwaitQueueLengthEqualToAsync(1);
         failure = (await InvokingAsync(() => StopReceiverAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(15)))
                             .Must().ThrowAsync<TimeoutException>()).Which;
         failure.Message.Must().Contain("Receiver").Contain("forced stop");
         Receiver.Stopped.IsCompleted.Must().BeFalse();
      }
      finally { HandlingAttemptsGate.Open(); }

      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      (await InvokingAsync(() => Receiver.Stopped.WaitAsync(TimeSpan.FromSeconds(15))).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
      //The stop threw the timeout, and the receiver's Stopped task reported it, so disposing the host doesn't throw it again.
      ((await DisposeHostWithoutAwaitingTessagesInFlightAsync())?.ToString()).Must().BeNull();
      await StartHostAsync();
      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
      GetTommandHandlingAttempts(1).Count.Must().Be(1);
   }
}
