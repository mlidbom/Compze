using Compze.Threading.Tasks;
using System.Data.Common;
using System.Diagnostics;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of an exactly-once endpoint whose container stores vocabs in a memory image state store in the endpoint's domain database<br/>
/// runs, and has added a vocab, so its store holds the tables. Each instance is a container of its own, as each process of an endpoint is<br/>
/// (<see cref="VocabEndpointInstance"/>), and each instance's store waits for no other to release the tables: its first load, once the<br/>
/// instance has claimed the endpoint, fails at once if another holds them. Each instance runs on a clock of its own<br/>
/// (<see cref="VocabEndpointInstance.Clock"/>), which a specification advances past what the instance would otherwise wait out.</summary>
public abstract partial class Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly List<VocabEndpointInstance> _instances = [];

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   private protected VocabEndpointInstance First { get; }

   ///<param name="firstHandoverTimeout">Whether the first instance hands over between processes, and how long its start waits for it.</param>
   protected Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(WaitTimeout? firstHandoverTimeout)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _root = builder.Build();
      First = CreateInstance(firstHandoverTimeout);
   }

   ///<summary>A new instance of the endpoint, not yet started, which hands over between processes if <paramref name="handoverTimeout"/> is given.</summary>
   private protected VocabEndpointInstance CreateInstance(WaitTimeout? handoverTimeout)
   {
      var instance = new VocabEndpointInstance(_root, VocabId, handoverTimeout);
      _instances.Add(instance);
      return instance;
   }

   ///<summary>The endpoint's domain database, which every instance joins.</summary>
   private protected IReservedDatabase DomainDatabase => _root.RootResolver.Resolve<IDbPool>().DatabaseFor(VocabStorageEndpoint.Id.ToString());

   protected override async Task InitializeAsyncInternal()
   {
      await First.Endpoint.StartAsync();
      First.AddVocab(VocabId, "taberu");
   }

   ///<summary>Whether <paramref name="command"/> records the holder of the endpoint's process lock, which it runs on the session that has just<br/>
   /// taken the lock: the session that holds it.</summary>
   private protected static bool IsProcessLockHolderRegistration(DbCommand command) =>
      command.Parameters.Contains("LockName") && Equals(command.Parameters["LockName"].Value, $"Compze.Tessaging.Endpoint:{nameof(VocabStorageEndpoint)}");

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var instance in Enumerable.Reverse(_instances)) await instance.DisposeAsync();
      await _root.DisposeAsync();
   }

   public partial class that_hands_over_between_processes() : Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(WaitTimeout.Seconds(30))
   {
      public class when_another_instance_that_hands_over_starts : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;

         public when_another_instance_that_hands_over_starts() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _second.Endpoint.StartAsync();
         }

         [PCT] public void the_second_runs() => _second.Endpoint.IsRunning.Must().BeTrue();

         [PCT] public void the_first_has_stopped() => First.Endpoint.Stopped.IsCompletedSuccessfully.Must().BeTrue();

         [PCT] public void the_first_has_run_its_handover_request_callback_once() => First.HandoverRequestCount.Must().Be(1);

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _second.QuestionReadWhenClaimed.Must().Be("taberu");

         [PCT] public async Task disposing_the_first_throws_nothing() => await First.DisposeAsync();
      }

      ///<summary>The first sends itself, in one unit of work, a deferred tommand for each of the numbers 1 to 5 to append to the vocab's<br/>
      /// meaning, and every append attempt by the first instance fails. Tommand 1 waits for a retry, and the others wait behind it.<br/>
      /// After two failed handling attempts for tommand 1, another instance that hands over starts, whose append attempts succeed, and which sends<br/>
      /// itself such a tommand of the number 6 when claimed.</summary>
      public class when_tommands_the_first_sent_itself_wait_behind_one_it_fails_to_handle_and_another_instance_that_hands_over_and_sends_itself_one_more_when_claimed_starts : that_hands_over_between_processes
      {
         static readonly IReadOnlyList<int> FirstAppendNumbers = [1, 2, 3, 4, 5];
         static readonly IReadOnlyList<int> SecondClaimAppendNumbers = [6];
         readonly VocabEndpointInstance _second;

         public when_tommands_the_first_sent_itself_wait_behind_one_it_fails_to_handle_and_another_instance_that_hands_over_and_sends_itself_one_more_when_claimed_starts()
         {
            First.FailAllAppendAttempts = true;
            _second = CreateInstance(WaitTimeout.Seconds(30));
            _second.ClaimAppendNumbers = SecondClaimAppendNumbers;
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await First.SendAppendTommandsToSelfAsync(FirstAppendNumbers);
            await First.AppendAttemptGate.AwaitAsync(it => it.Passed >= 2);
            await _second.Endpoint.StartAsync();
            await _second.AppendAttemptGate.AwaitPassedThroughCountEqualToAsync(FirstAppendNumbers.Count + SecondClaimAppendNumbers.Count);
            await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a tommand handled twice to show.
         }

         [PCT] public void the_second_appends_each_number_once_the_firsts_in_the_order_it_sent_them_then_its_own() => _second.GetMeaning(VocabId).Must().Be("123456");

         [PCT] public void the_second_attempts_to_append_once_for_each_number() => _second.AppendAttemptGate.Passed.Must().Be(FirstAppendNumbers.Count + SecondClaimAppendNumbers.Count);
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose: as the first hands<br/>
      /// itself over, its container's disposal is held in that component until half a second has passed, five times as long as the other<br/>
      /// instance waits between its attempts to claim the endpoint.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         TaskStatus _secondStartupStatusDuringDisposal;

         public when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_is_slow_to_dispose() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _second.Endpoint.StartAsync();
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _secondStartupStatusDuringDisposal = starting.Status;
            }
            finally
            {
               First.ContainerDisposal.Open();
               await starting;
            }
         }

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_container_is_being_disposed() =>
            _secondStartupStatusDuringDisposal.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_runs_once_the_firsts_container_is_disposed() => _second.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over, waiting a minute, starts while a component of the first's container is slower to dispose than<br/>
      /// the first's stop is given to drain: as the first hands itself over, its container's disposal is held in that component while the<br/>
      /// first's clock is advanced 36 seconds, past the stop's 30-second grace and 5-second final join.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_takes_longer_to_dispose_than_the_stop_is_given_to_drain : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;

         public when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_takes_longer_to_dispose_than_the_stop_is_given_to_drain() => _second = CreateInstance(WaitTimeout.Seconds(60));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _second.Endpoint.StartAsync();
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               First.Clock.Advance(TimeSpan.FromSeconds(36));
               await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a failure that a timer the advance ended raises to show.
            }
            finally
            {
               First.ContainerDisposal.Open();
               await starting;
            }
         }

         [PCT] public async Task the_firsts_stop_completes_without_failure() => await First.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_second_runs() => _second.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose, and once the first's<br/>
      /// handover is held disposing that component, the first is stopped with a cancelled token, which forces its stop. Once the stop's<br/>
      /// 5-second final join has begun, the first's clock is advanced past it.</summary>
      public class when_the_first_is_stopped_with_a_cancelled_token_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over : that_hands_over_between_processes
      {
         static readonly TimeSpan FinalJoinTimeout = TimeSpan.FromSeconds(5);
         readonly VocabEndpointInstance _second;
         TimeoutException _stopException = null!;
         TaskStatus _secondStartupStatusAtStopFailure;

         public when_the_first_is_stopped_with_a_cancelled_token_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _second.Endpoint.StartAsync();
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               var finalJoinStarted = First.Clock.AwaitTimerCreationAsync(FinalJoinTimeout);
               var stopping = InvokingAsync(() => First.Endpoint.StopAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(20))).Must().ThrowAsync<TimeoutException>();
               await finalJoinStarted.WaitAsync(TimeSpan.FromSeconds(20));
               First.Clock.Advance(FinalJoinTimeout);
               _stopException = (await stopping).Which;
               _secondStartupStatusAtStopFailure = starting.Status;
            }
            finally
            {
               First.ContainerDisposal.Open();
               await starting;
               //Once the handover has ended: a disposal before then throws what the stop's attempt failed on.
               await First.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(30));
            }
         }

         [PCT] public void the_stop_throws_a_TimeoutException_saying_the_first_had_not_handed_itself_over_when_the_stops_final_join_ended() =>
            _stopException.Message.Must().Contain("had not handed itself over when its final join ended");

         [PCT] public void the_TimeoutException_says_the_first_is_still_disposing_its_container() =>
            _stopException.Message.Must().Contain("it is still disposing its container, to hand the endpoint over");

         [PCT] public void the_second_has_not_claimed_the_endpoint_when_the_stop_throws() => _secondStartupStatusAtStopFailure.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_runs_once_the_firsts_container_is_disposed() => _second.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose, and withdraws its request once<br/>
      /// the first's handover is held disposing that component: its start is cancelled. The session holding the first's process lock then<br/>
      /// ends, as when the database becomes unreachable from the first's process. The first's clock is advanced to the lock's next ping,<br/>
      /// 30 seconds on, which finds the session ended, and once the stop that loss forces has begun its final join, past those 5 seconds.<br/>
      /// The disposal stays held meanwhile.</summary>
      public class when_the_session_holding_the_firsts_process_lock_ends_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over : that_hands_over_between_processes
      {
         static readonly TimeSpan KeepaliveInterval = TimeSpan.FromSeconds(30);
         static readonly TimeSpan FinalJoinTimeout = TimeSpan.FromSeconds(5);

         readonly VocabEndpointInstance _second;
         TaskStatus _firstStopStatusDuringDisposal;
         string? _firstStopFailure;

         public when_the_session_holding_the_firsts_process_lock_ends_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over() => _second = CreateInstance(WaitTimeout.Seconds(60));

         protected override async Task InitializeAsyncInternal()
         {
            var firstProcessLockSession = await DatabaseCommandConnectionCapture.CaptureAsync(() => base.InitializeAsyncInternal(), IsProcessLockHolderRegistration);
            First.ContainerDisposal.Close();
            try
            {
               using var secondStartupCancellation = new CancellationTokenSource();
               var starting = _second.Endpoint.StartAsync(secondStartupCancellation.Token);
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await secondStartupCancellation.CancelAsync();
               await InvokingAsync(() => starting).Must().ThrowAsync<OperationCanceledException>();

               var finalJoinStarted = First.Clock.AwaitTimerCreationAsync(FinalJoinTimeout);
               ServerDatabaseSessions.EndSession(DomainDatabase, firstProcessLockSession);
               First.Clock.Advance(KeepaliveInterval);
               await finalJoinStarted.WaitAsync(TimeSpan.FromSeconds(30));
               First.Clock.Advance(FinalJoinTimeout);
               await First.Endpoint.Stopped.CompletesWithinAsync(TimeSpan.FromSeconds(30));
               _firstStopStatusDuringDisposal = First.Endpoint.Stopped.Status;
               _firstStopFailure = First.Endpoint.Stopped.Exception?.InnerException?.Message;
            }
            finally
            {
               First.ContainerDisposal.Open();
            }

            await DisposeFirstAfterHandoverAsync();
         }

         ///<summary>Disposes the first once its handover has ended: until then, a disposal throws what the stop's attempt failed on, and leaves the<br/>
         /// endpoint to a later disposal.</summary>
         async Task DisposeFirstAfterHandoverAsync()
         {
            var waited = Stopwatch.StartNew();
            while(true)
            {
               try
               {
                  await First.DisposeAsync();
                  return;
               }
               catch(TimeoutException) when(waited.Elapsed < TimeSpan.FromSeconds(30))
               {
                  await Task.Delay(TimeSpan.FromMilliseconds(100));
               }
            }
         }

         [PCT] public void the_firsts_Stopped_faults_while_its_container_is_still_being_disposed() =>
            _firstStopStatusDuringDisposal.Must().Be(TaskStatus.Faulted);

         [PCT] public void the_fault_says_the_loss_of_the_firsts_process_lock_has_been_reported() =>
            _firstStopFailure.Must().Contain("Loss of the endpoint's process lock has been reported");

         [PCT] public void the_fault_says_the_first_is_still_disposing_its_container() =>
            _firstStopFailure.Must().Contain("Work is still running (disposing its container, to hand the endpoint over)");
      }

      ///<summary>The first is disposed. Another instance that hands over then starts, claims the endpoint at once, and is held in its work when<br/>
      /// claimed, at its gate, while a third instance that hands over starts, and requests the endpoint.</summary>
      public class when_a_third_instance_that_hands_over_requests_the_endpoint_while_another_is_held_in_its_work_when_claimed : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         readonly VocabEndpointInstance _third;
         Exception _secondStartupException = null!;

         public when_a_third_instance_that_hands_over_requests_the_endpoint_while_another_is_held_in_its_work_when_claimed()
         {
            _second = CreateInstance(WaitTimeout.Seconds(30));
            _third = CreateInstance(WaitTimeout.Seconds(30));
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await First.DisposeAsync();
            _second.ClaimCallbackGate.Close();
            var secondStartup = InvokingAsync(() => _second.Endpoint.StartAsync()).Must().ThrowAsync<Exception>();
            await _second.ClaimCallbackGate.AwaitQueueLengthEqualToAsync(1);
            await _third.Endpoint.StartAsync();
            _secondStartupException = (await secondStartup).Which;
         }

         [PCT] public void the_seconds_start_fails_saying_another_process_requested_the_endpoint_during_it_so_it_hands_itself_over_instead_of_starting() =>
            _secondStartupException.Message.Must().Contain("was interrupted: another process requested the endpoint during the start, so the endpoint hands itself over to that process instead of starting");

         [PCT] public void the_seconds_start_fails_with_no_OperationCanceledException() =>
            _secondStartupException.GetType().Must().Satisfy(it => !it.IsAssignableTo(typeof(OperationCanceledException)));

         [PCT] public void the_second_never_runs_its_handover_request_callback() => _second.HandoverRequestCount.Must().Be(0);

         [PCT] public void the_third_runs() => _third.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first is stopped as another instance that hands over starts, and requests the endpoint. Once the stop has ended and<br/>
      /// half a second has passed, five of the other instance's attempts to claim the endpoint, the first is disposed, while a component of<br/>
      /// its container is slow to dispose.</summary>
      public class when_the_first_is_stopped_as_another_instance_that_hands_over_starts_and_is_then_disposed_while_a_component_of_its_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         TaskStatus _secondStartupStatusAfterFirstStop;
         TaskStatus _secondStartupStatusDuringDisposal;

         public when_the_first_is_stopped_as_another_instance_that_hands_over_starts_and_is_then_disposed_while_a_component_of_its_container_is_slow_to_dispose() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            First.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            Task disposing = Task.CompletedTask;
            try
            {
               var stopping = First.Endpoint.StopAsync();
               starting = _second.Endpoint.StartAsync();
               await stopping;
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _secondStartupStatusAfterFirstStop = starting.Status;
               //On a thread of its own: once the endpoint has stopped, its disposal begins the container's on the calling thread, which the
               //held component then blocks.
               disposing = Task.Run(async () => await First.DisposeAsync());
               await First.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _secondStartupStatusDuringDisposal = starting.Status;
            }
            finally
            {
               First.ContainerDisposal.Open();
               await disposing;
               await starting;
            }
         }

         [PCT] public void the_second_has_not_claimed_the_endpoint_once_the_firsts_stop_has_ended() => _secondStartupStatusAfterFirstStop.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_container_is_being_disposed() =>
            _secondStartupStatusDuringDisposal.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _second.QuestionReadWhenClaimed.Must().Be("taberu");
      }

      ///<summary>A unit of work of the first changes the vocab's meaning, and its commit is held while it prepares, with the store's write under<br/>
      /// way. Another instance that hands over then starts, and once the first has begun to hand itself over, the commit goes on.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits : that_hands_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         bool _secondStartedBeforeCommitResumed;

         public when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits() => _second = CreateInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var committing = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
            var unitOfWork = Task.RunOnDedicatedThreadAsync(() => First.ChangeMeaning(VocabId, "to eat", onPrepare: () => committing.AwaitPassThrough()));
            Task starting = Task.CompletedTask;
            try
            {
               await committing.AwaitQueueLengthEqualToAsync(1);
               starting = _second.Endpoint.StartAsync();
               await First.Endpoint.PollAwaitAsync(it => !it.IsRunning, timeout: WaitTimeout.Seconds(10));
               _secondStartedBeforeCommitResumed = starting.IsCompleted;
            }
            finally
            {
               committing.Open();
               await unitOfWork;
               await starting;
            }
         }

         [PCT] public void the_second_has_not_started_while_the_firsts_store_is_still_writing() => _secondStartedBeforeCommitResumed.Must().BeFalse();

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_unit_of_work_committed() => _second.MeaningReadWhenClaimed.Must().Be("to eat");
      }
   }

   public class that_does_not_hand_over_between_processes() : Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store(firstHandoverTimeout: null)
   {
      public class when_another_instance_that_hands_over_waiting_a_second_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         EndpointAlreadyRunningInAnotherProcessException _rejection = null!;

         public when_another_instance_that_hands_over_waiting_a_second_starts() => _second = CreateInstance(WaitTimeout.Seconds(1));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _rejection = (await InvokingAsync(() => _second.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>()).Which;
         }

         [PCT] public void the_seconds_start_fails_saying_the_process_running_the_endpoint_did_not_respond_to_its_handover_request() =>
            _rejection.Message.Must().Contain("is still running in another process, which didn't respond to this process's request to hand the endpoint over");

         [PCT] public void the_rejection_names_the_process_running_the_endpoint() =>
            _rejection.Message.Must().Contain($"held for running the endpoint {nameof(VocabStorageEndpoint)}, by process {Environment.ProcessId}");

         [PCT] public void the_rejection_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _rejection.Message.Must().Contain($"its process lock in the domain database {DomainDatabase.GetDatabaseDescription()} is still held for running the endpoint");

         [PCT] public void the_rejection_says_only_a_process_declaring_handover_responds() =>
            _rejection.Message.Must().Contain($"responds only if it declares {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.EnableProcessHandover)}");

         [PCT] public void the_first_runs_on() => First.Endpoint.IsRunning.Must().BeTrue();

         ///<summary>The first is disposed, which releases the endpoint, and a third instance, which hands over between processes, then claims it<br/>
         /// at once, and polls for handover requests. A second and a half covers three polls.</summary>
         public class and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts : when_another_instance_that_hands_over_waiting_a_second_starts
         {
            readonly VocabEndpointInstance _third;

            public and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts() => _third = CreateInstance(WaitTimeout.Seconds(30));

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await First.DisposeAsync();
               await _third.Endpoint.StartAsync();
               await Task.Delay(TimeSpan.FromSeconds(1.5));
            }

            [PCT] public void the_third_runs_on_since_the_second_withdrew_its_request_after_timing_out() => _third.Endpoint.IsRunning.Must().BeTrue();
         }
      }

      ///<summary>The first is stopped, and another instance, which doesn't hand over either, then starts.</summary>
      public class when_the_first_is_stopped_and_another_instance_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabEndpointInstance _second;
         EndpointAlreadyRunningInAnotherProcessException _secondStartupRejection = null!;

         public when_the_first_is_stopped_and_another_instance_starts() => _second = CreateInstance(handoverTimeout: null);

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await First.Endpoint.StopAsync();
            _secondStartupRejection = (await InvokingAsync(() => _second.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>()).Which;
         }

         [PCT] public void the_seconds_start_is_rejected_naming_the_first_as_the_process_running_the_endpoint() =>
            _secondStartupRejection.Message.Must().Contain($"held for running the endpoint {nameof(VocabStorageEndpoint)}, by process {Environment.ProcessId}");

         [PCT] public void the_seconds_rejection_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _secondStartupRejection.Message.Must().Contain($"its process lock in the domain database {DomainDatabase.GetDatabaseDescription()} is held for running the endpoint");

         ///<summary>The first is then disposed, and a third instance, which doesn't hand over either, starts.</summary>
         public class and_the_first_is_then_disposed_and_a_third_instance_starts : when_the_first_is_stopped_and_another_instance_starts
         {
            readonly VocabEndpointInstance _third;

            public and_the_first_is_then_disposed_and_a_third_instance_starts() => _third = CreateInstance(handoverTimeout: null);

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await First.DisposeAsync();
               await _third.Endpoint.StartAsync();
            }

            [PCT] public void the_third_runs() => _third.Endpoint.IsRunning.Must().BeTrue();

            [PCT] public void the_thirds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
               _third.QuestionReadWhenClaimed.Must().Be("taberu");
         }
      }

      ///<summary>Another instance that hands over, waiting a minute, starts, and requests handover from the first. While the request is active, a<br/>
      /// third instance that hands over, waiting two seconds, starts, and its clock is advanced past those two seconds. Then the second's is<br/>
      /// advanced past its minute.</summary>
      public class when_another_instance_that_hands_over_requests_handover_and_a_third_that_hands_over_waiting_two_seconds_starts_while_that_request_is_active : that_does_not_hand_over_between_processes
      {
         static readonly TimeSpan SecondHandoverTimeout = TimeSpan.FromMinutes(1);
         static readonly TimeSpan ThirdHandoverTimeout = TimeSpan.FromSeconds(2);

         ///<summary>How often the keepalive of a held lock pings its session: the second instance holds a request lock, so the keepalive's first wait<br/>
         /// begins on the second's clock as the second requests handover.</summary>
         static readonly TimeSpan KeepaliveInterval = TimeSpan.FromSeconds(30);

         readonly VocabEndpointInstance _second;
         readonly VocabEndpointInstance _third;
         EndpointAlreadyRunningInAnotherProcessException _thirdStartupRejection = null!;

         public when_another_instance_that_hands_over_requests_handover_and_a_third_that_hands_over_waiting_two_seconds_starts_while_that_request_is_active()
         {
            _second = CreateInstance(new WaitTimeout(SecondHandoverTimeout));
            _third = CreateInstance(new WaitTimeout(ThirdHandoverTimeout));
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var secondRequestStarted = _second.Clock.AwaitTimerCreationAsync(KeepaliveInterval);
            var secondStartup = InvokingAsync(() => _second.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await secondRequestStarted.WaitAsync(TimeSpan.FromSeconds(30));
            var thirdStartup = InvokingAsync(() => _third.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await _third.Clock.AdvanceUntilCompletedAsync(thirdStartup, ThirdHandoverTimeout);
            _thirdStartupRejection = (await thirdStartup).Which;
            _second.Clock.Advance(SecondHandoverTimeout);
            await secondStartup;
         }

         [PCT] public void the_thirds_start_fails_saying_it_never_requested_handover_because_another_process_requested_it_for_the_entire_two_seconds() =>
            _thirdStartupRejection.Message.Must().Contain("which this process never requested to hand the endpoint over: another process requested it all the 2 seconds this one waits");

         [PCT] public void the_thirds_rejection_names_the_process_running_the_endpoint() =>
            _thirdStartupRejection.Message.Must().Contain($"held for running the endpoint {nameof(VocabStorageEndpoint)}, by process {Environment.ProcessId}");

         [PCT] public void the_thirds_rejection_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _thirdStartupRejection.Message.Must().Contain($"Its process lock in the domain database {DomainDatabase.GetDatabaseDescription()} is held for running the endpoint");
      }
   }
}
