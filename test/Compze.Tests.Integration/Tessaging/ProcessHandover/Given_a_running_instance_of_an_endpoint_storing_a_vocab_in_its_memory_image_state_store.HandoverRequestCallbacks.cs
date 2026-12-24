using System.Transactions;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.ProcessHandover;

public abstract partial class Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store
{
   public partial class that_hands_over_between_processes
   {
      ///<summary>The first's handover request callback records whether the first runs, changes the vocab's meaning to "to eat" in a unit of<br/>
      /// work, sends itself an append of the number 7, waits until its inbox tries to handle it, and then waits at a gate, which is held<br/>
      /// closed for half a second once the work reaches it. Another instance that hands over then starts.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_changes_the_meaning_sends_itself_an_append_and_is_held : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         readonly IThreadGate _firstHandoverGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "the first's handover request callback");
         bool _firstRunningAtCallbackStart;
         TaskStatus _firstStopStatusDuringCallback;
         TaskStatus _secondStartupStatusDuringCallback;

         public when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_changes_the_meaning_sends_itself_an_append_and_is_held()
         {
            _second = CreateInstance(WaitTimeout.Seconds(30));
            First.HandoverRequestCallback = async cancellationToken =>
            {
               _firstRunningAtCallbackStart = First.Endpoint.IsRunning;
               First.ChangeMeaning(VocabId, "to eat", onPrepare: () => {});
               await First.SendAppendTommandsToSelfAsync([7]);
               await First.AppendAttemptGate.AwaitPassedThroughCountEqualToAsync(1);
               await _firstHandoverGate.AwaitPassThroughAsync(cancellationToken);
            };
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _second.Endpoint.StartAsync();
               await _firstHandoverGate.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _firstStopStatusDuringCallback = First.Endpoint.Stopped.Status;
               _secondStartupStatusDuringCallback = starting.Status;
            }
            finally
            {
               _firstHandoverGate.Open();
               await starting;
            }
         }

         [PCT] public void the_first_runs_as_its_handover_request_callback_begins() => _firstRunningAtCallbackStart.Must().BeTrue();

         [PCT] public void the_first_has_not_stopped_while_its_handover_request_callback_is_held() =>
            _firstStopStatusDuringCallback.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_handover_request_callback_is_held() =>
            _secondStartupStatusDuringCallback.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_firsts_work_changed_with_the_number_it_sent_itself_appended() =>
            _second.MeaningReadWhenClaimed.Must().Be("to eat7");

         [PCT] public async Task the_firsts_stop_completes_without_failure() => await First.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_second_runs() => _second.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first's handover request callback starts work, and returns without waiting for it. Another instance that hands over then<br/>
      /// starts. Once the first has stopped, the work goes on, and runs a <see cref="TransactionScope"/> of its own.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_leaves_work_running : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         const string StartersAsyncLocalValue = "set by what starts the first";
         static readonly AsyncLocal<string?> StartersAsyncLocal = new();
         readonly TaskCompletionSource _firstStopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
         Task _work = Task.CompletedTask;
         string? _asyncLocalInCallback;
         Transaction? _transactionInCallback;

         public when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_leaves_work_running()
         {
            _second = CreateInstance(WaitTimeout.Seconds(30));
            First.HandoverRequestCallback = _ =>
            {
               _asyncLocalInCallback = StartersAsyncLocal.Value;
               _transactionInCallback = Transaction.Current;
               _work = RunWorkAsync();
               return Task.CompletedTask;
            };
         }

         protected override async Task InitializeAsyncInternal()
         {
            StartersAsyncLocal.Value = StartersAsyncLocalValue;
            await base.InitializeAsyncInternal();
            await _second.Endpoint.StartAsync();
            await First.Endpoint.Stopped;
            _firstStopped.SetResult();
         }

         async Task RunWorkAsync()
         {
            await _firstStopped.Task;
            await TransactionScopeBX.ExecuteAsync(() => Task.CompletedTask);
         }

         [PCT] public async Task the_work_can_run_a_transaction_of_its_own() => await _work.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_callback_runs_outside_any_transaction() => _transactionInCallback.Must().BeNull();

