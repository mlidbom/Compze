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

///<summary>An instance of an exactly-once endpoint whose container keeps vocabs in a memory image state store in the endpoint's domain database<br/>
/// runs, and has added a vocab, so its store holds the tables. Each instance is a container of its own, as each process of an endpoint is<br/>
/// (<see cref="VocabKeeperInstance"/>), and each instance's store waits for no other to release the tables: its first load, once the<br/>
/// instance has claimed the endpoint, fails at once if another holds them. Each instance runs on a clock of its own<br/>
/// (<see cref="VocabKeeperInstance.Clock"/>), which a specification advances past what the instance would otherwise wait out.</summary>
public abstract partial class Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly List<VocabKeeperInstance> _instances = [];

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   private protected VocabKeeperInstance TheFirst { get; }

   ///<param name="theFirstHandsOverWaitingAtMost">Whether the first instance hands over between processes, and how long its start waits for it.</param>
   protected Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(WaitTimeout? theFirstHandsOverWaitingAtMost)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _root = builder.Build();
      TheFirst = AnotherInstance(theFirstHandsOverWaitingAtMost);
   }

   ///<summary>A new instance of the endpoint, not yet started, which hands over between processes if <paramref name="handOverWaitingAtMost"/> is given.</summary>
   private protected VocabKeeperInstance AnotherInstance(WaitTimeout? handOverWaitingAtMost)
   {
      var instance = new VocabKeeperInstance(_root, VocabId, handOverWaitingAtMost);
      _instances.Add(instance);
      return instance;
   }

   ///<summary>The endpoint's domain database, which every instance joins.</summary>
   private protected IReservedDatabase TheDomainDatabase => _root.RootResolver.Resolve<IDbPool>().DatabaseFor(VocabKeeper.Id.ToString());

   protected override async Task InitializeAsyncInternal()
   {
      await TheFirst.Endpoint.StartAsync();
      TheFirst.AddAVocab(VocabId, "taberu");
   }

   ///<summary>Whether <paramref name="command"/> records the holder of the endpoint's process lock, which it runs on the session that has just<br/>
   /// taken the lock: the session that holds it.</summary>
   private protected static bool RecordsTheHolderOfTheEndpointsProcessLock(DbCommand command) =>
      command.Parameters.Contains("LockName") && Equals(command.Parameters["LockName"].Value, $"Compze.Tessaging.Endpoint:{nameof(VocabKeeper)}");

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var instance in Enumerable.Reverse(_instances)) await instance.DisposeAsync();
      await _root.DisposeAsync();
   }

   public partial class that_hands_over_between_processes() : Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(WaitTimeout.Seconds(30))
   {
      public class when_another_instance_that_hands_over_starts : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;

         public when_another_instance_that_hands_over_starts() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _theSecond.Endpoint.StartAsync();
         }

         [PCT] public void the_second_runs() => _theSecond.Endpoint.IsRunning.Must().BeTrue();

         [PCT] public void the_first_has_stopped() => TheFirst.Endpoint.Stopped.IsCompletedSuccessfully.Must().BeTrue();

         [PCT] public void the_first_has_run_its_work_when_asked_to_hand_over_once() => TheFirst.RunsOfTheWorkWhenAskedToHandOver.Must().Be(1);

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _theSecond.QuestionReadWhenClaimed.Must().Be("taberu");

         [PCT] public async Task disposing_the_first_throws_nothing() => await TheFirst.DisposeAsync();
      }

      ///<summary>The first sends itself, in one unit of work, a deferred tommand for each of the numbers 1 to 5 to append to the vocab's<br/>
      /// meaning, and every try of the first to append one fails: so tommand 1 waits to be tried again, and the others wait behind it.<br/>
      /// Once tommand 1 has been tried twice, another instance that hands over starts, whose tries to append succeed, and which sends<br/>
      /// itself such a tommand of the number 6 when claimed.</summary>
      public class when_tommands_the_first_sent_itself_wait_behind_one_it_fails_to_handle_and_another_instance_that_hands_over_and_sends_itself_one_more_when_claimed_starts : that_hands_over_between_processes
      {
         static readonly IReadOnlyList<int> NumbersTheFirstSends = [1, 2, 3, 4, 5];
         static readonly IReadOnlyList<int> NumbersTheSecondSendsWhenClaimed = [6];
         readonly VocabKeeperInstance _theSecond;

         public when_tommands_the_first_sent_itself_wait_behind_one_it_fails_to_handle_and_another_instance_that_hands_over_and_sends_itself_one_more_when_claimed_starts()
         {
            TheFirst.FailsEveryTryToAppend = true;
            _theSecond = AnotherInstance(WaitTimeout.Seconds(30));
            _theSecond.NumbersToSendItselfAnAppendOfWhenClaimed = NumbersTheSecondSendsWhenClaimed;
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await TheFirst.SendItselfAnAppendOfEachAsync(NumbersTheFirstSends);
            await TheFirst.TriesToAppend.AwaitAsync(it => it.Passed >= 2);
            await _theSecond.Endpoint.StartAsync();
            await _theSecond.TriesToAppend.AwaitPassedThroughCountEqualToAsync(NumbersTheFirstSends.Count + NumbersTheSecondSendsWhenClaimed.Count);
            await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a tommand handled twice to show.
         }

         [PCT] public void the_second_appends_each_number_once_the_firsts_in_the_order_it_sent_them_then_its_own() => _theSecond.TheMeaningOf(VocabId).Must().Be("123456");

         [PCT] public void the_second_tries_to_append_once_for_each_number() => _theSecond.TriesToAppend.Passed.Must().Be(NumbersTheFirstSends.Count + NumbersTheSecondSendsWhenClaimed.Count);
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose: as the first hands<br/>
      /// itself over, its container's disposal is held in that component until half a second has passed, five times as long as the other<br/>
      /// instance waits between its tries to claim the endpoint.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         TaskStatus _theSecondsStartHalfASecondIntoTheDisposal;

         public when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_is_slow_to_dispose() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheFirst.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _theSecond.Endpoint.StartAsync();
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _theSecondsStartHalfASecondIntoTheDisposal = starting.Status;
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
               await starting;
            }
         }

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_container_is_being_disposed() =>
            _theSecondsStartHalfASecondIntoTheDisposal.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_runs_once_the_firsts_container_is_disposed() => _theSecond.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over, waiting a minute, starts while a component of the first's container is slower to dispose than<br/>
      /// the first's stop is given to drain: as the first hands itself over, its container's disposal is held in that component while the<br/>
      /// first's clock is advanced 36 seconds, past the stop's 30-second grace and 5-second final join.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_takes_longer_to_dispose_than_the_stop_is_given_to_drain : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;

         public when_another_instance_that_hands_over_starts_while_a_component_of_the_firsts_container_takes_longer_to_dispose_than_the_stop_is_given_to_drain() => _theSecond = AnotherInstance(WaitTimeout.Seconds(60));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheFirst.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _theSecond.Endpoint.StartAsync();
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               TheFirst.Clock.Advance(TimeSpan.FromSeconds(36));
               await Task.Delay(TimeSpan.FromMilliseconds(500)); //Time enough for a failure that a timer the advance ended raises to show.
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
               await starting;
            }
         }

         [PCT] public async Task the_firsts_stop_completes_without_failure() => await TheFirst.Endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(10));

         [PCT] public void the_second_runs() => _theSecond.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose, and once the first's<br/>
      /// handover is held disposing that component, the first is stopped with a cancelled token, which forces its stop. Once the stop's<br/>
      /// 5-second final join has begun, the first's clock is advanced past it.</summary>
      public class when_the_first_is_stopped_with_a_cancelled_token_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over : that_hands_over_between_processes
      {
         static readonly TimeSpan TheStopsFinalJoin = TimeSpan.FromSeconds(5);
         readonly VocabKeeperInstance _theSecond;
         TimeoutException _whatTheStopThrew = null!;
         TaskStatus _theSecondsStartWhenTheStopThrew;

         public when_the_first_is_stopped_with_a_cancelled_token_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheFirst.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            try
            {
               starting = _theSecond.Endpoint.StartAsync();
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               var theFinalJoinBegins = TheFirst.Clock.AwaitTimerCreationAsync(TheStopsFinalJoin);
               var stopping = InvokingAsync(() => TheFirst.Endpoint.StopAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(20))).Must().ThrowAsync<TimeoutException>();
               await theFinalJoinBegins.WaitAsync(TimeSpan.FromSeconds(20));
               TheFirst.Clock.Advance(TheStopsFinalJoin);
               _whatTheStopThrew = (await stopping).Which;
               _theSecondsStartWhenTheStopThrew = starting.Status;
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
               await starting;
               //Once the handover has ended: a disposal before then throws what the stop's attempt failed on.
               await TheFirst.Endpoint.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(30));
            }
         }

         [PCT] public void the_stop_throws_a_TimeoutException_saying_the_first_had_not_handed_itself_over_when_the_stops_final_join_ended() =>
            _whatTheStopThrew.Message.Must().Contain("had not handed itself over when its final join ended");

         [PCT] public void the_TimeoutException_says_the_first_is_still_disposing_its_container() =>
            _whatTheStopThrew.Message.Must().Contain("it is still disposing its container, to hand the endpoint over");

         [PCT] public void the_second_has_not_claimed_the_endpoint_when_the_stop_throws() => _theSecondsStartWhenTheStopThrew.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_runs_once_the_firsts_container_is_disposed() => _theSecond.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>Another instance that hands over starts while a component of the first's container is slow to dispose, and gives up asking once<br/>
      /// the first's handover is held disposing that component: its start is cancelled. The session holding the first's process lock then<br/>
      /// ends, as when the database becomes unreachable from the first's process. The first's clock is advanced to the lock's next ping,<br/>
      /// 30 seconds on, which finds the session ended, and once the stop that loss forces has begun its final join, past those 5 seconds.<br/>
      /// The disposal stays held meanwhile.</summary>
      public class when_the_session_holding_the_firsts_process_lock_ends_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over : that_hands_over_between_processes
      {
         static readonly TimeSpan TheKeepaliveInterval = TimeSpan.FromSeconds(30);
         static readonly TimeSpan TheStopsFinalJoin = TimeSpan.FromSeconds(5);

         readonly VocabKeeperInstance _theSecond;
         TaskStatus _theFirstsStoppedWhileItsContainerIsStillBeingDisposed;
         string? _whatTheFirstsStoppedFaultedWith;

         public when_the_session_holding_the_firsts_process_lock_ends_while_a_component_of_its_container_is_slow_to_dispose_as_it_hands_itself_over() => _theSecond = AnotherInstance(WaitTimeout.Seconds(60));

         protected override async Task InitializeAsyncInternal()
         {
            var theFirstsProcessLockSession = await DatabaseCommandConnectionCapture.CaptureAsync(() => base.InitializeAsyncInternal(), RecordsTheHolderOfTheEndpointsProcessLock);
            TheFirst.ContainerDisposal.Close();
            try
            {
               using var theSecondsStart = new CancellationTokenSource();
               var starting = _theSecond.Endpoint.StartAsync(theSecondsStart.Token);
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await theSecondsStart.CancelAsync();
               await InvokingAsync(() => starting).Must().ThrowAsync<OperationCanceledException>();

               var theFinalJoinBegins = TheFirst.Clock.AwaitTimerCreationAsync(TheStopsFinalJoin);
               ServerDatabaseSessions.EndSession(TheDomainDatabase, theFirstsProcessLockSession);
               TheFirst.Clock.Advance(TheKeepaliveInterval);
               await theFinalJoinBegins.WaitAsync(TimeSpan.FromSeconds(30));
               TheFirst.Clock.Advance(TheStopsFinalJoin);
               await TheFirst.Endpoint.Stopped.CompletesWithinAsync(TimeSpan.FromSeconds(30));
               _theFirstsStoppedWhileItsContainerIsStillBeingDisposed = TheFirst.Endpoint.Stopped.Status;
               _whatTheFirstsStoppedFaultedWith = TheFirst.Endpoint.Stopped.Exception?.InnerException?.Message;
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
            }

            await DisposeTheFirstOnceItsHandOverHasEndedAsync();
         }

         ///<summary>Disposes the first once its handover has ended: until then, a disposal throws what the stop's attempt failed on, and leaves the<br/>
         /// endpoint to a later disposal.</summary>
         async Task DisposeTheFirstOnceItsHandOverHasEndedAsync()
         {
            var waited = Stopwatch.StartNew();
            while(true)
            {
               try
               {
                  await TheFirst.DisposeAsync();
                  return;
               }
               catch(TimeoutException) when(waited.Elapsed < TimeSpan.FromSeconds(30))
               {
                  await Task.Delay(TimeSpan.FromMilliseconds(100));
               }
            }
         }

         [PCT] public void the_firsts_Stopped_faults_while_its_container_is_still_being_disposed() =>
            _theFirstsStoppedWhileItsContainerIsStillBeingDisposed.Must().Be(TaskStatus.Faulted);

         [PCT] public void the_fault_says_the_loss_of_the_firsts_process_lock_has_been_reported() =>
            _whatTheFirstsStoppedFaultedWith.Must().Contain("Loss of the endpoint's process lock has been reported");

         [PCT] public void the_fault_says_the_first_is_still_disposing_its_container() =>
            _whatTheFirstsStoppedFaultedWith.Must().Contain("Work is still running (disposing its container, to hand the endpoint over)");
      }

      ///<summary>The first is disposed. Another instance that hands over then starts, claims the endpoint at once, and is held in its work when<br/>
      /// claimed, at its gate, while a third instance that hands over starts, and asks for the endpoint.</summary>
      public class when_a_third_instance_that_hands_over_asks_for_the_endpoint_while_another_is_held_in_its_work_when_claimed : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         readonly VocabKeeperInstance _theThird;
         Exception _whatTheSecondsStartThrew = null!;

         public when_a_third_instance_that_hands_over_asks_for_the_endpoint_while_another_is_held_in_its_work_when_claimed()
         {
            _theSecond = AnotherInstance(WaitTimeout.Seconds(30));
            _theThird = AnotherInstance(WaitTimeout.Seconds(30));
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await TheFirst.DisposeAsync();
            _theSecond.WorkWhenClaimed.Close();
            var theSecondsStart = InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<Exception>();
            await _theSecond.WorkWhenClaimed.AwaitQueueLengthEqualToAsync(1);
            await _theThird.Endpoint.StartAsync();
            _whatTheSecondsStartThrew = (await theSecondsStart).Which;
         }

         [PCT] public void the_seconds_start_fails_saying_another_process_asked_for_the_endpoint_during_it_so_it_hands_itself_over_instead_of_starting() =>
            _whatTheSecondsStartThrew.Message.Must().Contain("was interrupted: another process requested the endpoint during the start, so the endpoint hands itself over to that process instead of starting");

         [PCT] public void the_seconds_start_fails_with_no_OperationCanceledException() =>
            _whatTheSecondsStartThrew.GetType().Must().Satisfy(it => !it.IsAssignableTo(typeof(OperationCanceledException)));

         [PCT] public void the_second_never_runs_its_work_when_asked_to_hand_over() => _theSecond.RunsOfTheWorkWhenAskedToHandOver.Must().Be(0);

         [PCT] public void the_third_runs() => _theThird.Endpoint.IsRunning.Must().BeTrue();
      }

      ///<summary>The first is stopped as another instance that hands over starts, and asks for the endpoint. Once the stop has ended and<br/>
      /// half a second has passed, five of the other instance's tries to claim the endpoint, the first is disposed, while a component of<br/>
      /// its container is slow to dispose.</summary>
      public class when_the_first_is_stopped_as_another_instance_that_hands_over_starts_and_is_then_disposed_while_a_component_of_its_container_is_slow_to_dispose : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         TaskStatus _theSecondsStartOnceTheFirstsStopHasEnded;
         TaskStatus _theSecondsStartHalfASecondIntoTheDisposal;

         public when_the_first_is_stopped_as_another_instance_that_hands_over_starts_and_is_then_disposed_while_a_component_of_its_container_is_slow_to_dispose() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheFirst.ContainerDisposal.Close();
            Task starting = Task.CompletedTask;
            Task disposing = Task.CompletedTask;
            try
            {
               var stopping = TheFirst.Endpoint.StopAsync();
               starting = _theSecond.Endpoint.StartAsync();
               await stopping;
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _theSecondsStartOnceTheFirstsStopHasEnded = starting.Status;
               //On a thread of its own: once the endpoint has stopped, its disposal begins the container's on the calling thread, which the
               //held component then blocks.
               disposing = Task.Run(async () => await TheFirst.DisposeAsync());
               await TheFirst.ContainerDisposal.AwaitQueueLengthEqualToAsync(1);
               await Task.Delay(TimeSpan.FromMilliseconds(500));
               _theSecondsStartHalfASecondIntoTheDisposal = starting.Status;
            }
            finally
            {
               TheFirst.ContainerDisposal.Open();
               await disposing;
               await starting;
            }
         }

         [PCT] public void the_second_has_not_claimed_the_endpoint_once_the_firsts_stop_has_ended() => _theSecondsStartOnceTheFirstsStopHasEnded.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_second_has_not_claimed_the_endpoint_while_the_firsts_container_is_being_disposed() =>
            _theSecondsStartHalfASecondIntoTheDisposal.Must().Be(TaskStatus.WaitingForActivation);

         [PCT] public void the_seconds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _theSecond.QuestionReadWhenClaimed.Must().Be("taberu");
      }

      ///<summary>A unit of work of the first changes the vocab's meaning, and its commit is held while it prepares, with the store's write under<br/>
      /// way. Another instance that hands over then starts, and once the first has begun to hand itself over, the commit goes on.</summary>
      public class when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         bool _theSecondHadStartedBeforeTheCommitWentOn;

         public when_another_instance_that_hands_over_starts_while_a_unit_of_work_of_the_first_changing_the_vocab_commits() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var committing = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
            var unitOfWork = Task.RunOnDedicatedThreadAsync(() => TheFirst.ChangeTheMeaning(VocabId, "to eat", whilePreparingTheCommit: () => committing.AwaitPassThrough()));
            Task starting = Task.CompletedTask;
            try
            {
               await committing.AwaitQueueLengthEqualToAsync(1);
               starting = _theSecond.Endpoint.StartAsync();
               await TheFirst.Endpoint.PollAwaitAsync(it => !it.IsRunning, timeout: WaitTimeout.Seconds(10));
               _theSecondHadStartedBeforeTheCommitWentOn = starting.IsCompleted;
            }
            finally
            {
               committing.Open();
               await unitOfWork;
               await starting;
            }
         }

         [PCT] public void the_second_has_not_started_while_the_firsts_store_is_still_writing() => _theSecondHadStartedBeforeTheCommitWentOn.Must().BeFalse();

         [PCT] public void the_seconds_first_load_when_claimed_reads_the_meaning_the_unit_of_work_committed() => _theSecond.MeaningReadWhenClaimed.Must().Be("to eat");
      }
   }

   public class that_does_not_hand_over_between_processes() : Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(theFirstHandsOverWaitingAtMost: null)
   {
      public class when_another_instance_that_hands_over_waiting_a_second_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         EndpointAlreadyRunningInAnotherProcessException _refusal = null!;

         public when_another_instance_that_hands_over_waiting_a_second_starts() => _theSecond = AnotherInstance(WaitTimeout.Seconds(1));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _refusal = (await InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>()).Which;
         }

         [PCT] public void the_seconds_start_fails_saying_the_process_running_the_endpoint_did_not_answer_its_ask() =>
            _refusal.Message.Must().Contain("is still running in another process, which didn't respond to this process's request to hand the endpoint over");

         [PCT] public void the_refusal_names_the_process_running_the_endpoint() =>
            _refusal.Message.Must().Contain($"held for running the endpoint {nameof(VocabKeeper)}, by process {Environment.ProcessId}");

         [PCT] public void the_refusal_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _refusal.Message.Must().Contain($"its process lock in the domain database {TheDomainDatabase.GetDatabaseDescription()} is still held for running the endpoint");

         [PCT] public void the_refusal_says_only_a_process_declaring_the_hand_over_answers() =>
            _refusal.Message.Must().Contain($"responds only if it declares {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.EnableProcessHandover)}");

         [PCT] public void the_first_runs_on() => TheFirst.Endpoint.IsRunning.Must().BeTrue();

         ///<summary>The first is disposed, which releases the endpoint, and a third instance, which hands over between processes, then claims it<br/>
         /// at once, and watches for an ask. A second and a half, three of its looks for an ask, pass.</summary>
         public class and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts : when_another_instance_that_hands_over_waiting_a_second_starts
         {
            readonly VocabKeeperInstance _theThird;

            public and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts() => _theThird = AnotherInstance(WaitTimeout.Seconds(30));

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await TheFirst.DisposeAsync();
               await _theThird.Endpoint.StartAsync();
               await Task.Delay(TimeSpan.FromSeconds(1.5));
            }

            [PCT] public void the_third_runs_on_since_the_second_asked_no_longer_once_it_gave_up() => _theThird.Endpoint.IsRunning.Must().BeTrue();
         }
      }

      ///<summary>The first is stopped, and another instance, which doesn't hand over either, then starts.</summary>
      public class when_the_first_is_stopped_and_another_instance_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         EndpointAlreadyRunningInAnotherProcessException _theSecondsRefusal = null!;

         public when_the_first_is_stopped_and_another_instance_starts() => _theSecond = AnotherInstance(handOverWaitingAtMost: null);

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await TheFirst.Endpoint.StopAsync();
            _theSecondsRefusal = (await InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>()).Which;
         }

         [PCT] public void the_seconds_start_is_refused_naming_the_first_as_the_process_running_the_endpoint() =>
            _theSecondsRefusal.Message.Must().Contain($"held for running the endpoint {nameof(VocabKeeper)}, by process {Environment.ProcessId}");

         [PCT] public void the_seconds_refusal_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _theSecondsRefusal.Message.Must().Contain($"its process lock in the domain database {TheDomainDatabase.GetDatabaseDescription()} is held for running the endpoint");

         ///<summary>The first is then disposed, and a third instance, which doesn't hand over either, starts.</summary>
         public class and_the_first_is_then_disposed_and_a_third_instance_starts : when_the_first_is_stopped_and_another_instance_starts
         {
            readonly VocabKeeperInstance _theThird;

            public and_the_first_is_then_disposed_and_a_third_instance_starts() => _theThird = AnotherInstance(handOverWaitingAtMost: null);

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await TheFirst.DisposeAsync();
               await _theThird.Endpoint.StartAsync();
            }

            [PCT] public void the_third_runs() => _theThird.Endpoint.IsRunning.Must().BeTrue();

            [PCT] public void the_thirds_first_load_when_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
               _theThird.QuestionReadWhenClaimed.Must().Be("taberu");
         }
      }

      ///<summary>Another instance that hands over, waiting a minute, starts, and asks the first to hand the endpoint over. While it still asks, a<br/>
      /// third instance that hands over, waiting two seconds, starts, and its clock is advanced past those two seconds. Then the second's is<br/>
      /// advanced past its minute.</summary>
      public class when_another_instance_that_hands_over_asks_and_a_third_that_hands_over_waiting_two_seconds_starts_while_it_asks : that_does_not_hand_over_between_processes
      {
         static readonly TimeSpan TheSecondsWait = TimeSpan.FromMinutes(1);
         static readonly TimeSpan TheThirdsWait = TimeSpan.FromSeconds(2);

         ///<summary>How often the keepalive of a held lock pings its session: the second's ask is held as a lock is, so the keepalive's first wait<br/>
         /// begins on the second's clock as the second begins to ask.</summary>
         static readonly TimeSpan TheKeepaliveInterval = TimeSpan.FromSeconds(30);

         readonly VocabKeeperInstance _theSecond;
         readonly VocabKeeperInstance _theThird;
         EndpointAlreadyRunningInAnotherProcessException _theThirdsRefusal = null!;

         public when_another_instance_that_hands_over_asks_and_a_third_that_hands_over_waiting_two_seconds_starts_while_it_asks()
         {
            _theSecond = AnotherInstance(new WaitTimeout(TheSecondsWait));
            _theThird = AnotherInstance(new WaitTimeout(TheThirdsWait));
         }

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var theSecondAsks = _theSecond.Clock.AwaitTimerCreationAsync(TheKeepaliveInterval);
            var theSecondsStart = InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await theSecondAsks.WaitAsync(TimeSpan.FromSeconds(30));
            var theThirdsStart = InvokingAsync(() => _theThird.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
            await _theThird.Clock.AdvanceUntilCompletedAsync(theThirdsStart, TheThirdsWait);
            _theThirdsRefusal = (await theThirdsStart).Which;
            _theSecond.Clock.Advance(TheSecondsWait);
            await theSecondsStart;
         }

         [PCT] public void the_thirds_start_fails_saying_it_never_asked_since_another_process_asked_all_the_two_seconds_it_waited() =>
            _theThirdsRefusal.Message.Must().Contain("which this process never requested to hand the endpoint over: another process requested it all the 2 seconds this one waits");

         [PCT] public void the_thirds_refusal_names_the_process_running_the_endpoint() =>
            _theThirdsRefusal.Message.Must().Contain($"held for running the endpoint {nameof(VocabKeeper)}, by process {Environment.ProcessId}");

         [PCT] public void the_thirds_refusal_names_the_domain_database_holding_the_endpoints_process_lock_and_its_server_as_a_connection_to_it_names_them() =>
            _theThirdsRefusal.Message.Must().Contain($"Its process lock in the domain database {TheDomainDatabase.GetDatabaseDescription()} is held for running the endpoint");
      }
   }
}
