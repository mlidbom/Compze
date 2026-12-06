using System.Diagnostics;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An exactly-once endpoint handles its exactly-once tessages one at a time, in the order they arrived. A tessage whose<br/>
/// handling fails is tried again, with a growing delay, for as long as the endpoint's <see cref="RetryPolicy"/> allow, and<br/>
/// holds the tessages behind it until it is handled or marked failed.</summary>
public abstract class Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails : ExactlyOnceSenderAndReceiverSpecification
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly bool _theFirstTommandIsHandled;
   readonly int _tommandsTheReceiverHandles;
   AggregateException? _hostDisposalException;
   string? _messageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith;

   ///<summary>When the first tommand was sent: before its handling began, and so before the endpoint began counting how long
   /// its handling has failed.</summary>
   long _firstTommandSentAt;

   protected Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails(RetryPolicy? receiversRetryPolicy, int triesThatFail, bool theFirstTommandIsHandled) : base(receiversRetryPolicy)
   {
      TriesOfTheFirstTommandThatFail = triesThatFail;
      _theFirstTommandIsHandled = theFirstTommandIsHandled;
      _tommandsTheReceiverHandles = theFirstTommandIsHandled ? 2 : 1;
   }

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      _firstTommandSentAt = Stopwatch.GetTimestamp();
      await SendAsync(1);
      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(_tommandsTheReceiverHandles, timeout: HandlingTimeout);
      if(!_theFirstTommandIsHandled) _messageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith = await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync();
      _hostDisposalException = await DisposeHostAsync();
   }

   protected AggregateException? HostDisposalException => _hostDisposalException;

   ///<summary>The message of the failure the Receiver marked the first tommand failed with, once its retry policy gave up on it:<br/>
   /// null when the first tommand is handled.</summary>
   protected string? MessageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith => _messageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith;

   protected TimeSpan FromTheFirstTommandsSendUntilTheSecondWasHandled => Stopwatch.GetElapsedTime(_firstTommandSentAt, HandlingOf(2).HandledAt);

   public class that_fails_its_first_three_tries_with_the_default_retry_policy()
      : Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails(receiversRetryPolicy: null, triesThatFail: 3, theFirstTommandIsHandled: true)
   {
      [PCT] public void the_first_tommand_is_handled_on_its_fourth_try() => TriesOf(1).Count.Must().Be(4);
      [PCT] public void the_second_tommand_is_handled_after_the_first() => HandledTommandNumbers.Must().SequenceEqual([1, 2]);
      [PCT] public void disposing_the_host_reports_nothing() => HostDisposalException.Must().BeNull();
   }

   public class that_fails_its_first_four_tries_with_a_retry_policy_that_retries_forever()
      : Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails(RetryPolicy.RetryForever, triesThatFail: 4, theFirstTommandIsHandled: true)
   {
      [PCT] public void the_first_tommand_is_handled_on_its_fifth_try() => TriesOf(1).Count.Must().Be(5);
      [PCT] public void the_second_tommand_is_handled_after_the_first() => HandledTommandNumbers.Must().SequenceEqual([1, 2]);
   }

   public class that_keeps_failing_with_a_retry_policy_that_gives_up_after_a_second()
      : Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails(RetryPolicy.GiveUpAfter(TimeSpan.FromSeconds(1)), triesThatFail: int.MaxValue, theFirstTommandIsHandled: false)
   {
      [PCT] public void only_the_second_tommand_is_handled() => HandledTommandNumbers.Must().SequenceEqual([2]);

      //Measured from the first tommand's send, which comes before the endpoint begins counting its handling's failing time. The
      //first try's own start comes later, after the try has claimed the tommand in the database, which took over 50 milliseconds
      //on MySql in CI. The margin is for the last try, which is decided, not measured, and may end a little early by the stopwatch.
      [PCT] public void the_second_tommand_waits_until_the_first_tommands_handling_has_failed_for_a_second() =>
         FromTheFirstTommandsSendUntilTheSecondWasHandled.Must().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(950));

      [PCT] public void the_first_tommand_is_tried_three_times_at_once_and_once_more_as_its_handling_has_failed_for_a_second() =>
         TriesOf(1).Count.Must().Be(4);

      [PCT] public void the_receiver_marks_the_first_tommand_failed_with_the_failure_of_its_fourth_try() =>
         MessageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith.Must().Be("Intentional failure of try 4 of tommand 1");

      [PCT] public void disposing_the_host_reports_nothing() => HostDisposalException.Must().BeNull();
   }

   public class that_keeps_failing_with_a_retry_policy_that_gives_up_at_once()
      : Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails(RetryPolicy.GiveUpAfter(TimeSpan.Zero), triesThatFail: int.MaxValue, theFirstTommandIsHandled: false)
   {
      [PCT] public void the_first_tommand_is_tried_once() => TriesOf(1).Count.Must().Be(1);
      [PCT] public void only_the_second_tommand_is_handled() => HandledTommandNumbers.Must().SequenceEqual([2]);
      [PCT] public void the_receiver_marks_the_first_tommand_failed_with_the_failure_of_its_first_try() =>
         MessageOfTheFailureTheReceiverMarkedTheFirstTommandFailedWith.Must().Be("Intentional failure of try 1 of tommand 1");
      [PCT] public void disposing_the_host_reports_nothing() => HostDisposalException.Must().BeNull();
   }
}
