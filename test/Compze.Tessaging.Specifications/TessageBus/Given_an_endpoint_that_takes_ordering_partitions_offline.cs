using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by key, as <see cref="PartitionedHandlingOrderFixture"/><br/>
/// describes it, whose application takes partitions offline and brings them back online.</summary>
///<remarks>A step with no key keeps its place in the endpoint's order, behind every tessage ahead of it that keeps its place: so<br/>
/// it is handled once a tessage of an offline partition ahead of it is kept out of the line, and not before.</remarks>
public abstract class Given_an_endpoint_that_takes_ordering_partitions_offline : PartitionedHandlingOrderFixture
{
   public class when_a_partition_is_offline_and_steps_of_it_of_another_partition_and_with_no_key_are_sent
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];
      int _triesOfItsStepsWhileItWasOffline;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         TakeOffline("A");
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, key: null), new KeyedStep(3, "A"), new KeyedStep(4, "B"));
         await AwaitHandledCountAsync(2);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         _triesOfItsStepsWhileItWasOffline = TriesOf(1) + TriesOf(3);
         BringOnline("A");
         await AwaitHandledCountAsync(4);
      }

      [PCT] public void the_steps_with_no_key_and_of_the_other_partition_are_handled_while_it_is_offline() =>
         _handledWhileThePartitionWasOffline.Must().SequenceEqual([2, 4]);

      [PCT] public void its_steps_are_not_tried_while_it_is_offline() => _triesOfItsStepsWhileItWasOffline.Must().Be(0);

      [PCT] public void once_it_is_back_online_its_steps_are_handled_after_them_in_the_order_they_were_sent() =>
         HandledNumbers.Must().SequenceEqual([2, 4, 1, 3]);
   }

   public class when_a_partitions_step_is_tried_with_steps_of_it_behind_it_as_it_goes_offline_and_more_are_sent
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, "A"), new KeyedStep(3, "A"));
         await AwaitAHeldHandlerWaitingAsync();
         TakeOffline("A");
         await SendInOneUnitOfWorkAsync(new KeyedStep(4, "A"), new KeyedStep(5, key: null));
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(2);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         BringOnline("A");
         await AwaitHandledCountAsync(5);
      }

      [PCT] public void the_step_tried_as_it_went_offline_is_handled_and_then_the_step_with_no_key() =>
         _handledWhileThePartitionWasOffline.Must().SequenceEqual([1, 5]);

      [PCT] public void once_it_is_back_online_its_steps_kept_and_sent_while_it_was_offline_are_handled_in_the_order_they_were_sent() =>
         HandledNumbers.Must().SequenceEqual([1, 5, 2, 3, 4]);
   }

   public class when_a_partitions_step_is_tried_as_it_goes_offline_and_the_try_fails
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];
      int _triesWhileThePartitionWasOffline;

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         FailTheFirstTriesOf(1, howMany: 2);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, key: null));
         await AwaitAHeldHandlerWaitingAsync();
         TakeOffline("A");
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(1);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         _triesWhileThePartitionWasOffline = TriesOf(1);
         //Longer than the endpoint's retry policy tries a step for: the time a step is kept doesn't count.
         MoveTheClockOn(TimeSpan.FromMinutes(10));
         BringOnline("A");
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_step_is_kept_and_the_step_with_no_key_behind_it_is_handled() => _handledWhileThePartitionWasOffline.Must().SequenceEqual([2]);

      [PCT] public void the_step_is_not_tried_again_while_its_partition_is_offline() => _triesWhileThePartitionWasOffline.Must().Be(1);

      [PCT] public void once_its_partition_is_back_online_it_is_tried_until_it_is_handled_the_time_it_was_kept_not_counted_toward_giving_up() =>
         HandledNumbers.Must().SequenceEqual([2, 1]);

      [PCT] public void it_is_tried_three_times() => TriesOf(1).Must().Be(3);
   }

   public class when_a_partitions_step_has_failed_three_tries_as_the_partition_goes_offline
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];
      int _triesWhileThePartitionWasOffline;

      protected override async Task InitializeAsyncInternal()
      {
         //The inbox tries a step three times at once, and then waits a second, which the endpoint's clock never passes here. The
         //partition goes offline as the third try's failure is recorded, or as the step waits.
         FailTheFirstTriesOf(1, howMany: 3);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, key: null));
         await AwaitFailedTriesAsync(3);
         TakeOffline("A");
         await AwaitHandledCountAsync(1);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         _triesWhileThePartitionWasOffline = TriesOf(1);
         BringOnline("A");
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void it_is_kept_and_the_step_with_no_key_behind_it_is_handled() => _handledWhileThePartitionWasOffline.Must().SequenceEqual([2]);

      [PCT] public void it_is_not_tried_again_while_its_partition_is_offline() => _triesWhileThePartitionWasOffline.Must().Be(3);

      [PCT] public void once_its_partition_is_back_online_it_is_handled_with_no_further_wait() => HandledNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_partitions_tommand_waits_to_be_tried_again_as_the_partition_goes_offline
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];
      int _triesWhileThePartitionWasOffline;

      protected override async Task InitializeAsyncInternal()
      {
         FailTheFirstTriesOf(1, howMany: 1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedOutsideStep(2, "B"), new KeyedStep(3, key: null));
         //Handled once the first waits to be tried again: the handler runs one try at a time.
         await AwaitHandledCountAsync(1);
         TakeOffline("A");
         await AwaitHandledCountAsync(2);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         _triesWhileThePartitionWasOffline = TriesOf(1);
         BringOnline("A");
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void its_wait_ends_and_the_step_with_no_key_behind_it_is_handled() => _handledWhileThePartitionWasOffline.Must().SequenceEqual([2, 3]);

      [PCT] public void it_is_not_tried_again_while_its_partition_is_offline() => _triesWhileThePartitionWasOffline.Must().Be(1);

      [PCT] public void once_its_partition_is_back_online_it_is_handled() => HandledNumbers.Must().SequenceEqual([2, 3, 1]);
   }

   public class when_the_endpoint_restarts_with_a_partitions_step_kept_and_takes_the_partition_offline_as_it_is_claimed
      : Given_an_endpoint_that_takes_ordering_partitions_offline
   {
      IReadOnlyList<int> _handledWhileThePartitionWasOffline = [];
      int _triesWhileThePartitionWasOffline;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         TakeOffline("A");
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, key: null));
         await AwaitHandledCountAsync(1);
         //Waits for the endpoint to be at rest: a kept step isn't in flight.
         await DisposeTheHostAsync();
         await StartTheEndpointAgainAsync();
         await SendInOneUnitOfWorkAsync(new KeyedStep(3, key: null));
         await AwaitHandledCountAsync(2);
         _handledWhileThePartitionWasOffline = HandledNumbers;
         _triesWhileThePartitionWasOffline = TriesOf(1);
         BringOnline("A");
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void after_the_start_the_step_is_kept_and_the_step_with_no_key_sent_after_it_is_handled() =>
         _handledWhileThePartitionWasOffline.Must().SequenceEqual([2, 3]);

      [PCT] public void it_is_not_tried_while_its_partition_is_offline() => _triesWhileThePartitionWasOffline.Must().Be(0);

      [PCT] public void once_its_partition_is_back_online_it_is_handled() => HandledNumbers.Must().SequenceEqual([2, 3, 1]);
   }
}
