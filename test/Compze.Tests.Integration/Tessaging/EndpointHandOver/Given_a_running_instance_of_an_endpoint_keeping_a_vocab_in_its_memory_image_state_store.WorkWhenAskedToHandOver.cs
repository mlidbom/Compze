using Compze.Must;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

public abstract partial class Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store
{
   public partial class that_hands_over_between_processes
   {
      ///<summary>The first's work when asked to hand over records whether the first runs, changes the vocab's meaning to "to eat" in a unit of<br/>
      /// work, sends itself an append of the number 7, waits until its inbox tries to handle it, and then waits at a gate, which is held<br/>
      /// closed for half a second once the work reaches it. Another instance that hands over then starts.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_changes_the_meaning_sends_itself_an_append_and_is_held : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         readonly IThreadGate _theFirstsWork = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "the first's work when asked to hand over");
         bool _theFirstRanAsItsWorkBegan;
         TaskStatus _theFirstsStoppedWhileItsWorkIsHeld;
         TaskStatus _theSecondsStartWhileTheFirstsWorkIsHeld;

         public when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_changes_the_meaning_sends_itself_an_append_and_is_held()
         {
            _theSecond = AnotherInstance(WaitTimeout.Seconds(30));
            TheFirst.WorkWhenAskedToHandOver = async cancellationToken =>
            {
               _theFirstRanAsItsWorkBegan = TheFirst.Endpoint.IsRunning;
               TheFirst.ChangeTheMeaning(VocabId, "to eat", whilePreparingTheCommit: () => {});
               await TheFirst.SendItselfAnAppendOfEachAsync([7]);
               await TheFirst.TriesToAppend.AwaitPassedThroughCountEqualToAsync(1);
               await _theFirstsWork.AwaitPassThroughAsync(cancellationToken);
            };
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _theSecond.Endpoint.StartAsync();
               await _theFirstsWork.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _theFirstsStoppedWhileItsWorkIsHeld = TheFirst.Endpoint.Stopped.Status;
               _theSecondsStartWhileTheFirstsWorkIsHeld = starting.Status;
            }
            finally
            {
               _theFirstsWork.Open();
               await starting;
            }
         }

         [PCT] public void the_first_runs_as_its_work_when_asked_to_hand_over_begins() => _theFirstRanAsItsWorkBegan.Must().BeTrue();

         [PCT] public void the_first_has_not_stopped_while_its_work_when_asked_to_hand_over_is_held() =>
            _theFirstsStoppedWhileItsWorkIsHeld.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_work_when_asked_to_hand_over_is_held() =>
            _theSecondsStartWhileTheFirstsWorkIsHeld.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_firsts_work_changed_with_the_number_it_sent_itself_appended() =>
            _theSecond.MeaningReadWhenClaimed.Must().Be("to eat7");

         [PCT] public async Task the_firsts_stop_completes_without_failure() => await TheFirst.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_second_runs() => _theSecond.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first's work when asked to hand over throws, and a component of the first's container is slow to dispose: as the first<br/>
      /// hands itself over, its container's disposal is held while the first's clock is advanced six seconds, longer than the five-second final<br/>
      /// join that a forced stop gives it.<br/>
      /// Another instance that hands over, waiting a minute, then starts.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_throws_while_a_component_of_its_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         const string WhatTheWorkThrowsSays = "The work when asked to hand over failed, as the specification makes it.";
         readonly VocabKeeperInstance _theSecond;
         IReadOnlyList<string> _whatTheFirstsStoppedFaultedWith = [];
         IReadOnlyList<string> _whatItsOneFailureHolds = [];

         public when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_throws_while_a_component_of_its_container_is_slow_to_dispose()
         {
            _theSecond = AnotherInstance(WaitTimeout.Seconds(60));
            TheFirst.WorkWhenAskedToHandOver = _ => throw new InvalidOperationException(WhatTheWorkThrowsSays);
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheFirst.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _theSecond.Endpoint.StartAsync();
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               TheFirst.Clock.Advance(TimeSpan.FromSeconds(6));
               await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a failure that a timer the advance ended raises to show.
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
               await starting;
            }

