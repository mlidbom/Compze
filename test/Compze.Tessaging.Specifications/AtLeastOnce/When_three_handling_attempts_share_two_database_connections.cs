using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>Two handling attempts finish their outside work while a third holds one connection in a local handler of its result.<br/>
/// Both must be able to commit on the remaining connection.</summary>
public class When_three_handling_attempts_share_two_database_connections : UniversalTestBase
{
   const int HeldInCompletion = 3;
   readonly IThreadGate _outsideWork = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
   readonly IThreadGate _localHandler = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
   readonly IAwaitableThreadShared<List<int>> _committed = IAwaitableThreadShared.New(new List<int>());

   [PCT] public async Task two_results_commit_while_the_third_results_local_handler_waits()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolWithConnectionLimitPerDatabase(2);
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      var worker = host.RegisterEndpoint(new Worker(this));
      await host.StartAsync();
      var sender = worker.ServiceLocator.Resolve<IIndependentTommandSender>();

      try
      {
         await sender.SendAsync(new OutsideStep(1));
         await sender.SendAsync(new OutsideStep(2));
         await _outsideWork.AwaitQueueLengthEqualToAsync(2);
         await sender.SendAsync(new OutsideStep(HeldInCompletion));
         await _localHandler.AwaitQueueLengthEqualToAsync(1);

         _outsideWork.Open();
         await _committed.AwaitAsync(it => it.Count == 2, timeout: WaitTimeout.Seconds(10));
         _committed.Read(it => it.Order().ToArray()).Must().SequenceEqual([1, 2]);
      }
      finally
      {
         _outsideWork.Open();
         _localHandler.Open();
      }

      await _committed.AwaitAsync(it => it.Count == 3, timeout: WaitTimeout.Seconds(10));
      _committed.Read(it => it.Last()).Must().Be(HeldInCompletion);
   }

   async Task<TommandHandlerResult> RunAsync(OutsideStep step)
   {
      if(step.Number != HeldInCompletion) await _outsideWork.AwaitPassThroughAsync();
      return new TommandHandlerResult(new NumberedExactlyOnceTevent(step.Number));
   }

   async Task ReceiveResultAsync(INumberTevent.Published result, IUnitOfWorkResolver scope)
   {
      if(result.Number == HeldInCompletion) await _localHandler.AwaitPassThroughAsync();
      scope.OnCommittedSuccessfully(() => _committed.Update(it => it.Add(result.Number)));
   }

   sealed class Worker(When_three_handling_attempts_share_two_database_connections specification) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly When_three_handling_attempts_share_two_database_connections _specification = specification;
      public static string Name => "ConcurrentCompletions";
      public static EndpointId Id { get; } = new(Guid.Parse("b1674821-9290-4ae6-89c3-437b06ba0f99"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand(_specification.RunAsync, new TommandExecutionPolicy<OutsideStep>
         {
            CancelHandlingAttemptAfter = TimeSpan.FromMinutes(1), MaximumConcurrentHandlingAttempts = 3, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
         });

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar registrar) =>
         registrar.ForTevent<INumberTevent.Published>(_specification.ReceiveResultAsync);
   }
}
