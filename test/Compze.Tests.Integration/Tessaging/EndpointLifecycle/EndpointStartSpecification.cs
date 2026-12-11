using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Hosting;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>What the specifications of how an exactly-once endpoint's start ends build on: an endpoint registry of their own,<br/>
/// two declarations, <see cref="Discoverer"/> and <see cref="Announcer"/>, and one root container for every endpoint they<br/>
/// build. The database pool lives in that container, so a successor with an endpoint's identity joins its domain database:<br/>
/// the one its process lock is held in. The endpoints are disposed after the specification.</summary>
public abstract class EndpointStartSpecification : UniversalTestBase
{
   protected static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly List<ExactlyOnceEndpoint> _endpoints = [];

   protected IDependencyInjectionContainer RootContainer { get; } = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                           ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                           .Build();

   protected InterprocessEndpointRegistry Registry => _registry.Registry;

   protected IReadOnlyList<EndpointAddress> AddressesAnnouncedInTheRegistry => [..Registry.ServerEndpointAddresses];

   ///<summary>Another instance of <see cref="Registry"/>, opened as another process would open it: what is announced to it, <see cref="Registry"/><br/>
   /// reads, and disposing it leaves <see cref="Registry"/> open. The caller disposes it, before the specification is disposed.</summary>
   protected InterprocessEndpointRegistry OpenAnotherInstanceOfTheRegistry() => _registry.OpenAnotherInstance();

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var endpoint in Enumerable.Reverse(_endpoints)) await endpoint.DisposeAsync();
      await RootContainer.DisposeAsync();
      _registry.Dispose();
   }

   ///<summary>A new endpoint from <see cref="Discoverer"/>'s declaration, which announces its address to the registry and<br/>
   /// discovers its peers through it.</summary>
   protected ExactlyOnceEndpoint NewDiscoverer() => NewEndpoint(new Discoverer(), DiscoverersEnvironment);

   ///<summary>A new endpoint from <see cref="Announcer"/>'s declaration, which announces its address to the registry and<br/>
   /// discovers no peers: nothing holds its start.</summary>
   protected ExactlyOnceEndpoint NewAnnouncer() => NewEndpoint(new Announcer(), AnnouncersEnvironment);

   protected ExactlyOnceEndpoint NewEndpoint(IExactlyOnceEndpointDeclaration declaration, IEndpointEnvironment environment)
   {
      var endpoint = declaration.Build(RootContainer.CreateCloneContainerBuilder(), environment);
      _endpoints.Add(endpoint);
      return endpoint;
   }

   protected IEndpointEnvironment DiscoverersEnvironment => new CurrentTestsEnvironment(it => it.ParticipateIn(Registry));
   protected IEndpointEnvironment AnnouncersEnvironment => new CurrentTestsEnvironment(it => it.AnnounceAddressTo(Registry));

   ///<summary>The status of <paramref name="start"/> once it has ended, however it ended, or <see cref="Patience"/> later: it<br/>
   /// shows a start still running as well as one that ended. What a failed start threw stays in <paramref name="start"/>.</summary>
   protected static async Task<TaskStatus> StatusOnceEndedAsync(Task start)
   {
      await start.WaitAsync(Patience).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      return start.Status;
   }

   ///<summary>The current test's transport protocol, serializer and domain database, plus the endpoint's place in the topology.</summary>
   protected sealed class CurrentTestsEnvironment : IEndpointEnvironment
   {
      readonly Action<EndpointBuilder> _declareItsPlaceInTheTopology;
      internal CurrentTestsEnvironment(Action<EndpointBuilder> declareItsPlaceInTheTopology) => _declareItsPlaceInTheTopology = declareItsPlaceInTheTopology;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         endpointBuilder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
         _declareItsPlaceInTheTopology(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(endpointBuilder.Configuration.Id.ToString()));
   }

   protected sealed class Discoverer : ExactlyOnceEndpointDeclaration<Discoverer>, IEndpointIdentity
   {
      public static string Name => nameof(Discoverer);
      public static EndpointId Id { get; } = new(Guid.Parse("5d0f6c1e-93a4-4b1f-8e27-c4a9d2f60b13"));
   }

   protected sealed class Announcer : ExactlyOnceEndpointDeclaration<Announcer>, IEndpointIdentity
   {
      public static string Name => nameof(Announcer);
      public static EndpointId Id { get; } = new(Guid.Parse("a8e3b742-1f6d-4c95-b0d8-5e7f19c2a6d4"));
   }
}
