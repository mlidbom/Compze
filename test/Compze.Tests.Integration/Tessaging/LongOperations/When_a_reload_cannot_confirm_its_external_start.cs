using System.Collections.Concurrent;
using Compze.Abstractions;
using Compze.Abstractions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public class When_a_reload_cannot_confirm_its_external_start : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   static readonly DateTime StartTime = new(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc);
   readonly ManualUtcTimeSource _clock = new(StartTime);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer()).Build();
   readonly EntityId _reload = EntityId.New();
   readonly TaskCompletionSource _stopped = Signal();
   readonly TaskCompletionSource _resumedStepEntered = Signal();
   readonly TaskCompletionSource _confirmReceipt = Signal();
   readonly TaskCompletionSource<TommandAttemptId> _confirmedReceipt = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly ConcurrentDictionary<TessageId, TaskCompletionSource> _deadlines = new();
   readonly Dictionary<EntityId, TommandAttemptId> _receiptsForStartsAcceptedByTheHost = [];
   bool _expectTerminalFailure;
   TestingEndpointHost _host = null!;
   IScopeFactory _scopes = null!;

   static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

   protected override async Task InitializeAsyncInternal()
   {
      _host = CurrentTestsEndpointHost.CreateWithOneConnectionPerServerDatabase(_root);
      _scopes = _host.RegisterEndpoint(new Worker(this)).ServiceLocator.Resolve<IScopeFactory>();
      await _host.StartAsync();
   }

   [PCT] public async Task it_stops_resumes_with_a_new_tommand_and_ignores_each_deadline_once_its_step_has_moved_on()
   {
      var original = new StartForReload(_reload);
      await BeginReloadAsync(original, StartTime.AddMinutes(1));
      await _stopped.Task.WaitAsync(Patience);
      _expectTerminalFailure = true;
      ReloadState().Must().Be((Reload.Stage.NeedsAttention, 2));

      var resumed = new StartForReload(_reload);
      resumed.Id.Must().NotBe(original.Id);
      await ResumeReloadAsync(resumed, StartTime.AddMinutes(2));
      await _resumedStepEntered.Task.WaitAsync(Patience);
      _clock.UtcNow = StartTime.AddMinutes(1);
      await _deadlines[original.Id].Task.WaitAsync(Patience);
      ReloadState().Must().Be((Reload.Stage.AwaitingStart, 3));

      _confirmReceipt.TrySetResult();
      var receipt = await _confirmedReceipt.Task.WaitAsync(Patience);
      (receipt.TommandId, receipt.Number).Must().Be((original.Id, 1));
      _clock.UtcNow = StartTime.AddMinutes(2);
      await _deadlines[resumed.Id].Task.WaitAsync(Patience);
      ReloadState().Must().Be((Reload.Stage.Completed, 4));
      _receiptsForStartsAcceptedByTheHost.Keys.ToArray().Must().SequenceEqual([_reload]);
   }

   Task BeginReloadAsync(StartForReload step, DateTime deadline) => _scopes.ExecuteUnitOfWorkAsync(scope =>
   {
      scope.TaggregateStoreUpdater().Add(Reload.Begin(step.Reload, step.Id));
      return SendStepAndScheduleItsDeadlineAsync(scope, step, deadline);
   });

   Task ResumeReloadAsync(StartForReload step, DateTime deadline) => _scopes.ExecuteUnitOfWorkAsync(async scope =>
   {
      (await scope.TaggregateStoreUpdater().GetForUpdateAsync<Reload>(step.Reload)).Resume(step.Id);
      await SendStepAndScheduleItsDeadlineAsync(scope, step, deadline);
   });

   async Task SendStepAndScheduleItsDeadlineAsync(IUnitOfWorkResolver scope, StartForReload step, DateTime deadline)
   {
      _deadlines[step.Id] = Signal();
      await scope.Resolve<IUnitOfWorkTommandSender>().SendAsync(step);
      await scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAtAsync(new ReloadStartTevent.DeadlineElapsed(step.Reload, step.Id), deadline);
   }

   (Reload.Stage Stage, int Version) ReloadState() => _scopes.ExecuteUnitOfWork(scope =>
   {
      var reload = scope.TaggregateStoreUpdater().GetForUpdate<Reload>(_reload);
      return (reload.Current, reload.Version);
   });

   async Task<TommandHandlerResult> StartOutsideAsync(StartForReload step, ITommandAttempt attempt)
   {
      if(_receiptsForStartsAcceptedByTheHost.TryAdd(step.Reload, attempt.Id))
         throw new IOException("The host accepted the start but its confirmation was lost.");
      _resumedStepEntered.TrySetResult();
      await _confirmReceipt.Task.WaitAsync(Patience);
      return new TommandHandlerResult(new ReloadStartTevent.Confirmed(step.Reload, step.Id, _receiptsForStartsAcceptedByTheHost[step.Reload]));
   }

   void Receive(IReloadStartTevent tevent, IUnitOfWorkResolver scope)
   {
      var reload = scope.TaggregateStoreUpdater().GetForUpdate<Reload>(tevent.Reload);
      switch(tevent)
      {
         case ReloadStartTevent.Confirmed confirmed:
            reload.CompleteIfAwaiting(confirmed.Start);
            scope.OnCommittedSuccessfully(() => _confirmedReceipt.TrySetResult(confirmed.Receipt));
            break;
         case ReloadStartTevent.Unconfirmed unconfirmed:
            reload.StopIfAwaiting(unconfirmed.Start);
            scope.OnCommittedSuccessfully(() => _stopped.TrySetResult());
            break;
         case ReloadStartTevent.DeadlineElapsed deadline:
            reload.StopIfAwaiting(deadline.Start);
            scope.OnCommittedSuccessfully(() => _deadlines[deadline.Start].TrySetResult());
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(tevent));
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      _confirmReceipt.TrySetResult();
      try
      {
         if(_expectTerminalFailure)
         {
            var failure = (await InvokingAsync(() => _host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>()).Which;
            failure.Flatten().InnerExceptions.Select(it => it.Message).ToArray().Must().SequenceEqual(["The host accepted the start but its confirmation was lost."]);
         }
         else await _host.DisposeAsync();
      }
      finally { await _root.DisposeAsync(); }
   }

   sealed class Worker(When_a_reload_cannot_confirm_its_external_start scenario) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly When_a_reload_cannot_confirm_its_external_start _scenario = scenario;
      public static string Name => "ReloadWorker";
      public static EndpointId Id { get; } = new(Guid.Parse("ef070cf7-c508-4b79-8174-e1e4664012c1"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         endpoint.UseInboxTimeSource(_scenario._clock);
         endpoint.Registrar.TeventStore(store => store.Taggregate<Reload>());
      }
      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<StartForReload, ITommandAttempt>(_scenario.StartOutsideAsync, new TommandExecutionPolicy<StartForReload>
         {
            MaximumConcurrentTries = 1, CancelTryAfter = TimeSpan.FromMinutes(5), RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero),
            OnGivingUp = (step, _) => new TommandHandlerResult(new ReloadStartTevent.Unconfirmed(step.Reload, step.Id))
         });
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent<IReloadStartTevent>(_scenario.Receive);
   }
}
