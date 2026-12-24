using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading.Tasks;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;

using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Hosting;

///<summary>
/// An exactly-once endpoint whose environment — deliberately — declares no discovery registry: it discovers nothing and
/// connects to no other endpoint, but it starts, serves, and converses with itself. A tommand the endpoint sends that its own
/// handler map serves executes inline, through the engine's one executor, in the sender's execution — the consistency law:
/// in-boundary is immediate and transactional, so the handling is exactly-once by construction (one transaction, no delivery
/// machinery involved) and its failure fails the sender's execution. The process-manager pattern — handling one tessage sends
/// a follow-up tommand belonging to the same endpoint — is in-boundary composition, needing no discovery and no wire. The
/// host is the production host and the environment is the specification's own: everything the endpoint is comes from its
/// declaration and its environment.
///</summary>
public class Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry : UniversalTestBase
{
   static readonly WaitTimeout HandlerTimeout = WaitTimeout.Seconds(30);

   readonly IEndpointHost _host;
   readonly IDependencyInjectionContainer _root;
   readonly ExactlyOnceEndpoint _endpoint;
   readonly IThreadGate _localHandlerGate = IThreadGate.NewOpen(HandlerTimeout, "localTommandHandler");
   object? _resolvedHandlerDependency;

   public Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry()
   {
      //The test databases on a root that outlives the endpoint, as their packages say: the endpoint's process lock is released after its
      //container's disposal, on a session the pool opened.
      _root = TestEnv.DIContainer.CreateTestingContainerBuilder()._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded()).Build();
      _host = EndpointHost.Production.Create(() => _root.CreateCloneContainerBuilder(), new NoDiscoveryEnvironment());

      _endpoint = _host.RegisterEndpoint(new NoDiscoveryRegistryEndpointDeclaration(this));
   }

   ///<summary>This specification's point, as an environment: no discovery registry — just the current test's transport and<br/>
   /// the current test's domain-database binding keyed by the endpoint's id.</summary>
   class NoDiscoveryEnvironment : IEndpointEnvironment
   {
      public void Configure(EndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => registrar.RegisterMatrixEndpointPersistence(connectionStringName: endpointBuilder.Configuration.Id.ToString()));
   }

   class NoDiscoveryRegistryEndpointDeclaration : ExactlyOnceEndpointDeclaration<NoDiscoveryRegistryEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "NoDiscoveryRegistry";
      public static EndpointId Id { get; } = new(Guid.Parse("5B7E2F4A-9C81-4C56-8A3D-E1F60B924D7C"));

      readonly Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry _specification;
      internal NoDiscoveryRegistryEndpointDeclaration(Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
         .RequireIntegrationSpecificationTypeMappings()
         ._mutate(it => it.Register(Scoped.For<TommandHandlerDependency>().CreatedBy(() => new TommandHandlerDependency())));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((SelfSentTommand _) => _specification._localHandlerGate.AwaitPassThroughAsync())
         .ForTommand((DependencyResolvingTommand _, TommandHandlerDependency resolved) =>
          {
             _specification._resolvedHandlerDependency = resolved;
             return Task.CompletedTask;
          })
         .ForTommand((FailingHandlerTommand _, IUnitOfWorkResolver _) => Task.FromException(new LocalTommandHandlerFailure()));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync().caf();

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync().caf();
      await _root.DisposeAsync().caf();
   }

   [PCT] public void the_endpoint_starts_and_runs() => _endpoint.IsRunning.Must().BeTrue();

   [PCT] public async Task a_tommand_served_by_the_local_handler_map_executes_inline_in_the_senders_unit_of_work_before_send_returns()
   {
      await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new SelfSentTommand());

      //No waiting: inline execution is synchronous with the send, so the handler has already run.
      _localHandlerGate.Passed.Must().Be(1);
   }

   [PCT] public async Task a_failing_local_tommand_handler_fails_the_senders_execution() =>
      await InvokingAsync(async () => await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FailingHandlerTommand()))
         .Must().ThrowAsync<LocalTommandHandlerFailure>();

   [PCT] public async Task a_tommand_handler_declared_through_the_with_dependency_overload_receives_its_dependency_resolved()
   {
      await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new DependencyResolvingTommand());

      //No waiting: inline execution is synchronous with the send, so the handler has already run.
      _resolvedHandlerDependency.Must().NotBeNull();
   }

   protected internal class SelfSentTommand : Remotable.ExactlyOnce.Tommand;
   protected internal class DependencyResolvingTommand : Remotable.ExactlyOnce.Tommand;
   protected internal class FailingHandlerTommand : Remotable.ExactlyOnce.Tommand;
   class LocalTommandHandlerFailure : Exception;
   class TommandHandlerDependency;
}
