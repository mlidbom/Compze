using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by a <see cref="KeyedStep"/>'s key sends itself steps of<br/>
/// two keys, A and B, in one unit of work: 1 of A, 2 of A, 3 of B, 4 of B and 5 of A. The handlers of the first of each key run, and<br/>
/// wait, while the others wait behind them. The endpoint then stops with a cancelled token, which cancels the active handling attempts, and<br/>
/// its next process, over the same database, handles the steps without waiting.</summary>
public class When_an_endpoint_that_partitions_its_handling_order_by_key_stops_with_steps_waiting_and_starts_again : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                  .Build();

   readonly ConcurrentQueue<KeyedStep> _handled = new();
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _endpoint = null!;
   volatile bool _blockHandlersUntilCancellation = true;

   ///<summary>Passed through once by each step handling attempt.</summary>
   IThreadGate HandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandlingAttemptsGate));

   ///<summary>Passed through once by each step handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var step in new[] { new KeyedStep(1, "A"), new KeyedStep(2, "A"), new KeyedStep(3, "B"), new KeyedStep(4, "B"), new KeyedStep(5, "A") })
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(step, CancellationToken.None);
      });
      await HandlingAttemptsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);

      await _endpoint.StopAsync(new CancellationToken(canceled: true));
      var host = _host!;
      _host = null;
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();

      _blockHandlersUntilCancellation = false;
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(5, timeout: HandlingTimeout);
   }

   [PCT] public void the_steps_of_key_A_are_handled_in_the_order_they_were_sent() => GetHandledStepNumbers("A").Must().SequenceEqual([1, 2, 5]);

   [PCT] public void the_steps_of_key_B_are_handled_in_the_order_they_were_sent() => GetHandledStepNumbers("B").Must().SequenceEqual([3, 4]);

   IReadOnlyList<int> GetHandledStepNumbers(string key) => [.. _handled.Where(it => it.Key == key).Select(it => it.Number)];

   async Task StartHostAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   async Task HandleAsync(KeyedStep step, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      await HandlingAttemptsGate.AwaitPassThroughAsync(CancellationToken.None);
      if(_blockHandlersUntilCancellation) await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);

      _handled.Enqueue(step);
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "PartitionsAcrossARestart";
      public static EndpointId Id => new(Guid.Parse("3F6A1C98-D25B-4E07-9B4F-C81E5A2D7063"));

      readonly When_an_endpoint_that_partitions_its_handling_order_by_key_stops_with_steps_waiting_and_starts_again _specification;
      internal TestEndpoint(When_an_endpoint_that_partitions_its_handling_order_by_key_stops_with_steps_waiting_and_starts_again specification) => _specification = specification;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.PartitionHandlingOrderBy(tessage => tessage is KeyedStep { Key: {} key } ? OrderingPartitionId.FromName(key) : null);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand<KeyedStep>(_specification.HandleAsync);
   }
}
