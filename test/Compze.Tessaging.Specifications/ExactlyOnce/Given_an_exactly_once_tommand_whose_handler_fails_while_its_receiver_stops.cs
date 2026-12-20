using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>Starts shutdown with a handling attempt in progress. The inbox drain waits for it to finish.<br/>
/// If the handler fails and the retry policy gives up, disposing the testing host reports the failure.<br/>
/// The specification skips the initial wait for tessages in flight so the handling attempt overlaps shutdown.</summary>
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
