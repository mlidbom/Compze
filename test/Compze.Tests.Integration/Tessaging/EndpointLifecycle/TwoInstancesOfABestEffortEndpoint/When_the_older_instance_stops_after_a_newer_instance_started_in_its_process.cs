using System.Net;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.AcrossMachines;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using static Compze.Tests.Integration.Tessaging.EndpointLifecycle.TwoInstancesOfABestEffortEndpoint.InstancesOfOneEndpoint;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.TwoInstancesOfABestEffortEndpoint;

///<summary>A process runs the older instance of a best-effort endpoint, and starts the newer instance before the older one has<br/>
/// stopped: a handover within one process. Both instances announce through the one registry of their process, and a peer in<br/>
/// another process has met the older instance. The older instance stops once it meets the newer one, retracting its own address.</summary>
///<remarks>Once the older instance has stopped, another endpoint of the instances' process starts, and the peer meets it. The<br/>
/// process announces it after the retraction, so by then the peer's registry lists what the process announced after the<br/>
/// retraction too, also where it lists what a registry server last told it.</remarks>
public abstract class When_the_older_instance_stops_after_a_newer_instance_started_in_its_process : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly List<BestEffortEndpoint> _endpoints = [];
   BestEffortEndpoint _peer = null!;
   BestEffortEndpoint _olderInstance = null!;
   Uri _addressOfTheOlderInstance = null!;
   Uri _addressOfTheNewerInstance = null!;

   ///<summary>The registry of the process the two instances run in, which both announce through.</summary>
   protected abstract IEndpointRegistryAndAnnouncer RegistryOfTheInstancesProcess { get; }

   ///<summary>The same registry, as the peer's process opens it.</summary>
   protected abstract IEndpointRegistryAndAnnouncer RegistryOfThePeersProcess { get; }

   protected override async Task InitializeAsyncInternal()
   {
      _peer = BuildParticipatingIn(new PeerDeclaration(), RegistryOfThePeersProcess);
      _olderInstance = BuildParticipatingIn(new OlderInstanceDeclaration(), RegistryOfTheInstancesProcess);
      await _peer.StartAsync();
      await _olderInstance.StartAsync();
      _addressOfTheOlderInstance = _olderInstance.Address!.Uri;
      await _peer.AwaitReadinessAsync(ReadinessTypes.These(typeof(WhichInstanceAnswersTuery)), patience: Patience);

      var newerInstance = BuildParticipatingIn(new NewerInstanceDeclaration(), RegistryOfTheInstancesProcess);
      await newerInstance.StartAsync();
      _addressOfTheNewerInstance = newerInstance.Address!.Uri;
      await _olderInstance.Stopped.WaitAsync(Patience).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

      await BuildParticipatingIn(new AnotherEndpointOfTheInstancesProcessDeclaration(), RegistryOfTheInstancesProcess).StartAsync();
      await _peer.AwaitReadinessAsync(ReadinessTypes.These(typeof(TueryOnlyAnotherEndpointOfTheInstancesProcessAnswers)), patience: Patience);
   }

   BestEffortEndpoint BuildParticipatingIn(IBestEffortEndpointDeclaration declaration, IEndpointRegistryAndAnnouncer registry)
   {
      var endpoint = declaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.ParticipatingIn(registry));
      _endpoints.Add(endpoint);
      return endpoint;
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var endpoint in _endpoints) await endpoint.DisposeAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); //The older instance's disposal throws what stopped it.
   }

   protected TaskStatus StatusOfTheOlderInstancesStop => _olderInstance.Stopped.Status;

   protected IReadOnlyList<Uri> AddressesThePeersRegistryLists => [..RegistryOfThePeersProcess.ServerEndpointAddresses.Select(it => it.Uri)];

   protected bool ListsTheNewerInstanceAndNotTheOlder(IReadOnlyList<Uri> addresses) => addresses.Contains(_addressOfTheNewerInstance) && !addresses.Contains(_addressOfTheOlderInstance);

   protected string WhoAnswersThePeersTuery() =>
      _peer.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new WhichInstanceAnswersTuery())).AnsweredBy;

   public class with_an_InterprocessEndpointRegistry : When_the_older_instance_stops_after_a_newer_instance_started_in_its_process
   {
      readonly EndpointRegistryInATemporaryDirectory _registry = new();
      readonly InterprocessEndpointRegistry _registryOfThePeersProcess;

      public with_an_InterprocessEndpointRegistry() => _registryOfThePeersProcess = _registry.OpenAnotherInstance();

      protected override IEndpointRegistryAndAnnouncer RegistryOfTheInstancesProcess => _registry.Registry;
      protected override IEndpointRegistryAndAnnouncer RegistryOfThePeersProcess => _registryOfThePeersProcess;

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         _registryOfThePeersProcess.Dispose();
         _registry.Dispose();
      }

      [PCT] public void the_older_instance_stops_on_a_fatal_failure() => StatusOfTheOlderInstancesStop.Must().Be(TaskStatus.Faulted);
      [PCT] public void the_peers_registry_lists_the_newer_instance_and_not_the_older() => AddressesThePeersRegistryLists.Must().Satisfy(ListsTheNewerInstanceAndNotTheOlder);
      [PCT] public void the_peers_tuery_is_answered_by_the_newer_instance() => WhoAnswersThePeersTuery().Must().Be(TheNewerInstance);
   }

   ///<summary>Each process participates in one registry on an <see cref="EndpointRegistryServer"/> through a<br/>
   /// <see cref="NetworkEndpointRegistry"/> of its own.</summary>
   public class with_a_NetworkEndpointRegistry : When_the_older_instance_stops_after_a_newer_instance_started_in_its_process
   {
      const string RegistryName = "the registry the processes share";

      readonly EndpointRegistryServer _server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
      readonly NetworkEndpointRegistry _registryOfTheInstancesProcess;
      readonly NetworkEndpointRegistry _registryOfThePeersProcess;

      public with_a_NetworkEndpointRegistry()
      {
         _registryOfTheInstancesProcess = NetworkEndpointRegistry.OpenOnServerAt(RegistryName, _server.ListensAt);
         _registryOfThePeersProcess = NetworkEndpointRegistry.OpenOnServerAt(RegistryName, _server.ListensAt);
      }

      protected override IEndpointRegistryAndAnnouncer RegistryOfTheInstancesProcess => _registryOfTheInstancesProcess;
      protected override IEndpointRegistryAndAnnouncer RegistryOfThePeersProcess => _registryOfThePeersProcess;

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         await _registryOfThePeersProcess.DisposeAsync();
         await _registryOfTheInstancesProcess.DisposeAsync();
         await _server.DisposeAsync();
      }

      [PCT] public void the_older_instance_stops_on_a_fatal_failure() => StatusOfTheOlderInstancesStop.Must().Be(TaskStatus.Faulted);
      [PCT] public void the_peers_registry_lists_the_newer_instance_and_not_the_older() => AddressesThePeersRegistryLists.Must().Satisfy(ListsTheNewerInstanceAndNotTheOlder);
      [PCT] public void the_peers_tuery_is_answered_by_the_newer_instance() => WhoAnswersThePeersTuery().Must().Be(TheNewerInstance);
   }

   ///<summary>Another endpoint of the instances' process, which the process starts once the older instance has stopped.</summary>
   public sealed class AnotherEndpointOfTheInstancesProcessDeclaration : BestEffortEndpointDeclaration<AnotherEndpointOfTheInstancesProcessDeclaration>, IEndpointIdentity
   {
      public static string Name => "AnotherEndpointOfTheInstancesProcess";
      public static EndpointId Id { get; } = new(Guid.Parse("8e2d64b1-7c35-4a9f-b0e8-31f5c97a6d42"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((TueryOnlyAnotherEndpointOfTheInstancesProcessAnswers _) => new Answer(answeredBy: Name));
   }

   public class TueryOnlyAnotherEndpointOfTheInstancesProcessAnswers : Remotable.NonTransactional.Tueries.Tuery<Answer>;
}
