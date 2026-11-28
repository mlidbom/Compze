using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Underscore;
using static Compze.Must.MustActions;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.FatalFailures;

///<summary>A peer's advertisement names a type this endpoint has no type mapping for, so the endpoint can't remember the peer,<br/>
/// and the tevents it publishes would never reach it. That is a fatal failure (<see cref="IEndpoint.Stopped"/>): the<br/>
/// endpoint stops on its own, at once, rather than running on without the peer. The endpoint starts first, so that it meets<br/>
/// the peer in its reconciliation loop, once the peer has started, rather than while it starts itself.</summary>
public class When_a_peer_advertises_a_type_the_endpoint_can_not_map : UniversalTestBase
{
   static readonly TimeSpan StoppingPatience = TimeSpan.FromSeconds(30);

   static DirectoryInfo TestDirectory => new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry"))._mutate(it => it.Create());
   readonly InterprocessEndpointRegistry _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(), TestDirectory);

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   readonly BestEffortEndpoint _peer;

   public When_a_peer_advertises_a_type_the_endpoint_can_not_map()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry));
      _endpoint = _host.RegisterEndpoint(new EndpointMappingNoTypesOfTheTests());
      _peer = _host.RegisterEndpoint(new PeerSubscribingToATeventOfTheTests());
   }

   class EndpointMappingNoTypesOfTheTests : BestEffortEndpointDeclaration<EndpointMappingNoTypesOfTheTests>, IEndpointIdentity
   {
      public static string Name => "EndpointMappingNoTypesOfTheTests";
      public static EndpointId Id { get; } = new(Guid.Parse("5B9E2C71-3D48-4F06-A1E7-C86D04F2B935"));
   }

   class PeerSubscribingToATeventOfTheTests : BestEffortEndpointDeclaration<PeerSubscribingToATeventOfTheTests>, IEndpointIdentity
   {
      public static string Name => "PeerSubscribingToATeventOfTheTests";
      public static EndpointId Id { get; } = new(Guid.Parse("E2A7F04C-91B6-4D3A-8C5F-17B3E69D20A4"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyBestEffortTevent _) => {});
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _endpoint.StartAsync();
      await _peer.StartAsync();
      //Faulted or not: how it ended is what the specifications assert.
      await _endpoint.Stopped.ContinueWith(static _ => {}, TaskScheduler.Default).WaitAsync(StoppingPatience);
   }

   protected override async Task DisposeAsyncInternal()
   {
      //What stopped the endpoint is what disposing it throws.
      await InvokingAsync(async () => await _endpoint.DisposeAsync()).Must().ThrowAsync<AggregateException>();
      await _host.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public void the_endpoint_is_no_longer_running() => _endpoint.IsRunning.Must().BeFalse();

   [PCT] public void its_Stopped_task_has_faulted() => _endpoint.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_holds_the_failure_to_map_the_advertised_type() =>
      _endpoint.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
               .Must().Satisfy(messages => messages.Any(message => message.Contains("No type mapping found for GUID", StringComparison.Ordinal)));

   [PCT] public void the_peer_is_still_running() => _peer.IsRunning.Must().BeTrue();
}
