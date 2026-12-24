using Compze.Internals.Contracts;
using Compze.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

///<summary>The receiver gives up after the first failed handling attempt, marks the first tommand failed,<br/>
/// then handles the second. The host is disposed with no tessages in flight before the assertions run.</summary>
public class Given_an_exactly_once_tommand_the_receiver_marked_failed : ExactlyOnceSenderAndReceiverSpecification
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   FailedTessagesPage _receiversFailedTessages = null!;
   FailedTessagesPage _sendersFailedTessages = null!;
   AggregateException? _hostDisposalException;
   string _receiverFailureMessage = null!;
   DateTime _sentUtc;
   DateTime _listedUtc;

   public Given_an_exactly_once_tommand_the_receiver_marked_failed() : base(RetryPolicy.GiveUpAfter(TimeSpan.Zero)) => FirstTommandFailureCount = 1;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      _sentUtc = DateTime.UtcNow;
      await SendAsync(1);
      await SendAsync(2);
      //The first tommand blocks the second until the receiver marks the first failed.
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      _receiversFailedTessages = await GetFailedTessagesAsync(ReceiversAdministration);
      _listedUtc = DateTime.UtcNow;
      _sendersFailedTessages = await GetFailedTessagesAsync(SendersAdministration);
      _receiverFailureMessage = await GetTommandFailureMessageAsync();

      await ActAfterFailureAsync();
      _hostDisposalException = await DisposeHostAsync();
   }

   ///<summary>What a specification does once the Receiver has marked the first tommand failed, while the host runs.</summary>
   protected virtual Task ActAfterFailureAsync() => Task.CompletedTask;

   protected FailedTessageResource FailedTommand => _receiversFailedTessages.FailedTessages.Single();

   protected AggregateException? HostDisposalException => _hostDisposalException;

   ITessageHandlingAttemptFailed ObservedHandlingAttemptFailure => ObservedAdministrationTevents.OfType<ITessageHandlingAttemptFailed>().Single();
   ITessageMarkedFailed ObservedMark => ObservedAdministrationTevents.OfType<ITessageMarkedFailed>().Single();

   protected async Task RetryFailedTommandAsync() => await ReceiversAdministration.Navigator.PostAsync(FailedTommand.Retry._assert().NotNull());

   [PCT] public void the_receiver_lists_one_failed_tessage() => _receiversFailedTessages.FailedTessages.Must().HaveCount(1);
   [PCT] public void on_its_last_page() => _receiversFailedTessages.Next.Must().BeNull();
   [PCT] public void the_failed_tessage_is_the_first_tommand() => FailedTommand.Id.Must().Be(GetTommandId(1));
   [PCT] public void the_failed_tessage_was_marked_failed_after_it_was_sent_and_before_it_was_listed() =>
      FailedTommand.MarkedFailedAt.Must().Satisfy(it => _sentUtc <= it && it <= _listedUtc);
   [PCT] public void the_failed_tessage_is_of_the_tommands_type() => FailedTommand.TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void the_failed_tessage_was_sent_by_the_sender() => FailedTommand.Sender.Must().Be(SendersId);
   [PCT] public void one_handling_attempt_of_the_failed_tessage_failed() => FailedTommand.FailedHandlingAttempts.Must().Be(1);
   [PCT] public void the_failed_tessages_last_failure_is_of_the_type_of_the_exception_its_handler_threw() => FailedTommand.LastFailure.ExceptionType.Must().Be(typeof(IntentionalHandlerFailureException).GetFullNameCompilable());
   [PCT] public void the_failed_tessages_last_failure_has_the_message_of_the_exception_its_handler_threw() => FailedTommand.LastFailure.Message.Must().Be("Intentional failure of handling attempt 1 of tommand 1");
   [PCT] public void the_sender_lists_no_failed_tessage() => _sendersFailedTessages.FailedTessages.Must().BeEmpty();
   [PCT] public void the_receiver_marks_the_tommand_failed_with_the_failure_of_its_first_handling_attempt() =>
      _receiverFailureMessage.Must().Be("Intentional failure of handling attempt 1 of tommand 1");
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();

   [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_a_failed_handling_attempt_and_then_a_mark() =>
      ObservedAdministrationTeventKinds.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
   [PCT] public void the_failed_handling_attempt_is_reported_by_the_receiver() => ObservedHandlingAttemptFailure.Endpoint.Must().Be(ReceiversId);
   [PCT] public void the_failed_handling_attempt_is_of_the_first_tommand() => ObservedHandlingAttemptFailure.TessageId.Must().Be(GetTommandId(1));
   [PCT] public void the_failed_handling_attempt_reports_that_the_sender_sent_the_tommand() => ObservedHandlingAttemptFailure.Sender.Must().Be(SendersId);
   [PCT] public void the_failed_handling_attempt_reports_the_tommands_type() => ObservedHandlingAttemptFailure.TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void the_failed_handling_attempt_is_the_first_failed_handling_attempt_of_the_tommand() => ObservedHandlingAttemptFailure.FailedHandlingAttempts.Must().Be(1);
   [PCT] public void the_failed_handling_attempt_reports_the_type_of_the_exception_its_handler_threw() => ObservedHandlingAttemptFailure.Failure.ExceptionType.Must().Be(typeof(IntentionalHandlerFailureException).GetFullNameCompilable());
   [PCT] public void the_failed_handling_attempt_reports_the_message_of_the_exception_its_handler_threw() => ObservedHandlingAttemptFailure.Failure.Message.Must().Be("Intentional failure of handling attempt 1 of tommand 1");
   [PCT] public void the_mark_is_reported_by_the_receiver() => ObservedMark.Endpoint.Must().Be(ReceiversId);
   [PCT] public void the_mark_is_of_the_first_tommand() => ObservedMark.TessageId.Must().Be(GetTommandId(1));
   [PCT] public void the_mark_reports_the_time_the_receiver_lists_the_tommand_marked_failed_at() => ObservedMark.MarkedFailedAt.Must().Be(FailedTommand.MarkedFailedAt);
   [PCT] public void the_mark_reports_the_failed_handling_attempts_the_receiver_lists() => ObservedMark.FailedHandlingAttempts.Must().Be(FailedTommand.FailedHandlingAttempts);
   [PCT] public void the_mark_reports_the_last_failure_the_receiver_lists() => ObservedMark.LastFailure.ToString().Must().Be(FailedTommand.LastFailure.ToString());
   [PCT] public void the_receivers_observer_of_failed_handling_attempts_of_numbered_tommands_observes_one_with_the_first_tommand() =>
      ObservedFailedTommandHandlingAttempts.Single().Tessage.Number.Must().Be(1);
   [PCT] public void the_receivers_observer_of_marks_of_exactly_once_tommands_observes_one_with_the_first_tommand() =>
      ObservedTommandFailureMarks.Single().Tessage.Id.Must().Be(GetTommandId(1));

   public class when_it_is_retried : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      FailedTessagesPage _receiverFailuresAfterRetry = null!;

      protected override async Task ActAfterFailureAsync()
      {
         await base.ActAfterFailureAsync();
         await RetryFailedTommandAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
         _receiverFailuresAfterRetry = await GetFailedTessagesAsync(ReceiversAdministration);
      }

      [PCT] public void the_receiver_handles_it_after_the_second_tommand() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_handling_attempt() => GetTommandHandlingAttempts(1).Count.Must().Be(2);
      [PCT] public void the_receiver_lists_no_failed_tessage() => _receiverFailuresAfterRetry.FailedTessages.Must().BeEmpty();
      [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_no_more() => ObservedAdministrationTevents.Count.Must().Be(2);

      public class and_retried_again_once_it_is_handled : when_it_is_retried
      {
         protected override async Task ActAfterFailureAsync()
         {
            await base.ActAfterFailureAsync();
            await RetryFailedTommandAsync();
         }

         [PCT] public void the_receiver_handles_it_once() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
         [PCT] public void the_receiver_makes_no_more_handling_attempts() => GetTommandHandlingAttempts(1).Count.Must().Be(2);
      }
   }

   public class when_its_retry_is_posted_to_the_senders_administration : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      Exception _rejection = null!;
      FailedTessagesPage _receiverFailuresAfterRejection = null!;

      protected override async Task ActAfterFailureAsync()
      {
         await base.ActAfterFailureAsync();
         _rejection = (await InvokingAsync(() => SendersAdministration.Navigator.PostAsync(FailedTommand.Retry._assert().NotNull())).Must().ThrowAsync<Exception>()).Which;
         _receiverFailuresAfterRejection = await GetFailedTessagesAsync(ReceiversAdministration);
      }

      [PCT] public void the_post_fails_naming_the_receiver_as_the_endpoint_the_tommand_is_addressed_to() => _rejection.Message.Must().Contain($"addressed to endpoint {ReceiversId}");
      [PCT] public void the_receiver_still_lists_the_tommand_as_failed() => _receiverFailuresAfterRejection.FailedTessages.Single().Id.Must().Be(FailedTommand.Id);
   }

   public class when_looking_up_one_tessage : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      Option<FailedTessageResource> _failed = null!, _handled = null!, _afterRetry = null!;
      Option<FailedTessageResource<IExactlyOnceTommand>> _typed = null!, _typedAfterRetry = null!;
      Option<FailedTessageResource<IExactlyOnceTevent>> _wrongType = null!;

      protected override async Task ActAfterFailureAsync()
      {
         var administration = ReceiversAdministration.Navigator;
         var byId = EndpointAdministration.FailedTessageWithId(FailedTommand.Id);
         var typedById = EndpointAdministration.FailedTessageWithId<IExactlyOnceTommand>(FailedTommand.Id);
         _failed = await administration.GetAsync(byId);
         _handled = await administration.GetAsync(EndpointAdministration.FailedTessageWithId(GetTommandId(2)));
         _typed = await administration.GetAsync(typedById);
         _wrongType = await administration.GetAsync(EndpointAdministration.FailedTessageWithId<IExactlyOnceTevent>(FailedTommand.Id));
         await RetryFailedTommandAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
         _afterRetry = await administration.GetAsync(byId);
         _typedAfterRetry = await administration.GetAsync(typedById);
      }

      [PCT] public void the_failed_tessage_is_found_by_id() => ((Option<FailedTessageResource>.Some)_failed).Value.Id.Must().Be(FailedTommand.Id);
      [PCT] public void the_typed_lookup_deserializes_an_assignable_tommand() =>
         ((NumberedExactlyOnceTommand)((Option<FailedTessageResource<IExactlyOnceTommand>>.Some)_typed).Value.Tessage).Number.Must().Be(1);
      [PCT] public void a_tessage_that_succeeded_has_no_failure() => _handled.Must().BeExactType<Option<FailedTessageResource>.None>();
      [PCT] public void the_wrong_tessage_type_has_no_match() => _wrongType.Must().BeExactType<Option<FailedTessageResource<IExactlyOnceTevent>>.None>();
      [PCT] public void a_successful_retry_removes_the_failure() => _afterRetry.Must().BeExactType<Option<FailedTessageResource>.None>();
      [PCT] public void a_successful_retry_removes_the_typed_failure() => _typedAfterRetry.Must().BeExactType<Option<FailedTessageResource<IExactlyOnceTommand>>.None>();
   }

   public class when_reading_by_tessage_type : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      [PCT] public void an_assignable_tommand_includes_its_deserialized_body() => ((NumberedExactlyOnceTommand)_matching.FailedTessages.Single().Tessage).Number.Must().Be(1);
      [PCT] public void a_different_tessage_type_has_an_empty_last_page() => _other.FailedTessages.Must().BeEmpty();
      [PCT] public void a_later_lower_bound_excludes_an_assignable_tommand() => _later.FailedTessages.Must().BeEmpty();

      FailedTessagesPage<IExactlyOnceTommand> _matching = null!;
      FailedTessagesPage<IExactlyOnceTevent> _other = null!;
      FailedTessagesPage<IExactlyOnceTommand> _later = null!;

      protected override async Task ActAfterFailureAsync()
      {
         var administration = ReceiversAdministration.Navigator;
         var mark = FailedTommand.MarkedFailedAt;
         _matching = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>(mark));
         _other = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTevent>());
         _later = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>(mark.AddTicks(1)));
      }
   }

   public class when_reading_from_its_mark_time : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      FailedTessagesPage _atMarkTime = null!;
      FailedTessagesPage _afterMarkTime = null!;

      protected override async Task ActAfterFailureAsync()
      {
         var administration = ReceiversAdministration.Navigator;
         var mark = FailedTommand.MarkedFailedAt;
         _atMarkTime = await administration.GetAsync(EndpointAdministration.FailedTessagesMarkedSince(mark));
         _afterMarkTime = await administration.GetAsync(EndpointAdministration.FailedTessagesMarkedSince(mark.AddTicks(1)));
      }

      [PCT] public void the_mark_time_is_inclusive() => _atMarkTime.FailedTessages.Select(it => it.Id).Must().SequenceEqual([FailedTommand.Id]);
      [PCT] public void even_one_tick_later_excludes_the_mark() => _afterMarkTime.FailedTessages.Must().BeEmpty();
   }

   public class when_the_host_is_rebuilt_before_it_starts : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      [PCT] public async Task the_typed_first_page_finds_the_persisted_tommand()
      {
         BuildHost();
         var page = await ReceiversAdministration.Navigator.GetAsync(EndpointAdministration.FailedTessagesOf<NumberedExactlyOnceTommand>());
         page.FailedTessages.Select(it => it.Tessage.Number).Must().SequenceEqual([1]);
      }
   }

   public class when_the_host_is_started_again : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      AggregateException? _restartedHostDisposalException;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartHostAsync();
         //The mark, republished after the Receiver's start.
         await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(3, timeout: HandlingTimeout);
         _restartedHostDisposalException = await DisposeHostAsync();
      }

      ITessageMarkedFailed RepublishedMark => ObservedAdministrationTevents.OfType<ITessageMarkedFailed>().Last();

      [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_the_mark_again() =>
         ObservedAdministrationTeventKinds.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed), nameof(ITessageMarkedFailed)]);
      [PCT] public void the_republished_mark_is_reported_by_the_receiver() => RepublishedMark.Endpoint.Must().Be(ReceiversId);
      [PCT] public void the_republished_mark_is_of_the_first_tommand() => RepublishedMark.TessageId.Must().Be(GetTommandId(1));
      [PCT] public void the_republished_mark_reports_that_the_sender_sent_the_tommand() => RepublishedMark.Sender.Must().Be(SendersId);
      [PCT] public void the_republished_mark_reports_the_time_the_receiver_listed_the_tommand_marked_failed_at() => RepublishedMark.MarkedFailedAt.Must().Be(FailedTommand.MarkedFailedAt);
      [PCT] public void the_republished_mark_reports_the_failed_handling_attempts_the_receiver_listed() => RepublishedMark.FailedHandlingAttempts.Must().Be(FailedTommand.FailedHandlingAttempts);
      [PCT] public void the_republished_mark_reports_the_last_failure_the_receiver_listed() => RepublishedMark.LastFailure.ToString().Must().Be(FailedTommand.LastFailure.ToString());
      [PCT] public void the_receivers_observer_of_marks_of_exactly_once_tommands_observes_the_republished_mark_with_the_first_tommand() =>
         ObservedTommandFailureMarks.Select(it => it.Tessage.Id).Must().SequenceEqual([GetTommandId(1), GetTommandId(1)]);
      [PCT] public void disposing_the_restarted_host_reports_no_failure() => _restartedHostDisposalException.Must().BeNull();
   }

   public class when_the_receivers_observer_of_every_administration_tevent_throws_at_the_first : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      public when_the_receivers_observer_of_every_administration_tevent_throws_at_the_first() => FailFirstAdministrationObservation = true;

      [PCT] public void disposing_the_host_reports_the_observers_failure() =>
         (HostDisposalException?.Flatten().InnerExceptions.OfType<IntentionalAdministrationObserverFailureException>().Count() ?? 0).Must().Be(1);
      [PCT] public void the_observer_goes_on_to_observe_the_mark() => ObservedAdministrationTevents[^1].Must().BeAssignableTo<ITessageMarkedFailed>();
   }

   public class when_it_is_retried_and_retried_again_while_its_retry_is_being_handled : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      protected override async Task ActAfterFailureAsync()
      {
         await base.ActAfterFailureAsync();
         HandlingAttemptsGate.Close();
         await RetryFailedTommandAsync();
         await HandlingAttemptsGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);
         await RetryFailedTommandAsync();
         HandlingAttemptsGate.Open();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
      }

      [PCT] public void the_receiver_handles_it_once() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_handling_attempt() => GetTommandHandlingAttempts(1).Count.Must().Be(2);
   }
}
