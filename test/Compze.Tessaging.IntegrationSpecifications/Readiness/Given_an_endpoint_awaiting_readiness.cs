using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Readiness;

///<summary>Readiness — the explicit awaitable: an application awaits, at a moment of its own choosing, "complete when this<br/>
/// endpoint can reach handlers for these types" (<see cref="IEndpoint.AwaitReadinessAsync"/>), front-loading the startup<br/>
/// discovery wait that a waiting send would otherwise make the first unlucky caller pay. A handler is reachable when the<br/>
/// endpoint itself serves the type, or when a send of the type would proceed without waiting; a readiness timeout throws<br/>
/// <see cref="EndpointNotReadyException"/> naming every type still unavailable<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
public class Given_an_endpoint_awaiting_readiness : UniversalTestBase
{
   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _awaitingEndpoint;

   public Given_an_endpoint_awaiting_readiness()
   {
      _host = MatrixEndpointHost.Create();
      _awaitingEndpoint = _host.RegisterEndpoint(new AwaitingEndpointDeclaration());
   }

   class AwaitingEndpointDeclaration : ExactlyOnceEndpointDeclaration<AwaitingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Awaiting";
      public static EndpointId Id => new(Guid.Parse("C5D91E37-8A46-4B02-9F58-1E74A6C0D823"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      //The endpoint registers handlers for both types checked for readiness.
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((MyExactlyOnceTommand _) => Task.CompletedTask);

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((MyTuery _) => new MyTueryResult());
   }

   class LateHandlerEndpointDeclaration : ExactlyOnceEndpointDeclaration<LateHandlerEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "LateHandler";
      public static EndpointId Id => new(Guid.Parse("7B30F8C2-46D5-4E19-A8B7-5C92E1D46F30"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((LateEndpointExactlyOnceTommand _) => Task.CompletedTask);

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((LateEndpointTuery _) => new MyTueryResult());
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task readiness_awaited_before_the_serving_endpoint_exists_completes_when_it_is_discovered()
   {
      //The await begins now: no discovered endpoint serves either type - the serving endpoint does not even exist yet.
      var readinessTask = _awaitingEndpoint.AwaitReadinessAsync(
         ReadinessTypes.From(typeof(LateEndpointExactlyOnceTommand), typeof(LateEndpointTuery)));

      await StartLateHandlerEndpointAsync();

      await readinessTask;
   }

   [PCT] public async Task readiness_for_types_in_the_endpoints_own_handler_map_completes_without_any_other_endpoint() =>
      //The short timeout would expire if readiness ignored the endpoint's own handler map.
      await _awaitingEndpoint.AwaitReadinessAsync(ReadinessTypes.From(typeof(MyExactlyOnceTommand), typeof(MyTuery)), timeout: TimeSpan.FromMilliseconds(100));

   [PCT] public async Task readiness_timeout_throws_naming_every_type_still_unavailable()
   {
      var message = (await InvokingAsync(() => _awaitingEndpoint.AwaitReadinessAsync(
                        ReadinessTypes.From(typeof(LateEndpointExactlyOnceTommand), typeof(LateEndpointTuery)),
                        timeout: TimeSpan.FromMilliseconds(100)))
                    .Must().ThrowAsync<EndpointNotReadyException>()).Which.Message;

      message.Must().Contain(nameof(LateEndpointExactlyOnceTommand));
      message.Must().Contain(nameof(LateEndpointTuery));
      message.Must().Contain("nothing this endpoint has ever discovered serves it");
   }

   [PCT] public async Task readiness_that_waits_for_a_tommands_handler_fails_when_the_endpoint_stops_without_waiting_out_its_timeout() =>
      await AssertStopEndsWaitForReadinessAsync(typeof(LateEndpointExactlyOnceTommand));

   [PCT] public async Task readiness_that_waits_for_a_tueries_handler_fails_when_the_endpoint_stops_without_waiting_out_its_timeout() =>
      await AssertStopEndsWaitForReadinessAsync(typeof(LateEndpointTuery));

   async Task AssertStopEndsWaitForReadinessAsync(Type awaitedType)
   {
      var readinessTask = _awaitingEndpoint.AwaitReadinessAsync(ReadinessTypes.From(awaitedType), timeout: TimeSpan.FromHours(1));

      await _awaitingEndpoint.StopAsync();

      await InvokingAsync(() => readinessTask.WaitAsync(TimeSpan.FromSeconds(30))).Must().ThrowAsync<InvalidOperationException>();
   }

   ///<summary>Composes and starts the endpoint serving the late-handled types — after the host's phase barrier already ran,<br/>
   /// so the specification drives the late endpoint's own lifecycle phases: the same phases, in the same order. Its<br/>
   /// announcement is what the readiness await is spent waiting for.</summary>
   async Task StartLateHandlerEndpointAsync()
   {
      var lateHandlerEndpoint = _host.RegisterEndpoint(new LateHandlerEndpointDeclaration());
      await lateHandlerEndpoint.StartAsync();
   }
}

public class LateEndpointTuery : Remotable.NonTransactional.Tueries.Tuery<MyTueryResult>;
