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

///<summary>An endpoint of a host stops on a fatal failure: the host stops its other endpoints, and its<br/>
/// <see cref="IEndpointHost.Stopped"/> faults with the failure. The fatal failure is a peer, in a host of its own started<br/>
/// afterwards, advertising a type the endpoint can't map.</summary>
public class When_an_endpoint_of_a_host_stops_on_a_fatal_failure : UniversalTestBase
{
   static readonly TimeSpan StoppingPatience = TimeSpan.FromSeconds(30);

   static DirectoryInfo TestDirectory => new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry"))._mutate(it => it.Create());
   readonly InterprocessEndpointRegistry _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(), TestDirectory);

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _otherEndpointOfTheHost;
   readonly IEndpointHost _peersHost;

   public When_an_endpoint_of_a_host_stops_on_a_fatal_failure()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry));
      _host.RegisterEndpoint(new EndpointMappingNoTypesOfTheTests());
      _otherEndpointOfTheHost = _host.RegisterEndpoint(new OtherEndpointOfTheHost());

      _peersHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                  CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry));
      _peersHost.RegisterEndpoint(new PeerSubscribingToATeventOfTheTests());
   }

   class EndpointMappingNoTypesOfTheTests : BestEffortEndpointDeclaration<EndpointMappingNoTypesOfTheTests>, IEndpointIdentity
   {
      public static string Name => "EndpointMappingNoTypesOfTheTests";
      public static EndpointId Id { get; } = new(Guid.Parse("8C3F1A92-6E07-4B5D-9F28-D41B7E05C6A3"));
   }

   class OtherEndpointOfTheHost : BestEffortEndpointDeclaration<OtherEndpointOfTheHost>, IEndpointIdentity
   {
      public static string Name => "OtherEndpointOfTheHost";
      public static EndpointId Id { get; } = new(Guid.Parse("1F6D93B4-0A2C-4E85-B7C1-5E9A28F3D047"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   class PeerSubscribingToATeventOfTheTests : BestEffortEndpointDeclaration<PeerSubscribingToATeventOfTheTests>, IEndpointIdentity
   {
      public static string Name => "PeerSubscribingToATeventOfTheTests";
      public static EndpointId Id { get; } = new(Guid.Parse("47B0E5D8-C3A1-4F96-8D2E-A6F17B90C25E"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyBestEffortTevent _) => {});
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _peersHost.StartAsync();
      //Faulted or not: how it ended is what the specifications assert.
      await _host.Stopped.ContinueWith(static _ => {}, TaskScheduler.Default).WaitAsync(StoppingPatience);
   }

   protected override async Task DisposeAsyncInternal()
   {
      //What stopped the endpoint is what disposing it throws.
      await InvokingAsync(async () => await _host.DisposeAsync()).Must().ThrowAsync<AggregateException>();
      await _peersHost.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public void the_host_has_stopped_its_other_endpoint() => _otherEndpointOfTheHost.IsRunning.Must().BeFalse();

   [PCT] public void the_hosts_Stopped_task_has_faulted() => _host.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_holds_the_endpoints_fatal_failure() =>
      _host.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
           .Must().Satisfy(messages => messages.Any(message => message.Contains("No type mapping found for GUID", StringComparison.Ordinal)));
}