            await TheFirst.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(10));
            var failures = TheFirst.Endpoint.Stopped.Exception?.InnerExceptions ?? [];
            _whatTheFirstsStoppedFaultedWith = [..failures.Select(it => it.Message)];
            _whatItsOneFailureHolds = failures is [AggregateException theOne] ? [..theOne.InnerExceptions.Select(it => it.Message)] : [];
         }

         [PCT] public void the_second_runs() => _theSecond.Endpoint.IsRunning.Must().BeTrue();

         [PCT] public void the_firsts_Stopped_faults_with_one_failure() => _whatTheFirstsStoppedFaultedWith.Must().HaveCount(1);

         [PCT] public void that_failure_holds_only_what_the_work_threw() => _whatItsOneFailureHolds.Must().Satisfy(it => it is [WhatTheWorkThrowsSays]);

         [PCT] public void that_failure_says_the_endpoint_handed_itself_over_all_the_same() =>
            _whatTheFirstsStoppedFaultedWith.Must().Satisfy(it => it.Single().Contains("The endpoint handed itself over all the same", StringComparison.Ordinal));
      }

      ///<summary>The first's work when asked to hand over waits until its cancellation token is cancelled, then ends without throwing. Another<br/>
      /// instance that hands over, waiting two seconds, starts, and once the first's work runs, its clock is advanced past those two seconds.<br/>
      /// Once the first has stopped, a third instance that hands over starts.</summary>
      public class when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_work_when_asked_to_hand_over_waits_for_its_token_to_be_cancelled : that_hands_over_between_processes
      {
         static readonly TimeSpan TheSecondsWait = TimeSpan.FromSeconds(2);

         readonly VocabKeeperInstance _theSecond;
         readonly VocabKeeperInstance _theThird;
         readonly TaskCompletionSource _theFirstsWorkRuns = new(TaskCreationOptions.RunContinuationsAsynchronously);
         DateTimeOffset _theSecondsStartBegan;
         TimeSpan? _theWorksTokenCancelledAfter;
         EndpointAlreadyRunningInAnotherProcessException _theSecondsRefusal = null!;

         public when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_work_when_asked_to_hand_over_waits_for_its_token_to_be_cancelled()
         {
            _theSecond = AnotherInstance(new WaitTimeout(TheSecondsWait));
            _theThird = AnotherInstance(WaitTimeout.Seconds(30));
            TheFirst.WorkWhenAskedToHandOver = async cancellationToken =>
            {
               _theFirstsWorkRuns.SetResult();
               await UntilCancelledAsync(cancellationToken);
               _theWorksTokenCancelledAfter = _theSecond.Clock.GetUtcNow() - _theSecondsStartBegan;
            };
         }

         ///<summary>The two seconds are measured on the second's clock, which times its wait, and not on a stopwatch: a clock that follows real<br/>
         /// time a tick at a time ends a wait up to a tick short of a stopwatch's time.</summary>
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _theSecondsStartBegan = _theSecond.Clock.GetUtcNow();
            var theSecondsStart = InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await _theFirstsWorkRuns.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await _theSecond.Clock.AdvanceUntilCompletedAsync(theSecondsStart, TheSecondsWait);
            _theSecondsRefusal = (await theSecondsStart).Which;
            await TheFirst.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(10));
            await _theThird.Endpoint.StartAsync();
         }

         [PCT] public void the_seconds_start_fails_saying_the_first_did_not_answer_its_ask() =>
            _theSecondsRefusal.Message.Must().Contain("is still running in another process, which didn't respond to this process's request to hand the endpoint over");

         [PCT] public void the_firsts_works_token_is_cancelled_no_sooner_than_the_two_seconds_the_second_asks() =>
            _theWorksTokenCancelledAfter.Must().Satisfy(it => it >= TimeSpan.FromSeconds(2));

         [PCT] public async Task the_firsts_stop_completes_without_failure_since_the_work_ended_without_throwing() => await TheFirst.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_third_runs() => _theThird.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first's work when asked to hand over waits until its cancellation token is cancelled, then ends without throwing. Another<br/>
      /// instance that hands over starts, and once the first's work runs, the first is stopped; a second later, the stop's token is cancelled,<br/>
      /// which forces the stop. Once the stop has ended, the first is disposed.</summary>
      public class when_the_first_is_stopped_while_its_work_when_asked_to_hand_over_runs_and_the_stops_token_is_cancelled_a_second_later : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         readonly TaskCompletionSource _theFirstsWorkRuns = new(TaskCreationOptions.RunContinuationsAsynchronously);
         readonly TaskCompletionSource _theFirstsWorksTokenIsCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
         TaskStatus _theStopASecondAfterItBegan;
         bool _theWorksTokenWasCancelledASecondAfterTheStopBegan;

         public when_the_first_is_stopped_while_its_work_when_asked_to_hand_over_runs_and_the_stops_token_is_cancelled_a_second_later()
         {
            _theSecond = AnotherInstance(WaitTimeout.Seconds(30));
            TheFirst.WorkWhenAskedToHandOver = async cancellationToken =>
            {
               _theFirstsWorkRuns.SetResult();
               await UntilCancelledAsync(cancellationToken);
               _theFirstsWorksTokenIsCancelled.SetResult();
            };
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var starting = _theSecond.Endpoint.StartAsync();
            await _theFirstsWorkRuns.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var theStopsToken = new CancellationTokenSource();
            var stopping = TheFirst.Endpoint.StopAsync(theStopsToken.Token);
            await Task.Delay(TimeSpan.FromSeconds(1));
            _theStopASecondAfterItBegan = stopping.Status;
            _theWorksTokenWasCancelledASecondAfterTheStopBegan = _theFirstsWorksTokenIsCancelled.Task.IsCompleted;
            await theStopsToken.CancelAsync();
            await stopping.WaitAsync(TimeSpan.FromSeconds(10));
            await TheFirst.DisposeAsync();
            await starting;
         }

         [PCT] public void the_stop_has_not_ended_a_second_after_it_began_as_it_waits_for_the_work() => _theStopASecondAfterItBegan.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_stop_does_not_cancel_the_works_token_before_it_is_forced() => _theWorksTokenWasCancelledASecondAfterTheStopBegan.Must().BeFalse();

         [PCT] public void forcing_the_stop_cancels_the_works_token() => _theFirstsWorksTokenIsCancelled.Task.IsCompleted.Must().BeTrue();

         [PCT] public void the_second_runs_once_the_first_is_disposed() => _theSecond.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Completes once <paramref name="cancellationToken"/> is cancelled, as work does that runs until it is told to end.</summary>
      static async Task UntilCancelledAsync(CancellationToken cancellationToken)
      {
         try
         {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
         }
         catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {}
      }
   }
}
