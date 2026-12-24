using System.Net;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using static Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.BestEffortEndpointInstances.EndpointInstances;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.BestEffortEndpointInstances;

///<summary>The older instance of a best-effort endpoint runs, and a peer has discovered it, when the newer instance starts: a handover<br/>
/// to a new process that overlaps the old one. Each participates in one registry on an <see cref="EndpointRegistryServer"/><br/>
/// through a <see cref="NetworkEndpointRegistry"/> of its own, as processes on different machines would. The newer instance<br/>
/// reads the registry as the server last reported, which can still list the older instance.</summary>
public class When_a_newer_instance_starts_while_the_older_instance_runs : UniversalTestBase
{
   const string RegistryName = "the registry the instances and the peer share";
   static readonly TimeSpan DiscoveryTimeout = TimeSpan.FromSeconds(30);

   readonly EndpointRegistryServer _server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
   readonly List<NetworkEndpointRegistry> _registries = [];
   readonly List<BestEffortEndpoint> _endpoints = [];
   readonly NetworkEndpointRegistry _peerRegistry;
   readonly BestEffortEndpoint _peer;
   readonly BestEffortEndpoint _olderInstance;
   BestEffortEndpoint _newerInstance = null!;
   EndpointAddress _olderInstanceAddress = null!;
   EndpointAddress _newerInstanceAddress = null!;

   public When_a_newer_instance_starts_while_the_older_instance_runs()
   {
      _peerRegistry = OpenRegistry();
      _peer = BuildRegistryParticipant(new EndpointInstances.PeerDeclaration(), _peerRegistry);
      _olderInstance = BuildRegistryParticipant(new EndpointInstances.OlderInstanceDeclaration(), OpenRegistry());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _peer.StartAsync();
      await _olderInstance.StartAsync();
      _olderInstanceAddress = _olderInstance.Address!;
      await _peer.AwaitReadinessAsync(ReadinessTypes.From(typeof(EndpointInstances.RespondingInstanceTuery)), timeout: DiscoveryTimeout);

      _newerInstance = BuildRegistryParticipant(new EndpointInstances.NewerInstanceDeclaration(), OpenRegistry());
      await _newerInstance.StartAsync();
      _newerInstanceAddress = _newerInstance.Address!;
      await _olderInstance.Stopped.WaitAsync(DiscoveryTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      await _peer.AwaitReadinessAsync(ReadinessTypes.From(typeof(EndpointInstances.NewerInstanceOnlyTuery)), timeout: DiscoveryTimeout);
   }

   NetworkEndpointRegistry OpenRegistry()
   {
      var registry = NetworkEndpointRegistry.Open(RegistryName, _server.Address);
      _registries.Add(registry);
      return registry;
   }

   BestEffortEndpoint BuildRegistryParticipant(IBestEffortEndpointDeclaration declaration, NetworkEndpointRegistry registry)
   {
      var endpoint = declaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithRegistryParticipation(registry));
      _endpoints.Add(endpoint);
      return endpoint;
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var endpoint in _endpoints) await endpoint.DisposeAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); //The older instance's disposal throws what stopped it.
      foreach(var registry in _registries) await registry.DisposeAsync();
      await _server.DisposeAsync();
   }

   [PCT] public void the_older_instance_stops_on_a_fatal_failure() => _olderInstance.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_failure_says_that_a_newer_instance_at_the_newer_instances_address_supersedes_it() =>
      GetStopFailureMessages(_olderInstance).Must().Satisfy(it => it.Any(message => message.Contains($"a newer instance of it runs at {_newerInstanceAddress.Uri}, and supersedes this one", StringComparison.Ordinal)));

   [PCT] public void the_newer_instance_runs_on() => new { _newerInstance.IsRunning, HasStopped = _newerInstance.Stopped.IsCompleted }.Must().Satisfy(it => it.IsRunning && !it.HasStopped);

   [PCT] public void the_registry_lists_the_newer_instance_and_not_the_older() =>
      _peerRegistry.ServerEndpointAddresses.Select(it => it.Uri).ToList().Must().Satisfy(it => it.Contains(_newerInstanceAddress.Uri) && !it.Contains(_olderInstanceAddress.Uri));

   [PCT] public void the_newer_instance_responds_to_the_peers_tuery() =>
      _peer.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new EndpointInstances.RespondingInstanceTuery()))
           .AnsweredBy.Must().Be(NewerInstance);
}
