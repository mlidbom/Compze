using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.Typermedia;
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
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, HandlingTimeout);
      _receiversFailedTessages = await FailedTessagesOfAsync(ReceiversAdministration);
      _listedUtc = DateTime.UtcNow;
      _sendersFailedTessages = await FailedTessagesOfAsync(SendersAdministration);

      await ActWhileTheHostRunsAsync();
      _hostDisposalException = await DisposeHostAsync();
   }

   ///<summary>What a specification does once the Receiver has marked the first tommand failed, while the host runs.</summary>
   protected virtual Task ActWhileTheHostRunsAsync() => Task.CompletedTask;

   protected FailedTessage TheFailedTommand => _receiversFailedTessages.FailedTessages.Single();

   protected static async Task<FailedTessagesPage> FailedTessagesOfAsync(ITessagingAdministration administration) =>
      await administration.ThisEndpoint.NavigateAsync(NavigationSpecification.Get(EndpointAdministration.Start).Get(start => start.FailedTessages));

   protected async Task RetryTheFailedTommandAsync() => await ReceiversAdministration.ThisEndpoint.PostAsync(TheFailedTommand.Retry);

   [PCT] public void the_receiver_lists_one_failed_tessage() => _receiversFailedTessages.FailedTessages.Must().HaveCount(1);
   [PCT] public void on_its_last_page() => _receiversFailedTessages.Next.Must().BeNull();
   [PCT] public void the_failed_tessage_is_the_first_tommand() => TheFailedTommand.Id.Must().Be(IdOfTheTommand(1));
   [PCT] public void the_failed_tessage_was_marked_failed_after_it_was_sent_and_before_it_was_listed() =>
      TheFailedTommand.MarkedFailedUtc.Must().Satisfy(it => _sentUtc <= it && it <= _listedUtc);
   [PCT] public void the_failed_tessage_is_of_the_tommands_type() => TheFailedTommand.TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void the_failed_tessage_was_sent_by_the_sender() => TheFailedTommand.Sender.Must().Be(SendersId);
   [PCT] public void one_try_of_the_failed_tessage_failed() => TheFailedTommand.FailedTries.Must().Be(1);
   [PCT] public void the_failed_tessages_last_failure_is_of_the_type_of_the_exception_its_handler_threw() => TheFailedTommand.LastFailure.ExceptionType.Must().Be(typeof(IntentionalHandlerFailureException).GetFullNameCompilable());
   [PCT] public void the_failed_tessages_last_failure_has_the_message_of_the_exception_its_handler_threw() => TheFailedTommand.LastFailure.Message.Must().Be("Intentional failure of try 1 of tommand 1");
   [PCT] public void the_sender_lists_no_failed_tessage() => _sendersFailedTessages.FailedTessages.Must().BeEmpty();
   [PCT] public void disposing_the_host_reports_the_failure_that_marked_the_tommand_failed() => NumbersOfTheTommandsWhoseFailuresAreReportedIn(_hostDisposalException).Must().SequenceEqual([1]);

   public class when_it_is_retried : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      FailedTessagesPage _receiversFailedTessagesAfterTheRetry = null!;

      protected override async Task ActWhileTheHostRunsAsync()
      {
         await base.ActWhileTheHostRunsAsync();
         await RetryTheFailedTommandAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, HandlingTimeout);
         _receiversFailedTessagesAfterTheRetry = await FailedTessagesOfAsync(ReceiversAdministration);
      }

      [PCT] public void the_receiver_handles_it_after_the_second_tommand() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_try() => TriesOf(1).Count.Must().Be(2);
      [PCT] public void the_receiver_lists_no_failed_tessage() => _receiversFailedTessagesAfterTheRetry.FailedTessages.Must().BeEmpty();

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

   public class when_it_is_retried_and_retried_again_while_its_retry_is_being_tried : Given_an_exactly_once_tommand_the_receiver_marked_failed
   {
      protected override async Task ActWhileTheHostRunsAsync()
      {
         await base.ActWhileTheHostRunsAsync();
         TriesGate.Close();
         await RetryTheFailedTommandAsync();
         await TriesGate.AwaitQueueLengthEqualToAsync(1, HandlingTimeout);
         await RetryTheFailedTommandAsync();
         TriesGate.Open();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, HandlingTimeout);
      }

      [PCT] public void the_receiver_handles_it_once() => HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      [PCT] public void on_its_second_try() => TriesOf(1).Count.Must().Be(2);
   }
}
