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

namespace Compze.Tests.Integration.Hosting;

public class When_an_endpoint_build_fails_after_creating_an_async_only_component : UniversalTestBase
{
   [PCT] public async Task the_build_error_reaches_the_caller_before_cleanup_finishes_and_the_cleanup_failure_is_available_separately()
   {
      var gate = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
      var declaration = new FailingDeclaration(gate);
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      var failure = Invoking(() => declaration.Build(builder, CurrentTestsBestEffortEnvironment.DeclaringNoTopology()))
                   .Must().Throw<Exception>().Which;
      try
      {
         failure.GetBaseException().Message.Must().Contain("Clock construction failed");
         await gate.AwaitQueueLengthEqualToAsync(1);
      }
      finally { gate.Open(); }

      var cleanup = (Task)failure.Data["Compze.Tessaging.EndpointBuilder.DisposeAfterFailedBuildAsync"]!;
      (await InvokingAsync(() => cleanup).Must().ThrowAsync<Exception>()).Which.GetBaseException().Message.Must().Contain("Cleanup failed");
   }

   sealed class FailingDeclaration(IThreadGate gate) : BestEffortEndpointDeclaration<FailingDeclaration>, IEndpointIdentity
   {
      readonly IThreadGate _gate = gate;
      public static string Name => "FailingClock";
      public static EndpointId Id { get; } = new(Guid.Parse("DF55614D-C50C-496C-8660-49D98BB12A69"));

      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireIntegrationTestTypeMappings()
                  .Register(Singleton.For<ClockDependency>().CreatedBy(() => new ClockDependency(_gate)),
                            Singleton.For<TimeProvider>().CreatedBy(TimeProvider (ClockDependency _) => throw new InvalidOperationException("Clock construction failed")));
   }

   sealed class ClockDependency(IThreadGate gate) : IAsyncDisposable
   {
      readonly IThreadGate _gate = gate;

      public async ValueTask DisposeAsync()
      {
         await _gate.AwaitPassThroughAsync();
         throw new InvalidOperationException("Cleanup failed");
      }
   }
}
