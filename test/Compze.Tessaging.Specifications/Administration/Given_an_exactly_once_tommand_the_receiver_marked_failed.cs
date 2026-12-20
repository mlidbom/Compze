using Compze.Contracts;
using Compze.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

///<summary>The Receiver's retry policy gives up at once, so the first failed try of the first tommand's handling marks it failed:<br/>
/// the only try of it that fails. The Receiver then handles the second tommand. Each specification acts while the host runs,<br/>
/// and then the host is disposed once its endpoints are at rest, before anything is asserted.</summary>
public class Given_an_exactly_once_tommand_the_receiver_marked_failed : ExactlyOnceSenderAndReceiverSpecification
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   FailedTessagesPage _receiversFailedTessages = null!;
   FailedTessagesPage _sendersFailedTessages = null!;
   AggregateException? _hostDisposalException;
   string _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith = null!;
   DateTime _sentUtc;
   DateTime _listedUtc;

   public Given_an_exactly_once_tommand_the_receiver_marked_failed() : base(RetryPolicy.GiveUpAfter(TimeSpan.Zero)) => TriesOfTheFirstTommandThatFail = 1;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      _sentUtc = DateTime.UtcNow;
      await SendAsync(1);
      await SendAsync(2);
      //The first tommand keeps its place in the order, so the second is handled once the first is marked failed.
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      _receiversFailedTessages = await FailedTessagesOfAsync(ReceiversAdministration);
      _listedUtc = DateTime.UtcNow;
      _sendersFailedTessages = await FailedTessagesOfAsync(SendersAdministration);
      _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith = await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync();

      await ActWhileTheHostRunsAsync();
      _hostDisposalException = await DisposeHostAsync();
   }

   ///<summary>What a specification does once the Receiver has marked the first tommand failed, while the host runs.</summary>
   protected virtual Task ActWhileTheHostRunsAsync() => Task.CompletedTask;

   protected FailedTessage TheFailedTommand => _receiversFailedTessages.FailedTessages.Single();

   protected AggregateException? HostDisposalException => _hostDisposalException;

   ITessageHandlingAttemptFailed TheFailedTryTheReceiverObserved => AdministrationTeventsTheReceiverObserved.OfType<ITessageHandlingAttemptFailed>().Single();
   ITessageMarkedFailed TheMarkTheReceiverObserved => AdministrationTeventsTheReceiverObserved.OfType<ITessageMarkedFailed>().Single();

   protected async Task RetryTheFailedTommandAsync() => await ReceiversAdministration.ThisEndpoint.PostAsync(TheFailedTommand.Retry._assert().NotNull());

   [PCT] public void the_receiver_lists_one_failed_tessage() => _receiversFailedTessages.FailedTessages.Must().HaveCount(1);
   [PCT] public void on_its_last_page() => _receiversFailedTessages.Next.Must().BeNull();
   [PCT] public void the_failed_tessage_is_the_first_tommand() => TheFailedTommand.Id.Must().Be(IdOfTheTommand(1));
   [PCT] public void the_failed_tessage_was_marked_failed_after_it_was_sent_and_before_it_was_listed() =>
      TheFailedTommand.MarkedFailedAt.Must().Satisfy(it => _sentUtc <= it && it <= _listedUtc);
   [PCT] public void the_failed_tessage_is_of_the_tommands_type() => TheFailedTommand.TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void the_failed_tessage_was_sent_by_the_sender() => TheFailedTommand.Sender.Must().Be(SendersId);
   [PCT] public void one_try_of_the_failed_tessage_failed() => TheFailedTommand.FailedHandlingAttempts.Must().Be(1);
   [PCT] public void the_failed_tessages_last_failure_is_of_the_type_of_the_exception_its_handler_threw() => TheFailedTommand.LastFailure.ExceptionType.Must().Be(typeof(IntentionalHandlerFailureException).GetFullNameCompilable());
   [PCT] public void the_failed_tessages_last_failure_has_the_message_of_the_exception_its_handler_threw() => TheFailedTommand.LastFailure.Message.Must().Be("Intentional failure of try 1 of tommand 1");
   [PCT] public void the_sender_lists_no_failed_tessage() => _sendersFailedTessages.FailedTessages.Must().BeEmpty();
   [PCT] public void the_receiver_marks_the_tommand_failed_with_the_failure_of_its_first_try() =>
      _messageOfTheFailureTheReceiverMarkedTheTommandFailedWith.Must().Be("Intentional failure of try 1 of tommand 1");
   [PCT] public void disposing_the_host_reports_no_failure() => _hostDisposalException.Must().BeNull();

   [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_a_failed_try_and_then_a_mark() =>
      KindsOfTheAdministrationTeventsTheReceiverObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed)]);
   [PCT] public void the_failed_try_is_told_by_the_receiver() => TheFailedTryTheReceiverObserved.Endpoint.Must().Be(ReceiversId);
   [PCT] public void the_failed_try_is_of_the_first_tommand() => TheFailedTryTheReceiverObserved.TessageId.Must().Be(IdOfTheTommand(1));
   [PCT] public void the_failed_try_tells_that_the_sender_sent_the_tommand() => TheFailedTryTheReceiverObserved.Sender.Must().Be(SendersId);
   [PCT] public void the_failed_try_tells_the_tommands_type() => TheFailedTryTheReceiverObserved.TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void the_failed_try_is_the_first_failed_try_of_the_tommand() => TheFailedTryTheReceiverObserved.FailedHandlingAttempts.Must().Be(1);
   [PCT] public void the_failed_try_tells_the_type_of_the_exception_its_handler_threw() => TheFailedTryTheReceiverObserved.Failure.ExceptionType.Must().Be(typeof(IntentionalHandlerFailureException).GetFullNameCompilable());
   [PCT] public void the_failed_try_tells_the_message_of_the_exception_its_handler_threw() => TheFailedTryTheReceiverObserved.Failure.Message.Must().Be("Intentional failure of try 1 of tommand 1");
   [PCT] public void the_mark_is_told_by_the_receiver() => TheMarkTheReceiverObserved.Endpoint.Must().Be(ReceiversId);
   [PCT] public void the_mark_is_of_the_first_tommand() => TheMarkTheReceiverObserved.TessageId.Must().Be(IdOfTheTommand(1));
   [PCT] public void the_mark_tells_the_time_the_receiver_lists_the_tommand_marked_failed_at() => TheMarkTheReceiverObserved.MarkedFailedAt.Must().Be(TheFailedTommand.MarkedFailedAt);
   [PCT] public void the_mark_tells_the_failed_tries_the_receiver_lists() => TheMarkTheReceiverObserved.FailedHandlingAttempts.Must().Be(TheFailedTommand.FailedHandlingAttempts);
   [PCT] public void the_mark_tells_the_last_failure_the_receiver_lists() => TheMarkTheReceiverObserved.LastFailure.ToString().Must().Be(TheFailedTommand.LastFailure.ToString());
   [PCT] public void the_receivers_observer_of_failed_tries_of_numbered_tommands_observes_one_with_the_first_tommand() =>
      FailedTriesOfNumberedTommandsTheReceiverObserved.Single().Tessage.Number.Must().Be(1);
   [PCT] public void the_receivers_observer_of_marks_of_exactly_once_tommands_observes_one_with_the_first_tommand() =>
      MarksOfExactlyOnceTommandsTheReceiverObserved.Single().Tessage.Id.Must().Be(IdOfTheTommand(1));

   public class when_it_is_retried : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      FailedTessagesPage _receiversFailedTessagesAfterTheRetry = null!;

      protected override async Task ActWhileTheHostRunsAsync()
      {
         await base.ActWhileTheHostRunsAsync();
         await RetryTheFailedTommandAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
         _receiversFailedTessagesAfterTheRetry = await FailedTessagesOfAsync(ReceiversAdministration);
      }

      [PCT] public void the_receiver_handles_it_after_the_second_tommand() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_try() => TriesOf(1).Count.Must().Be(2);
      [PCT] public void the_receiver_lists_no_failed_tessage() => _receiversFailedTessagesAfterTheRetry.FailedTessages.Must().BeEmpty();
      [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_no_more() => AdministrationTeventsTheReceiverObserved.Count.Must().Be(2);

      public class and_retried_again_once_it_is_handled : when_it_is_retried
      {
         protected override async Task ActWhileTheHostRunsAsync()
         {
            await base.ActWhileTheHostRunsAsync();
            await RetryTheFailedTommandAsync();
         }

         [PCT] public void the_receiver_handles_it_once() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
         [PCT] public void the_receiver_tries_it_no_more() => TriesOf(1).Count.Must().Be(2);
      }
   }

   public class when_looking_up_one_tessage : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      Option<FailedTessage> _failed = null!, _handled = null!, _afterRetry = null!;
      Option<FailedTessage<IExactlyOnceTommand>> _typed = null!, _typedAfterRetry = null!;
      Option<FailedTessage<IExactlyOnceTevent>> _wrongType = null!;

      protected override async Task ActWhileTheHostRunsAsync()
      {
         var administration = ReceiversAdministration.ThisEndpoint;
         var byId = EndpointAdministration.FailedTessageWithId(TheFailedTommand.Id);
         var typedById = EndpointAdministration.FailedTessageWithId<IExactlyOnceTommand>(TheFailedTommand.Id);
         _failed = await administration.GetAsync(byId);
         _handled = await administration.GetAsync(EndpointAdministration.FailedTessageWithId(IdOfTheTommand(2)));
         _typed = await administration.GetAsync(typedById);
         _wrongType = await administration.GetAsync(EndpointAdministration.FailedTessageWithId<IExactlyOnceTevent>(TheFailedTommand.Id));
         await RetryTheFailedTommandAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
         _afterRetry = await administration.GetAsync(byId);
         _typedAfterRetry = await administration.GetAsync(typedById);
      }

      [PCT] public void the_failed_tessage_is_found_by_id() => ((Option<FailedTessage>.Some)_failed).Value.Id.Must().Be(TheFailedTommand.Id);
      [PCT] public void the_typed_lookup_deserializes_an_assignable_tommand() =>
         ((NumberedExactlyOnceTommand)((Option<FailedTessage<IExactlyOnceTommand>>.Some)_typed).Value.Tessage).Number.Must().Be(1);
      [PCT] public void a_tessage_that_succeeded_has_no_failure() => _handled.Must().BeExactType<Option<FailedTessage>.None>();
      [PCT] public void the_wrong_tessage_type_has_no_match() => _wrongType.Must().BeExactType<Option<FailedTessage<IExactlyOnceTevent>>.None>();
      [PCT] public void a_successful_retry_removes_the_failure() => _afterRetry.Must().BeExactType<Option<FailedTessage>.None>();
      [PCT] public void a_successful_retry_removes_the_typed_failure() => _typedAfterRetry.Must().BeExactType<Option<FailedTessage<IExactlyOnceTommand>>.None>();
   }

   public class when_reading_by_tessage_type : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      [PCT] public void an_assignable_tommand_includes_its_deserialized_body() => ((NumberedExactlyOnceTommand)_matching.FailedTessages.Single().Tessage).Number.Must().Be(1);
      [PCT] public void a_different_tessage_type_has_an_empty_last_page() => _other.FailedTessages.Must().BeEmpty();
      [PCT] public void a_later_lower_bound_excludes_an_assignable_tommand() => _later.FailedTessages.Must().BeEmpty();

      FailedTessagesPage<IExactlyOnceTommand> _matching = null!;
      FailedTessagesPage<IExactlyOnceTevent> _other = null!;
      FailedTessagesPage<IExactlyOnceTommand> _later = null!;

      protected override async Task ActWhileTheHostRunsAsync()
      {
         var administration = ReceiversAdministration.ThisEndpoint;
         var mark = TheFailedTommand.MarkedFailedAt;
         _matching = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>(mark));
         _other = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTevent>());
         _later = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<IExactlyOnceTommand>(mark.AddTicks(1)));
      }
   }

   public class when_reading_from_its_mark_time : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      FailedTessagesPage _atTheMark = null!;
      FailedTessagesPage _afterTheMark = null!;

      protected override async Task ActWhileTheHostRunsAsync()
      {
         var administration = ReceiversAdministration.ThisEndpoint;
         var mark = TheFailedTommand.MarkedFailedAt;
         _atTheMark = await administration.GetAsync(EndpointAdministration.FailedTessagesMarkedSince(mark));
         _afterTheMark = await administration.GetAsync(EndpointAdministration.FailedTessagesMarkedSince(mark.AddTicks(1)));
      }

      [PCT] public void the_mark_time_is_inclusive() => _atTheMark.FailedTessages.Select(it => it.Id).Must().SequenceEqual([TheFailedTommand.Id]);
      [PCT] public void even_one_tick_later_excludes_the_mark() => _afterTheMark.FailedTessages.Must().BeEmpty();
   }

   public class when_the_host_is_rebuilt_before_it_starts : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      [PCT] public async Task the_typed_first_page_finds_the_persisted_tommand()
      {
         BuildHost();
         var page = await ReceiversAdministration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessagesOf<NumberedExactlyOnceTommand>());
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

      ITessageMarkedFailed TheRepublishedMark => AdministrationTeventsTheReceiverObserved.OfType<ITessageMarkedFailed>().Last();

      [PCT] public void the_receivers_observer_of_every_administration_tevent_observes_the_mark_again() =>
         KindsOfTheAdministrationTeventsTheReceiverObserved.Must().SequenceEqual([nameof(ITessageHandlingAttemptFailed), nameof(ITessageMarkedFailed), nameof(ITessageMarkedFailed)]);
      [PCT] public void the_republished_mark_is_told_by_the_receiver() => TheRepublishedMark.Endpoint.Must().Be(ReceiversId);
      [PCT] public void the_republished_mark_is_of_the_first_tommand() => TheRepublishedMark.TessageId.Must().Be(IdOfTheTommand(1));
      [PCT] public void the_republished_mark_tells_that_the_sender_sent_the_tommand() => TheRepublishedMark.Sender.Must().Be(SendersId);
      [PCT] public void the_republished_mark_tells_the_time_the_receiver_listed_the_tommand_marked_failed_at() => TheRepublishedMark.MarkedFailedAt.Must().Be(TheFailedTommand.MarkedFailedAt);
      [PCT] public void the_republished_mark_tells_the_failed_tries_the_receiver_listed() => TheRepublishedMark.FailedHandlingAttempts.Must().Be(TheFailedTommand.FailedHandlingAttempts);
      [PCT] public void the_republished_mark_tells_the_last_failure_the_receiver_listed() => TheRepublishedMark.LastFailure.ToString().Must().Be(TheFailedTommand.LastFailure.ToString());
      [PCT] public void the_receivers_observer_of_marks_of_exactly_once_tommands_observes_the_republished_mark_with_the_first_tommand() =>
         MarksOfExactlyOnceTommandsTheReceiverObserved.Select(it => it.Tessage.Id).Must().SequenceEqual([IdOfTheTommand(1), IdOfTheTommand(1)]);
      [PCT] public void disposing_the_restarted_host_reports_no_failure() => _restartedHostDisposalException.Must().BeNull();
   }

   public class when_the_receivers_observer_of_every_administration_tevent_throws_at_the_first : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      public when_the_receivers_observer_of_every_administration_tevent_throws_at_the_first() => TheReceiversObserverOfAdministrationTeventsThrowsAtItsFirst = true;

      [PCT] public void disposing_the_host_reports_the_observers_failure() =>
         (HostDisposalException?.Flatten().InnerExceptions.OfType<IntentionalAdministrationObserverFailureException>().Count() ?? 0).Must().Be(1);
      [PCT] public void the_observer_goes_on_to_observe_the_mark() => AdministrationTeventsTheReceiverObserved[^1].Must().BeAssignableTo<ITessageMarkedFailed>();
   }

   public class when_it_is_retried_and_retried_again_while_its_retry_is_being_tried : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      protected override async Task ActWhileTheHostRunsAsync()
      {
         await base.ActWhileTheHostRunsAsync();
         TriesGate.Close();
         await RetryTheFailedTommandAsync();
         await TriesGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);
         await RetryTheFailedTommandAsync();
         TriesGate.Open();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
      }

      [PCT] public void the_receiver_handles_it_once() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_try() => TriesOf(1).Count.Must().Be(2);
   }
}
