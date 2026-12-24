using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.TypeMappings;

///<summary>A peer's advertisement lists every type the peer handles, its subscriptions to tevents this endpoint never<br/>
/// publishes included, so it may name types this endpoint doesn't map. The endpoint gives those no route, and goes on<br/>
/// conversing with the peer about the types it does map.</summary>
public class Given_a_peer_advertising_types_the_endpoint_does_not_map : UniversalTestBase
{
#pragma warning disable CA2213 // Disposed in DisposeAsyncInternal through the base lifecycle, which the analyzer cannot see
   readonly TestingEndpointHost _host;
#pragma warning restore CA2213
   readonly BestEffortEndpoint _endpoint;
   readonly ConcurrentQueue<int> _receivedSequenceNumbers = [];
   readonly IThreadGate _peerHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_peerHandlerGate));

   public Given_a_peer_advertising_types_the_endpoint_does_not_map()
   {
      _host = MatrixEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new SharedTessagesEndpoint());
      _host.RegisterEndpoint(new IntegrationTeventSubscriber(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyBestEffortTevent { SequenceNumber = 1 }));
      await _peerHandlerGate.AwaitPassedThroughCountEqualToAsync(1);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public void the_endpoint_is_still_running() => _endpoint.IsRunning.Must().BeTrue();

   [PCT] public void the_peer_receives_the_tevent_the_endpoint_publishes_of_a_type_the_endpoint_maps() => _receivedSequenceNumbers.Must().SequenceEqual([1]);

   class SharedTessagesEndpoint : BestEffortEndpointDeclaration<SharedTessagesEndpoint>, IEndpointIdentity
   {
      public static string Name => "SharedTessagesEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("9D2A6C14-E583-4B7F-A06D-3F81B5C9E247"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingTestTypeMappings();
   }

   class IntegrationTeventSubscriber(Given_a_peer_advertising_types_the_endpoint_does_not_map specification)
      : BestEffortEndpointDeclaration<IntegrationTeventSubscriber>, IEndpointIdentity
   {
      readonly Given_a_peer_advertising_types_the_endpoint_does_not_map _specification = specification;

      public static string Name => "IntegrationTeventSubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("4F7E1B93-2C6A-4D58-9E30-B8A5D17F62C1"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
        .ForTevent((IIntegrationBestEffortTevent _) => {})
        .ForTevent((IMyPriceTevent.Quoted tevent) =>
         {
            _specification._receivedSequenceNumbers.Enqueue(tevent.SequenceNumber);
            _specification._peerHandlerGate.AwaitPassThrough();
         });
   }
}
