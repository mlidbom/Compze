using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The Sender sends the Receiver a tommand it can't deserialize, and then one it can. The Receiver's retry policy is the<br/>
/// default, which tries a failing tommand again for five minutes, while the tommands behind it wait. No try can mend a body the<br/>
/// Receiver can't read, so it marks the tommand failed at its first try, and goes on with the second. The host is disposed once<br/>
/// its endpoints are at rest, before anything is asserted.</summary>
public class When_the_receiver_cannot_deserialize_an_exactly_once_tommand() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(30);

   FailedTessage _theFailedTommand = null!;
   string _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith = null!;
   AggregateException? _hostDisposalException;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(NumberedExactlyOnceTommand.WhichNoEndpointCanDeserialize(1));
      await SendAsync(2);
      //The first tommand keeps its place in the order, so the second is handled once the first is marked failed.
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: Patience);
      _theFailedTommand = (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single();
      _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith = await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync();
      _hostDisposalException = await DisposeHostAsync();
   }

   [PCT] public void the_receiver_handles_the_second_tommand() => HandledTommandNumbers.Must().SequenceEqual([2]);
   [PCT] public void the_receivers_handler_never_runs_for_the_tommand_it_cannot_deserialize() => TriesOf(1).Must().BeEmpty();
   [PCT] public void the_receiver_lists_the_tommand_it_cannot_deserialize_failed() => _theFailedTommand.Id.Must().Be(IdOfTheTommand(1));
   [PCT] public void after_one_failed_try() => _theFailedTommand.FailedHandlingAttempts.Must().Be(1);
   [PCT] public void whose_failure_is_the_deserializations() =>
      _theFailedTommand.LastFailure.ExceptionType.Must().Be(typeof(IntentionalDeserializationFailureException).GetFullNameCompilable());
   [PCT] public void the_receiver_marks_it_failed_with_the_failure_of_its_deserialization() =>
      _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith.Must().Be(IntentionalDeserializationFailureException.OfATommandNoEndpointCanDeserialize().Message);
   [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_a_failed_try_and_then_a_mark() =>
      KindsOfTheAdministrationTeventsTheReceiverObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();
}
