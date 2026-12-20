using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>A handling attempt that is still running as its endpoint stops runs to its end before the endpoint's<br/>
/// inbox has drained, and when that handling attempt marks the tessage failed, the testing host's disposal reports the failure, as it<br/>
/// reports one from before the stop. The host is disposed without waiting for all tessages in flight to complete, so that the handling attempt is<br/>
/// still running as the Receiver stops: a handling attempt for a tessage that the inbox recovered at the endpoint's start, which the in-flight<br/>
/// wait doesn't wait for, runs on into the stop in the same way.</summary>
public class Given_an_exactly_once_tommand_whose_handler_fails_while_its_receiver_stops() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero))
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   AggregateException? _hostDisposalException;

   protected override async Task InitializeAsyncInternal()
   {
      FirstTommandFailureCount = int.MaxValue;
      await StartHostAsync();
      HandlingAttemptsGate.Close();
      await SendAsync(1);
      await HandlingAttemptsGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

      var disposal = DisposeHostWithoutAwaitingTessagesInFlightAsync();
      //The handling attempt fails only once the Receiver has begun stopping, so only after the host has begun disposing its endpoints.
      await AwaitReceiverStopStartedAsync(HandlingTimeout);
      HandlingAttemptsGate.Open();
      _hostDisposalException = await disposal;
   }

   [PCT] public void the_tommand_has_one_handling_attempt() => GetTommandHandlingAttempts(1).Count.Must().Be(1);

   [PCT] public void the_tommand_is_not_handled() => HandledTommandNumbers.Must().BeEmpty();

   [PCT] public void disposing_the_host_reports_the_failure_that_marked_the_tommand_failed() =>
      GetFailedTommandNumbers(_hostDisposalException).Must().SequenceEqual([1]);
}
