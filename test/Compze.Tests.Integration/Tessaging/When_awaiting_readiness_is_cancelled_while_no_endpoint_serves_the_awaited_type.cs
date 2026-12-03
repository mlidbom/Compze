using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging;

///<summary>The caller's token ends a wait for readiness (<see cref="IEndpoint.AwaitReadinessAsync"/>), as an orchestrator's<br/>
/// readiness probe that gives up does, and the endpoint goes on as it was.</summary>
public class When_awaiting_readiness_is_cancelled_while_no_endpoint_serves_the_awaited_type : UniversalTestBase
{
   static readonly TimeSpan PatienceFarLongerThanTheSpecification = TimeSpan.FromMinutes(5);
   static readonly TimeSpan Promptly = TimeSpan.FromSeconds(10);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _awaitingEndpoint;
   Task _cancelledWait = Task.CompletedTask;

   public When_awaiting_readiness_is_cancelled_while_no_endpoint_serves_the_awaited_type() => _awaitingEndpoint = _host.RegisterEndpoint(new AwaitingEndpoint());

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      using var cancellation = new CancellationTokenSource();
      _cancelledWait = _awaitingEndpoint.AwaitReadinessAsync(ReadinessTypes.These(typeof(MyTueryHandledOnlyByTheLateEndpoint)), cancellation.Token, PatienceFarLongerThanTheSpecification);
      await cancellation.CancelAsync();
      //The specifications assert on the wait's status, which shows a wait still running as well as one that ended.
      try { await _cancelledWait.WaitAsync(Promptly); }
      catch(Exception exception) when(exception is OperationCanceledException or TimeoutException) {}
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public void the_wait_ends_cancelled_long_before_its_patience_runs_out() => _cancelledWait.Status.Must().Be(TaskStatus.Canceled);

   [PCT] public void the_endpoint_goes_on_running() => _awaitingEndpoint.IsRunning.Must().BeTrue();

   [PCT] public async Task readiness_awaited_again_completes_once_an_endpoint_serving_the_type_starts()
   {
      var readiness = _awaitingEndpoint.AwaitReadinessAsync(ReadinessTypes.These(typeof(MyTueryHandledOnlyByTheLateEndpoint)));
      await _host.RegisterEndpoint(new ServingEndpoint()).StartAsync();
      await readiness.WaitAsync(Promptly);
   }

   class AwaitingEndpoint : ExactlyOnceEndpointDeclaration<AwaitingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(AwaitingEndpoint);
      public static EndpointId Id => new(Guid.Parse("0E5C4C2B-3F1A-4D3B-9B7E-6A0B7C9E2D11"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   class ServingEndpoint : ExactlyOnceEndpointDeclaration<ServingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(ServingEndpoint);
      public static EndpointId Id => new(Guid.Parse("5D8E2A47-91C3-4F06-B2D4-7E3A1C9F0B62"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((MyTueryHandledOnlyByTheLateEndpoint _) => new MyTueryResult());
   }
}
