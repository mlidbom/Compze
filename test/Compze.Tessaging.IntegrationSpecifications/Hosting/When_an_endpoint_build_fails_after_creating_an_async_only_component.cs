using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.IntegrationSpecifications.Hosting;

public class When_an_endpoint_build_fails_after_creating_an_async_only_component : UniversalTestBase
{
   [PCT] public async Task the_build_error_reaches_the_caller_before_cleanup_finishes_and_the_component_is_disposed()
   {
      var gate = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
      var disposed = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var declaration = new FailingDeclaration(gate, disposed);
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      var failure = Invoking(() => declaration.Build(builder, MatrixBestEffortEnvironment.WithoutTopology()))
                   .Must().Throw<Exception>().Which;
      try
      {
         failure.GetBaseException().Message.Must().Contain("Clock construction failed");
         await gate.AwaitQueueLengthEqualToAsync(1);
      }
      finally { gate.Open(); }

      await disposed.AwaitPassedThroughCountEqualToAsync(1);
   }

   sealed class FailingDeclaration(IThreadGate gate, IThreadGate disposed) : BestEffortEndpointDeclaration<FailingDeclaration>, IEndpointIdentity
   {
      readonly IThreadGate _gate = gate;
      readonly IThreadGate _disposed = disposed;
      public static string Name => "FailingClock";
      public static EndpointId Id { get; } = new(Guid.Parse("DF55614D-C50C-496C-8660-49D98BB12A69"));

      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireIntegrationSpecificationTypeMappings()
                  .Register(Singleton.For<ClockDependency>().CreatedBy(() => new ClockDependency(_gate, _disposed)),
                            Singleton.For<TimeProvider>().CreatedBy(TimeProvider (ClockDependency _) => throw new InvalidOperationException("Clock construction failed")));
   }

   sealed class ClockDependency(IThreadGate gate, IThreadGate disposed) : IAsyncDisposable
   {
      readonly IThreadGate _gate = gate;
      readonly IThreadGate _disposed = disposed;

      public async ValueTask DisposeAsync()
      {
         await _gate.AwaitPassThroughAsync();
         await _disposed.AwaitPassThroughAsync();
      }
   }
}
