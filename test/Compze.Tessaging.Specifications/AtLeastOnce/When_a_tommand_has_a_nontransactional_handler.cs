using System.Collections.Concurrent;
using System.Transactions;
using Compze.Abstractions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

public class When_a_tommand_has_a_nontransactional_handler : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   static readonly DateTime Start = new(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc);
   readonly ManualUtcTimeSource _clock = new(Start);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer()).Build();
   readonly ConcurrentQueue<(int Step, int Try, int? Previous)> _tries = new();
   readonly ConcurrentQueue<int> _remoteResults = new();
   readonly ConcurrentQueue<int> _beginsRecords = new();
   readonly ConcurrentDictionary<int, TaskCompletionSource> _seen = new();
   readonly TaskCompletionSource _release = NewSignal();
   readonly TaskCompletionSource _tryFailed = NewSignal();
   readonly TaskCompletionSource _syncRan = NewSignal();
   readonly TaskCompletionSource _attemptCancelled = NewSignal();
   bool _syncRanOnPool;
   bool _loseCompletionReply;
   bool _gateOutsideWork;
   bool _failFirstTry;
   bool _waitForStop;
   bool _ignoreTimeoutUntilReleased;
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _worker = null!;
   ExactlyOnceEndpoint _sender = null!;

   static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
   TaskCompletionSource Seen(int number) => _seen.GetOrAdd(number, _ => NewSignal());

   protected override Task InitializeAsyncInternal() => StartHostAsync();
   async Task StartHostAsync()
   {
      _host = CurrentTestsEndpointHost.CreateWithOneConnectionPerServerDatabase(_root);
      _sender = _host.RegisterEndpoint(new Sender(this));
      _worker = _host.RegisterEndpoint(new Worker(this));
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _release.TrySetResult();
      try { if(_host != null) await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   Task Send(IAtLeastOnceTommand tommand) => _sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);
   Task Await(int signal) => Seen(signal).Task.WaitAsync(Patience);

   [PCT] public async Task two_gated_tries_commit_independent_records_on_one_connection_while_other_registrations_and_ordinary_work_progress()
   {
      _gateOutsideWork = true;
      await Send(new OutsideStep(1));
      await Send(new OutsideStep(2));
      await Send(new OutsideStep(3));
      await Await(-1);
      await Await(-2);
      await Send(new NumberedExactlyOnceTommand(10));
      await Await(10);
      await Send(new SynchronousOutsideStep());
      await _syncRan.Task.WaitAsync(Patience);
      _tries.Select(it => it.Step).Order().ToArray().Must().SequenceEqual([1, 2]);
      _beginsRecords.Order().ToArray().Must().SequenceEqual([1, 2]);
      _syncRanOnPool.Must().BeFalse();
      _release.TrySetResult();
      await Await(1);
      await Await(2);
      await Await(3);
      _remoteResults.Order().ToArray().Must().SequenceEqual([1, 2, 3]);
   }

   [PCT] public async Task a_durable_retry_waits_for_the_failed_trys_deadline_across_a_restart_and_commits_one_result()
   {
      _failFirstTry = true;
      await Send(new OutsideStep(4));
      await _tryFailed.Task.WaitAsync(Patience);
      //The policy decision may still be committing. The next process can finish it from the recorded failure.
      await _host!.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
      await StartHostAsync();
      _clock.UtcNow = Start.AddMinutes(1).AddTicks(-10);
      await Send(new NumberedExactlyOnceTommand(10));
      await Await(10);
      _tries.ToArray().Must().SequenceEqual([(4, 1, (int?)null)]);
      _clock.UtcNow = Start.AddMinutes(1);
      await Await(4);
      _tries.ToArray().Must().SequenceEqual([(4, 1, (int?)null), (4, 2, (int?)null)]);
      _remoteResults.ToArray().Must().SequenceEqual([4]);
   }

   [PCT] public async Task an_endpoint_stop_preserves_the_unfinished_try_and_a_new_process_gets_its_full_time_without_a_failed_try()
   {
      _waitForStop = true;
      await Send(new OutsideStep(5));
      await Await(-5);
      _clock.UtcNow = Start.AddMinutes(2).AddSeconds(-1);
      var stopping = _worker.StopAsync();
      await _attemptCancelled.Task.WaitAsync(Patience);
      _clock.UtcNow = Start.AddDays(1); //The old try is still in cancellation cleanup.
      _release.TrySetResult();
      await stopping;
      await _host!.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
      _clock.UtcNow = Start.AddDays(1);
      _waitForStop = false;
      await StartHostAsync();
      await Await(5);
      _tries.ToArray().Must().SequenceEqual([(5, 1, (int?)null), (5, 2, (int?)1)]);
      _tryFailed.Task.IsCompleted.Must().BeFalse();
   }

   [PCT] public async Task losing_the_completion_reply_after_commit_neither_runs_the_outside_step_again_nor_duplicates_its_result()
   {
      _loseCompletionReply = true;
      await _worker.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new OutsideStep(7));
      await Await(7);
      await _host!.DisposeAsync();
      _tries.ToArray().Must().SequenceEqual([(7, 1, (int?)null)]);
      _remoteResults.ToArray().Must().SequenceEqual([7]);
   }

   [PCT] public async Task timeout_cancels_the_try_and_its_late_success_is_discarded_after_it_returns()
   {
      _ignoreTimeoutUntilReleased = true;
      await Send(new OutsideStep(6));
      await Await(-6);
      _clock.UtcNow = Start.AddMinutes(2);
      await _attemptCancelled.Task.WaitAsync(Patience);
      await _tryFailed.Task.WaitAsync(Patience);
      _remoteResults.ToArray().Must().BeEmpty();
      _release.TrySetResult();
      await Await(106);
      var failures = await _worker.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages);
      failures.FailedTessages.Single().FailedTries.Must().Be(1);
      failures.FailedTessages.Single().Retry.Must().BeNull();
      _remoteResults.ToArray().Must().SequenceEqual([106]);
      //The testing host reports the failed terminal tommand on disposal.
      var host = _host!;
      _host = null;
      await MustActions.InvokingAsync(() => host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>();
   }

   internal async Task<TommandHandlerResult> RunAsync(OutsideStep step, ITommandAttempt attempt)
   {
      Transaction.Current.Must().BeNull();
      _tries.Enqueue((step.Number, attempt.Id.Number, attempt.PreviousAttemptWithoutOutcome?.Number));
      await attempt.RecordAtOnceAsync(new RecordBeginning(step.Number));
      using var cancel = attempt.CancellationToken.Register(() => _attemptCancelled.TrySetResult());
      if(_waitForStop)
      {
         try { await Task.Delay(Timeout.InfiniteTimeSpan, attempt.CancellationToken); }
         finally { await _release.Task.WaitAsync(Patience); }
      }
      if(_gateOutsideWork || _ignoreTimeoutUntilReleased) await _release.Task.WaitAsync(Patience);
      if(_failFirstTry && attempt.Id.Number == 1) throw new InvalidOperationException("The first try failed.");
      return new TommandHandlerResult(new NumberedExactlyOnceTevent(step.Number));
   }

   internal TommandHandlerResult RunOnTheCallingThread(SynchronousOutsideStep step)
   {
      Transaction.Current.Must().BeNull();
      _syncRanOnPool = Thread.CurrentThread.IsThreadPoolThread;
      _syncRan.TrySetResult();
      return new TommandHandlerResult();
   }

   sealed class LoseCompletionReplyOnDisposal : IDisposable
   {
      public void Dispose() => throw new IOException("The handling scope lost its reply after committing.");
   }

   sealed class RecordBeginning(int number) : IStrictlyLocalTommand
   {
      internal int Number { get; } = number;
   }

   sealed class RetryOnce : IRetryPolicy<OutsideStep>
   {
      public ITommandRetryDecision AfterFailure(OutsideStep tommand, IFailedTommandAttempt failedTry) =>
         failedTry.FailedTries == 1 && !failedTry.TimedOut ? ITommandRetryDecision.RetryAfter(TimeSpan.FromMinutes(1)) : ITommandRetryDecision.GiveUp;
   }

   sealed class Worker(When_a_tommand_has_a_nontransactional_handler scenario) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      public static string Name => "OutsideSteps";
      public static EndpointId Id { get; } = new(Guid.Parse("09f7d8f6-6cb2-4775-a87c-cb751ba9e3f2"));
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.UseInboxTimeSource(scenario._clock);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings()
         .Register(Scoped.For<LoseCompletionReplyOnDisposal>().CreatedBy(() => new LoseCompletionReplyOnDisposal()));
      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<OutsideStep, ITommandAttempt>(scenario.RunAsync, new TommandExecutionPolicy<OutsideStep>
         {
            CancelTryAfter = TimeSpan.FromMinutes(2), MaximumConcurrentTries = 2, RetryPolicy = new RetryOnce(),
            OnGivingUp = (step, _) => new TommandHandlerResult(new NumberedExactlyOnceTevent(step.Number + 100))
         }).ForTommand<SynchronousOutsideStep>(scenario.RunOnTheCallingThread, new TommandExecutionPolicy<SynchronousOutsideStep>
         {
            CancelTryAfter = TimeSpan.FromMinutes(2), MaximumConcurrentTries = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand((NumberedExactlyOnceTommand step, IUnitOfWorkResolver scope) =>
            scope.OnCommittedSuccessfully(() => scenario.Seen(step.Number).TrySetResult()));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar registrar) =>
         registrar.ForTevent((INumberedExactlyOnceTevent result, IUnitOfWorkResolver scope) =>
         {
            if(scenario._loseCompletionReply && result.Number == 7) _ = scope.Resolve<LoseCompletionReplyOnDisposal>();
         });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar registrar) =>
         registrar.ForTommand((RecordBeginning record, IUnitOfWorkTeventPublisher publisher) =>
            publisher.PublishAsync(new NumberedExactlyOnceTevent(-record.Number)));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar registrar) =>
         registrar.ForTevent((ITessageTryFailed _, IScopeResolver _) => { scenario._tryFailed.TrySetResult(); return Task.CompletedTask; });
   }

   sealed class Sender(When_a_tommand_has_a_nontransactional_handler scenario) : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "OutsideStepSender";
      public static EndpointId Id { get; } = new(Guid.Parse("936c3d6c-5e76-458a-a3f2-4c7bd391ca57"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar registrar) =>
         registrar.ForTevent((INumberedExactlyOnceTevent result, IUnitOfWorkResolver scope) => scope.OnCommittedSuccessfully(() =>
         {
            if(result.Number < 0) scenario._beginsRecords.Enqueue(-result.Number);
            else scenario._remoteResults.Enqueue(result.Number);
            scenario.Seen(result.Number).TrySetResult();
         }));
   }
}
