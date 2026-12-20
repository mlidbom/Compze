using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by key, and runs at-least-once tommands, as<br/>
/// <see cref="PartitionedHandlingOrderFixture"/> describes it: the order of a key's tommands while they fail and wait to be tried<br/>
/// again, and across the endpoint's restarts.</summary>
public abstract class Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands : PartitionedHandlingOrderFixture
{
   public class when_a_tommand_with_a_key_waits_to_be_tried_again : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      Exception _timeout = null!;

      protected override async Task InitializeAsyncInternal()
      {
         FailTheFirstTriesOf(1, howMany: 1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"));
         await AwaitARecordedFailedTryAsync();
         _timeout = (await InvokingAsync(() => Host.AwaitNoTessagesInFlightAsync(TimeSpan.FromMilliseconds(100))).Must().ThrowAsync<Exception>()).Which;
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void it_keeps_its_place_so_the_wait_for_rest_times_out() => _timeout.Message.Must().Contain("timed out");
   }

   public class when_a_tommand_with_no_key_waits_to_be_tried_again : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      int _triesAtRest;

      protected override async Task InitializeAsyncInternal()
      {
         FailTheFirstTriesOf(1, howMany: 1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, key: null));
         await Host.AwaitNoTessagesInFlightAsync();
         _triesAtRest = TriesOf(1);
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_endpoint_comes_to_rest_after_the_first_try_before_the_second_is_due() => _triesAtRest.Must().Be(1);
   }

   public class when_a_tommands_first_try_fails_and_a_tommand_of_its_key_and_one_of_another_key_are_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheFirstWaitedToBeTriedAgain = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"));
         await AwaitAFailedTryAsync();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(2, "A"), new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be tried again: the handler runs one try at a time.
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWaitedToBeTriedAgain = HandledNumbers;
         LetTheTriesOfSucceed(1);
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_tried_again() =>
         _handledWhileTheFirstWaitedToBeTriedAgain.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_is_tried_twice() => TriesOf(1).Must().Be(2);
   }

   public class when_a_step_with_no_key_is_held_and_a_tommand_with_no_key_is_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheStepWasHeld = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, key: null), new KeyedOutsideStep(2, key: null));
         await AwaitAHeldHandlerWaitingAsync();
         await AwaitHandledCountAsync(1);
         _handledWhileTheStepWasHeld = HandledNumbers;
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_partitioner_is_asked_about_the_step_and_the_tommand() =>
         TypesThePartitionerWasAskedAbout.Must().SequenceEqual([typeof(KeyedStep), typeof(KeyedOutsideStep)]);

      [PCT] public void the_tommand_is_handled_while_the_steps_handler_is_held() => _handledWhileTheStepWasHeld.Must().SequenceEqual([2]);
   }

   public class when_a_tommands_try_runs_with_a_step_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledByTheStoppedEndpoint = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedStep(2, "A"));
         await AwaitAHeldHandlerWaitingAsync();
         StopHoldingTheHandlerOf(1);
         //The stop cancels the tommand's try as it begins, and handles what it can before it ends.
         await StopTheEndpointAsync();
         _handledByTheStoppedEndpoint = HandledNumbers;
         await StartTheEndpointAgainAsync();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_step_is_not_handled_as_the_endpoint_stops() => _handledByTheStoppedEndpoint.Must().BeEmpty();

      [PCT] public void the_tommand_is_tried_again_after_the_start_told_of_its_try_without_outcome() =>
         PreviousTriesWithoutOutcomeOf(1).Must().SequenceEqual([null, 1]);

      [PCT] public void the_step_is_handled_after_the_tommand() => HandledNumbers.Must().SequenceEqual([1, 2]);
   }

   public class when_a_tommands_first_try_fails_with_a_tommand_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheFirstWaitedToBeTriedAgain = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedOutsideStep(2, "A"));
         await AwaitARecordedFailedTryAsync();
         await StopTheEndpointAsync();
         await StartTheEndpointAgainAsync();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be tried again: the handler runs one try at a time.
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWaitedToBeTriedAgain = HandledNumbers;
         LetTheTriesOfSucceed(1);
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void after_the_start_only_the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_tried_again() =>
         _handledWhileTheFirstWaitedToBeTriedAgain.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_is_tried_twice() => TriesOf(1).Must().Be(2);
   }
}
