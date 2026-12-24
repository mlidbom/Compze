using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.AtLeastOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An application builds and starts a host inside a <see cref="TransactionScope"/> that suppresses the transaction, and ends the scope<br/>
/// while the host's endpoints run on. No transaction is ambient in such a scope, so the start isn't rejected.</summary>
///<remarks>.NET keeps a scope that has ended as the ambient one of what started inside it, if another scope inside it ends later: here,<br/>
/// one of the application's own. Reading the ambient transaction then throws, which beginning a unit of work does.</remarks>
public abstract class When_a_host_is_started_inside_a_scope_that_suppresses_the_transaction : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
   const string StartersAsyncLocalValue = "set by what starts the host";
   static readonly AsyncLocal<string?> StartersAsyncLocal = new();

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly IThreadGate _stepGate = IThreadGate.NewOpen(new WaitTimeout(TestTimeout), "a step handled");
   readonly TaskCompletionSource _innerScopeCanEnd = new(TaskCreationOptions.RunContinuationsAsynchronously);
   ExactlyOnceEndpoint _worker = null!;
   BestEffortEndpoint _bystander = null!;
   string? _asyncLocalInHandler;

   protected abstract Task StartHostInsideScopeAsync();

   protected override async Task InitializeAsyncInternal()
   {
      StartersAsyncLocal.Value = StartersAsyncLocalValue;
      await StartHostInsideScopeAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeWithoutAwaitingTessagesInFlightAsync();

   void RegisterEndpoints()
   {
      _worker = _host.RegisterEndpoint(new WorkerDeclaration(this));
      _bystander = _host.RegisterEndpoint(new BystanderDeclaration());
   }

   static TransactionScope NewSuppressingScope() => new(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

   async Task RunInnerScopeAsync()
   {
      using var innerScope = NewSuppressingScope();
      await _innerScopeCanEnd.Task;
      innerScope.Complete();
   }

   async Task AssertHandlesTwoTommandsAsync()
   {
      var sender = _worker.ServiceLocator.Resolve<IIndependentTommandSender>();
      await sender.SendAsync(new DeferredStep(1));
      await sender.SendAsync(new DeferredStep(2));
      await _stepGate.AwaitPassedThroughCountEqualToAsync(2);
   }

   void HandleStep()
   {
      _asyncLocalInHandler = StartersAsyncLocal.Value;
      _stepGate.AwaitPassThrough();
   }

   public class that_ends_before_another_scope_inside_it : When_a_host_is_started_inside_a_scope_that_suppresses_the_transaction
   {
      protected override async Task StartHostInsideScopeAsync()
      {
         Task innerScope;
         using(var scope = NewSuppressingScope())
         {
            RegisterEndpoints();
            await _host.StartAsync();
            innerScope = RunInnerScopeAsync();
            scope.Complete();
         }

         _innerScopeCanEnd.SetResult();
         await innerScope;
      }

      [PCT] public async Task its_endpoints_handle_tessages() => await AssertHandlesTwoTommandsAsync();

      [PCT] public async Task its_endpoints_handlers_see_the_async_local_values_of_what_started_it()
      {
         await AssertHandlesTwoTommandsAsync();
         _asyncLocalInHandler.Must().Be(StartersAsyncLocalValue);
      }

      [PCT] public async Task it_stops_its_other_endpoints_when_one_stops_on_a_fatal_failure()
      {
         await _worker.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new OutsideStep(1));
         await _host.AwaitFatalStopAsync(_worker, TestTimeout);
         await _bystander.Stopped.WaitAsync(TestTimeout);
      }
   }

   public class that_ends_without_awaiting_the_start : When_a_host_is_started_inside_a_scope_that_suppresses_the_transaction
   {
      protected override async Task StartHostInsideScopeAsync()
      {
         Task starting;
         using(var scope = NewSuppressingScope())
         {
            RegisterEndpoints();
            starting = _host.StartAsync();
            scope.Complete();
         }

         await starting;
      }

      [PCT] public async Task its_endpoints_handle_tessages() => await AssertHandlesTwoTommandsAsync();
   }

   sealed class WorkerDeclaration(When_a_host_is_started_inside_a_scope_that_suppresses_the_transaction specification) : ExactlyOnceEndpointDeclaration<WorkerDeclaration>, IEndpointIdentity
   {
      readonly When_a_host_is_started_inside_a_scope_that_suppresses_the_transaction _specification = specification;

      public static string Name => "Worker";
      public static EndpointId Id { get; } = new(Guid.Parse("4F8B2D61-C39A-4E07-B5D8-61A7E0F2943C"));
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle.ForTommand((DeferredStep _, IUnitOfWorkResolver _) =>
      {
         _specification.HandleStep();
         return Task.CompletedTask;
      });

      ///<summary>A failure to handle what a nontransactional handler returned is fatal to the endpoint.</summary>
      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar handle) => handle
         .ForTommand(_ => new TommandHandlerResult(new NumberedExactlyOnceTevent(1)), new TommandExecutionPolicy<OutsideStep>
          {
             HandlingAttemptTimeout = TimeSpan.FromMinutes(1), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
          });

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((INumberTevent.Published _, IUnitOfWorkResolver _) => throw new IntentionalHandlerFailureException(tommandNumber: 1, attemptNumber: 1));
   }

   sealed class BystanderDeclaration : BestEffortEndpointDeclaration<BystanderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Bystander";
      public static EndpointId Id { get; } = new(Guid.Parse("A1D7054E-82F6-4C3B-9E15-3B60C8D7F92A"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }
}
