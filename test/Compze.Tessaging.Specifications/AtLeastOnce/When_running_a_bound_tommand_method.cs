using System.Collections.Concurrent;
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
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

public class When_running_a_bound_tommand_method : UniversalTestBase
{
   static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   readonly ManualUtcTimeSource _clock = new(new DateTime(2045, 1, 1, 0, 0, 0, DateTimeKind.Utc));
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer()).Build();
   readonly IThreadGate _bodyGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
   readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _failed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<int> _committed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly ConcurrentQueue<int> _domainCalls = new();
   readonly ConcurrentQueue<TessageId> _participation = new();
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _worker = null!;
   IIndependentTommandSender _sender = null!;
   bool _advanceTimeDuringBinding;
   bool _bindingFails;
   bool _failCompletionOnce;
   bool _loseCommitReply;

   protected override async Task InitializeAsyncInternal()
   {
      _host = CurrentTestsEndpointHost.CreateWithOneConnectionPerServerDatabase(_root);
      _worker = _host.RegisterEndpoint(new Worker(this));
      await _host.StartAsync();
      _sender = _worker.ServiceLocator.Resolve<IIndependentTommandSender>();
   }

   [PCT] public async Task resolving_the_methods_dependencies_takes_none_of_its_execution_time()
   {
      _advanceTimeDuringBinding = true;
      _bodyGate.Open();
      await _sender.SendAsync(new OutsideStep(1));
      (await _committed.Task.WaitAsync(Patience)).Must().Be(1);
      _failed.Task.IsCompleted.Must().BeFalse();
   }

   [PCT] public async Task failure_to_resolve_a_dependency_stops_the_endpoint_without_running_the_method_or_its_retry_policy()
   {
      _bindingFails = true;
      _bodyGate.Open();
      await _sender.SendAsync(new OutsideStep(5));
      var stopped = await MustActions.InvokingAsync(() => _worker.Stopped.WaitAsync(Patience)).Must().ThrowAsync<Exception>();
      stopped.Which.ToString().Must().Contain("Cannot construct the outside method's dependency.");
      var host = _host!;
      _host = null;
      await MustActions.InvokingAsync(() => host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync()).Must().ThrowAsync<AggregateException>();
      _domainCalls.ToArray().Must().BeEmpty();
      _failed.Task.IsCompleted.Must().BeFalse();
      _committed.Task.IsCompleted.Must().BeFalse();
   }

   [PCT] public async Task timing_out_a_method_that_blocks_before_returning_its_task_records_the_failure_while_it_is_still_running()
   {
      await _sender.SendAsync(new OutsideStep(2));
      await _entered.Task.WaitAsync(Patience);
      _clock.UtcNow += Limit;
      await _failed.Task.WaitAsync(Patience);
      _committed.Task.IsCompleted.Must().BeFalse();
      _bodyGate.Open();
      (await _committed.Task.WaitAsync(Patience)).Must().Be(-2);
      var host = _host!;
      _host = null;
      await MustActions.InvokingAsync(() => host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>();
   }

   [PCT] public async Task a_rolled_back_completion_tries_its_original_result_again_without_repeating_the_outside_method()
   {
      _bodyGate.Open();
      _failCompletionOnce = true;
      await _sender.SendAsync(new OutsideStep(3));
      (await _committed.Task.WaitAsync(Patience)).Must().Be(3);
      _domainCalls.ToArray().Must().SequenceEqual([3]);
      _participation.Count.Must().Be(2);
      _participation.Distinct().Count().Must().Be(1);
      _failed.Task.IsCompleted.Must().BeFalse();
   }

   [PCT] public async Task a_lost_acknowledgement_of_a_committed_result_does_not_repeat_the_method_or_its_output()
   {
      _bodyGate.Open();
      _loseCommitReply = true;
      await _sender.SendAsync(new OutsideStep(4));
      (await _committed.Task.WaitAsync(Patience)).Must().Be(4);
      await _host!.DisposeAsync();
      _host = null;
      _domainCalls.ToArray().Must().SequenceEqual([4]);
      _participation.Count.Must().Be(1);
      _failed.Task.IsCompleted.Must().BeFalse();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _bodyGate.Open();
      try { if(_host != null) await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   sealed class BoundDependency(IThreadGate outsideWork)
   {
      readonly IThreadGate _outsideWork = outsideWork;
      internal TommandHandlerResult Perform(OutsideStep step)
      {
         _outsideWork.AwaitPassThrough();
         return new TommandHandlerResult(new NumberedExactlyOnceTevent(step.Number));
      }
   }

   sealed class LoseCommitReply : IDisposable
   {
      public void Dispose() => throw new IOException("The scope ended after commit.");
   }

   BoundDependency Bind()
   {
      if(_bindingFails) throw new InvalidOperationException("Cannot construct the outside method's dependency.");
      if(_advanceTimeDuringBinding) _clock.UtcNow += Limit + Limit;
      return new BoundDependency(_bodyGate);
   }

   Task<TommandHandlerResult> DomainMethod(OutsideStep step, BoundDependency dependency)
   {
      _domainCalls.Enqueue(step.Number);
      _entered.TrySetResult();
      return Task.FromResult(dependency.Perform(step));
   }

   void ReceiveResult(INumberedExactlyOnceTevent tevent, IUnitOfWorkResolver scope)
   {
      _participation.Enqueue(tevent.Id);
      if(_failCompletionOnce && _participation.Count == 1)
      {
         ((NumberedExactlyOnceTevent)tevent).Number = -1;
         throw new InvalidOperationException("Roll back the completion transaction after changing this instance.");
      }
      if(_loseCommitReply) scope.Resolve<LoseCommitReply>();
      scope.OnCommittedSuccessfully(() => _committed.TrySetResult(tevent.Number));
   }

   sealed class Worker(When_running_a_bound_tommand_method specification) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly When_running_a_bound_tommand_method _specification = specification;
      public static string Name => "BoundTommandMethods";
      public static EndpointId Id { get; } = new(Guid.Parse("01ed3da7-bd20-40d2-b998-431cda5ecb0d"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.UseInboxTimeSource(_specification._clock);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings()
         .Register(Scoped.For<BoundDependency>().CreatedBy(_specification.Bind), Scoped.For<LoseCommitReply>().CreatedBy(() => new LoseCommitReply()));

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<OutsideStep, BoundDependency>(_specification.DomainMethod, new TommandExecutionPolicy<OutsideStep>
         {
            CancelTryAfter = Limit, MaximumConcurrentTries = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero),
            OnGivingUp = (step, _) => new TommandHandlerResult(new NumberedExactlyOnceTevent(-step.Number))
         });

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar registrar) =>
         registrar.ForTevent<INumberedExactlyOnceTevent>(_specification.ReceiveResult);

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar registrar) =>
         registrar.ForTevent((ITessageTryFailed _, IScopeResolver _) => { _specification._failed.TrySetResult(); return Task.CompletedTask; });
   }
}
