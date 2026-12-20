using Compze.Contracts;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

///<summary>The first two handling attempts fail. The receiver marks the tommand failed each time.<br/>
/// The retry follows observation of the first mark. The host is disposed with no tessages in flight.</summary>
public class Given_an_exactly_once_tommand_the_receiver_marked_failed_again_after_its_retry : ExactlyOnceSenderAndReceiverSpecification
{
   static readonly WaitTimeout ObservationTimeout = WaitTimeout.Seconds(30);

   FailedTessagesPage _receiversFailedTessages = null!;
   AggregateException? _hostDisposalException;
   IReadOnlyList<string> _receiverFailureMessages = null!;

   public Given_an_exactly_once_tommand_the_receiver_marked_failed_again_after_its_retry() : base(RetryPolicy.GiveUpAfter(TimeSpan.Zero)) => TriesOfTheFirstTommandThatFail = 2;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(1);
      //Its failed handling attempt and its mark.
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: ObservationTimeout);
      await ReceiversAdministration.Navigator.PostAsync((await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single().Retry._assert().NotNull());
      //The retry's failed handling attempt and its mark.
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(4, timeout: ObservationTimeout);
      _receiversFailedTessages = await FailedTessagesOfAsync(ReceiversAdministration);
      _receiverFailureMessages = [await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync(),
                                                                     await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync()];
      _hostDisposalException = await DisposeHostAsync();
   }

   ITessageHandlingAttemptFailed SecondHandlingAttemptFailure => AdministrationTeventsTheReceiverObserved.OfType<ITessageHandlingAttemptFailed>().Last();
   ITessageMarkedFailed SecondMark => AdministrationTeventsTheReceiverObserved.OfType<ITessageMarkedFailed>().Last();

   [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_a_failed_handling_attempt_and_a_mark_for_each_handling_attempt() =>
      KindsOfTheAdministrationTeventsTheReceiverObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed), nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
   [PCT] public void the_second_failed_handling_attempt_is_the_second_failed_handling_attempt_of_the_tommand() => SecondHandlingAttemptFailure.FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_second_mark_reports_two_failed_handling_attempts() => SecondMark.FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_second_mark_reports_the_failure_of_the_retry() => SecondMark.LastFailure.Message.Must().Be("Intentional failure of try 2 of tommand 1");
   [PCT] public void the_receiver_lists_the_tommand_with_two_failed_handling_attempts() => _receiversFailedTessages.FailedTessages.Single().FailedHandlingAttempts.Must().Be(2);
   [PCT] public void the_receiver_marks_the_tommand_failed_with_the_failure_of_each_handling_attempt() =>
      _receiverFailureMessages.Must().SequenceEqual(["Intentional failure of try 1 of tommand 1", "Intentional failure of try 2 of tommand 1"]);
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();
}
