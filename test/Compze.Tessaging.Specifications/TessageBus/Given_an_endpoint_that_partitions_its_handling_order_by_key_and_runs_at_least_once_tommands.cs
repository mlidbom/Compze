using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by key, and runs at-least-once tommands, as<br/>
/// <see cref="PartitionedHandlingOrderFixture"/> describes it: the order of a key's tommands while they fail and wait for a retry<br/>
/// and across endpoint restarts.</summary>
public abstract class Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands : PartitionedHandlingOrderFixture
{
   public class when_a_tommand_with_a_key_waits_to_be_retried : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      Exception _timeout = null!;

      protected override async Task InitializeAsyncInternal()
      {
         FailInitialHandlingAttempts(1, failureCount: 1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(1, "A"));
         await AwaitRecordedFailedHandlingAttemptAsync();
         _timeout = (await InvokingAsync(() => Host.AwaitNoTessagesInFlightAsync(TimeSpan.FromMilliseconds(100))).Must().ThrowAsync<Exception>()).Which;
         AdvanceClockToTommandRetry();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_ordered_tommand_stays_in_flight_so_the_wait_times_out() => _timeout.Message.Must().Contain("timed out");
   }

   public class when_a_tommand_with_no_key_waits_to_be_retried : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      int _handlingAttemptsAfterDrain;

      protected override async Task InitializeAsyncInternal()
      {
         FailInitialHandlingAttempts(1, failureCount: 1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(1, key: null));
         await Host.AwaitNoTessagesInFlightAsync();
         _handlingAttemptsAfterDrain = GetHandlingAttemptCount(1);
         AdvanceClockToTommandRetry();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_endpoint_has_no_tessages_in_flight_between_the_first_and_second_handling_attempts() => _handlingAttemptsAfterDrain.Must().Be(1);
   }

   public class when_a_tommands_first_handling_attempt_fails_and_a_tommand_of_its_key_and_one_of_another_key_are_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledDuringFirstRetryDelay = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailHandlingAttempts(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(1, "A"));
         await AwaitFailedHandlingAttemptAsync();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(2, "A"), new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be retried: handling attempts run sequentially.
         await AwaitHandledCountAsync(1);
         _handledDuringFirstRetryDelay = HandledNumbers;
         AllowSuccessfulHandling(1);
         AdvanceClockToTommandRetry();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_retried() =>
         _handledDuringFirstRetryDelay.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_has_two_handling_attempts() => GetHandlingAttemptCount(1).Must().Be(2);
   }

   public class when_a_step_with_no_key_is_held_and_a_tommand_with_no_key_is_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileStepBlocked = [];

      protected override async Task InitializeAsyncInternal()
      {
         BlockHandler(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedStep(1, key: null), new KeyedOutsideStep(2, key: null));
         await AwaitBlockedHandlerAsync();
         await AwaitHandledCountAsync(1);
         _handledWhileStepBlocked = HandledNumbers;
         ReleaseBlockedHandlers();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_partitioner_is_called_for_the_step_and_the_tommand() =>
         PartitionerInputTypes.Must().SequenceEqual([typeof(KeyedStep), typeof(KeyedOutsideStep)]);

      [PCT] public void the_tommand_is_handled_while_the_steps_handler_is_held() => _handledWhileStepBlocked.Must().SequenceEqual([2]);
   }

   public class when_a_tommands_handling_attempt_runs_with_a_step_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledBeforeShutdown = [];

      protected override async Task InitializeAsyncInternal()
      {
         BlockHandler(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedStep(2, "A"));
         await AwaitBlockedHandlerAsync();
         UnblockHandler(1);
         //Shutdown cancels the running tommand handling attempt and drains dispatchable work.
         await StopEndpointAsync();
         _handledBeforeShutdown = HandledNumbers;
         await RestartEndpointAsync();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_step_is_not_handled_as_the_endpoint_stops() => _handledBeforeShutdown.Must().BeEmpty();

      [PCT] public void the_tommand_is_retried_after_restart_with_its_previous_attempt_without_outcome() =>
         GetPreviousAttemptsWithoutOutcome(1).Must().SequenceEqual([null, 1]);

      [PCT] public void the_step_is_handled_after_the_tommand() => HandledNumbers.Must().SequenceEqual([1, 2]);
   }

   public class when_a_tommands_first_handling_attempt_fails_with_a_tommand_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledDuringFirstRetryDelay = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailHandlingAttempts(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedOutsideStep(2, "A"));
         await AwaitRecordedFailedHandlingAttemptAsync();
         await StopEndpointAsync();
         await RestartEndpointAsync();
         await SendInUnitOfWorkAsync(new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be retried: handling attempts run sequentially.
         await AwaitHandledCountAsync(1);
         _handledDuringFirstRetryDelay = HandledNumbers;
         AllowSuccessfulHandling(1);
         AdvanceClockToTommandRetry();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void after_the_start_only_the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_retried() =>
         _handledDuringFirstRetryDelay.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_has_two_handling_attempts() => GetHandlingAttemptCount(1).Must().Be(2);
   }
}