         [PCT] public void the_callback_sees_the_async_local_values_of_what_started_the_first() => _asyncLocalInCallback.Must().Be(StartersAsyncLocalValue);
      }

      ///<summary>The first's handover request callback throws, and a component of the first's container is slow to dispose: as the first<br/>
      /// hands itself over, its container's disposal is held while the first's clock is advanced six seconds, longer than the five-second final<br/>
      /// join that a forced stop gives it.<br/>
      /// Another instance that hands over, waiting a minute, then starts.</summary>
      public class when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_throws_while_a_component_of_its_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         const string CallbackFailureMessage = "The handover request callback failed, as the specification makes it.";
         readonly VocabEndpointInstance _second;
         IReadOnlyList<string> _firstStopFailure = [];
         IReadOnlyList<string> _callbackFailureMessages = [];

         public when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_throws_while_a_component_of_its_container_is_slow_to_dispose()
         {
            _second = CreateInstance(WaitTimeout.Seconds(60));
            First.HandoverRequestCallback = _ => throw new InvalidOperationException(CallbackFailureMessage);
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _second.Endpoint.StartAsync();
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               First.Clock.Advance(TimeSpan.FromSeconds(6));
               await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a failure that a timer the advance ended raises to show.
            }
            finally
            {
               First.ContainerDisposal.Open();
               await starting;
            }

            await First.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(10));
            var failures = First.Endpoint.Stopped.Exception?.InnerExceptions ?? [];
            _firstStopFailure = [..failures.Select(it => it.Message)];
            _callbackFailureMessages = failures is [AggregateException aggregate] ? [..aggregate.InnerExceptions.Select(it => it.Message)] : [];
         }

         [PCT] public void the_second_runs() => _second.Endpoint.IsRunning.Must().BeTrue();

         [PCT] public void the_firsts_Stopped_faults_with_one_failure() => _firstStopFailure.Must().HaveCount(1);

         [PCT] public void that_failure_holds_only_what_the_work_threw() => _callbackFailureMessages.Must().Satisfy(it => it is [CallbackFailureMessage]);

         [PCT] public void that_failure_says_the_endpoint_handed_itself_over_all_the_same() =>
            _firstStopFailure.Must().Satisfy(it => it.Single().Contains("The endpoint handed itself over all the same", StringComparison.Ordinal));
      }

      ///<summary>The first's handover request callback waits until its cancellation token is cancelled, then ends without throwing. Another<br/>
      /// instance that hands over, waiting two seconds, starts, and once the first's work runs, its clock is advanced past those two seconds.<br/>
      /// Once the first has stopped, a third instance that hands over starts.</summary>
      public class when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_handover_request_callback_waits_for_its_token_to_be_cancelled : that_hands_over_between_processes
      {
         static readonly TimeSpan SecondHandoverTimeout = TimeSpan.FromSeconds(2);

         readonly VocabEndpointInstance _second;
         readonly VocabEndpointInstance _third;
         readonly TaskCompletionSource _firstCallbackStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
         DateTimeOffset _secondStartupTime;
         TimeSpan? _callbackCancellationDelay;
         EndpointAlreadyRunningInAnotherProcessException _secondStartupRejection = null!;

         public when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_handover_request_callback_waits_for_its_token_to_be_cancelled()
         {
            _second = CreateInstance(new WaitTimeout(SecondHandoverTimeout));
            _third = CreateInstance(WaitTimeout.Seconds(30));
            First.HandoverRequestCallback = async cancellationToken =>
            {
               _firstCallbackStarted.SetResult();
               await WaitForCancellationAsync(cancellationToken);
               _callbackCancellationDelay = _second.Clock.GetUtcNow() - _secondStartupTime;
            };
         }

         ///<summary>The two seconds are measured on the second's clock, which times its wait, and not on a stopwatch: a clock that follows real<br/>
         /// time a tick at a time ends a wait up to a tick short of a stopwatch's time.</summary>
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _secondStartupTime = _second.Clock.GetUtcNow();
            var secondStartup = InvokingAsync(() => _second.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await _firstCallbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await _second.Clock.AdvanceUntilCompletedAsync(secondStartup, SecondHandoverTimeout);
            _secondStartupRejection = (await secondStartup).Which;
            await First.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(10));
            await _third.Endpoint.StartAsync();
         }

         [PCT] public void the_seconds_start_fails_saying_the_first_did_not_respond_to_its_handover_request() =>
            _secondStartupRejection.Message.Must().Contain("is still running in another process, which didn't respond to this process's request to hand the endpoint over");

         [PCT] public void the_firsts_works_token_is_cancelled_no_sooner_than_the_two_seconds_of_the_second_instances_request() =>
            _callbackCancellationDelay.Must().Satisfy(it => it >= TimeSpan.FromSeconds(2));

         [PCT] public async Task the_firsts_stop_completes_without_failure_since_the_work_ended_without_throwing() => await First.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_third_runs() => _third.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first's handover request callback waits until its cancellation token is cancelled, then ends without throwing. Another<br/>
      /// instance that hands over starts, and once the first's work runs, the first is stopped; a second later, the stop's token is cancelled,<br/>
      /// which forces the stop. Once the stop has ended, the first is disposed.</summary>
      public class when_the_first_is_stopped_while_its_handover_request_callback_runs_and_the_stops_token_is_cancelled_a_second_later : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         readonly TaskCompletionSource _firstCallbackStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
         readonly TaskCompletionSource _firstCallbackCanceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
         TaskStatus _stopStatusAfterOneSecond;
         bool _callbackCanceledAfterOneSecond;

         public when_the_first_is_stopped_while_its_handover_request_callback_runs_and_the_stops_token_is_cancelled_a_second_later()
         {
            _second = CreateInstance(WaitTimeout.Seconds(30));
            First.HandoverRequestCallback = async cancellationToken =>
            {
               _firstCallbackStarted.SetResult();
               await WaitForCancellationAsync(cancellationToken);
               _firstCallbackCanceled.SetResult();
            };
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var starting = _second.Endpoint.StartAsync();
            await _firstCallbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var stopCancellation = new CancellationTokenSource();
            var stopping = First.Endpoint.StopAsync(stopCancellation.Token);
            await Task.Delay(TimeSpan.FromSeconds(1));
            _stopStatusAfterOneSecond = stopping.Status;
            _callbackCanceledAfterOneSecond = _firstCallbackCanceled.Task.IsCompleted;
            await stopCancellation.CancelAsync();
            await stopping.WaitAsync(TimeSpan.FromSeconds(10));
            await First.DisposeAsync();
            await starting;
         }

         [PCT] public void the_stop_has_not_ended_a_second_after_it_began_as_it_waits_for_the_work() => _stopStatusAfterOneSecond.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_stop_does_not_cancel_the_works_token_before_it_is_forced() => _callbackCanceledAfterOneSecond.Must().BeFalse();

         [PCT] public void forcing_the_stop_cancels_the_works_token() => _firstCallbackCanceled.Task.IsCompleted.Must().BeTrue();

         [PCT] public void the_second_runs_once_the_first_is_disposed() => _second.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Completes once <paramref name="cancellationToken"/> is cancelled, as work does that runs until cancellation is requested.</summary>
      static async Task WaitForCancellationAsync(CancellationToken cancellationToken)
      {
         try
         {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
         }
         catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {}
      }
   }
}
