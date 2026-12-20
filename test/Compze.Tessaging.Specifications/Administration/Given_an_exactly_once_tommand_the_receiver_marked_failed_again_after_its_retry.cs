using Compze.Contracts;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

///<summary>The Receiver's retry policy gives up at once, and the first two tries of the tommand fail: the first try marks it<br/>
/// failed, it is retried once the Receiver's observer has observed the mark, and the retry's try marks it failed again. The<br/>
/// host is disposed once its endpoints are at rest, before anything is asserted.</summary>
public class Given_an_exactly_once_tommand_the_receiver_marked_failed_again_after_its_retry : ExactlyOnceSenderAndReceiverSpecification
{
   static readonly WaitTimeout ObservationTimeout = WaitTimeout.Seconds(30);

   FailedTessagesPage _receiversFailedTessages = null!;
   AggregateException? _hostDisposalException;
   IReadOnlyList<string> _messagesOfTheFailuresTheReceiverMarkedTheTommandFailedWith = null!;

   public Given_an_exactly_once_tommand_the_receiver_marked_failed_again_after_its_retry() : base(RetryPolicy.GiveUpAfter(TimeSpan.Zero)) => TriesOfTheFirstTommandThatFail = 2;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(1);
      //Its failed try and its mark.
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: ObservationTimeout);
      await ReceiversAdministration.ThisEndpoint.PostAsync((await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single().Retry._assert().NotNull());
      //The retry's failed try and its mark.
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(4, timeout: ObservationTimeout);
      _receiversFailedTessages = await FailedTessagesOfAsync(ReceiversAdministration);
      _messagesOfTheFailuresTheReceiverMarkedTheTommandFailedWith = [await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync(),
                                                                     await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync()];
      _hostDisposalException = await DisposeHostAsync();
   }

   ITessageHandlingAttemptFailed TheSecondFailedTry => AdministrationTeventsTheReceiverObserved.OfType<ITessageHandlingAttemptFailed>().Last();
   ITessageMarkedFailed TheSecondMark => AdministrationTeventsTheReceiverObserved.OfType<ITessageMarkedFailed>().Last();

   [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_a_failed_try_and_a_mark_for_each_try() =>
      KindsOfTheAdministrationTeventsTheReceiverObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed), nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
   [PCT] public void the_second_failed_try_is_the_second_failed_try_of_the_tommand() => TheSecondFailedTry.FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_second_mark_tells_two_failed_tries() => TheSecondMark.FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_second_mark_tells_the_failure_of_the_retrys_try() => TheSecondMark.LastFailure.Message.Must().Be("Intentional failure of try 2 of tommand 1");
   [PCT] public void the_receiver_lists_the_tommand_with_two_failed_tries() => _receiversFailedTessages.FailedTessages.Single().FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_receiver_marks_the_tommand_failed_with_the_failure_of_each_try() =>
      _messagesOfTheFailuresTheReceiverMarkedTheTommandFailedWith.Must().SequenceEqual(["Intentional failure of try 1 of tommand 1", "Intentional failure of try 2 of tommand 1"]);
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();
}
