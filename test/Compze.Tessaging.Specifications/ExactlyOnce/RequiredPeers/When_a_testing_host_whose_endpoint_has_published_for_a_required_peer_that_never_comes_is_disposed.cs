using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>A testing host awaits every tessage in flight as it is disposed, and fails if that takes too long.</summary>
public class When_a_testing_host_whose_endpoint_has_published_for_a_required_peer_that_never_comes_is_disposed : UniversalTestBase
{
   [PCT] public async Task it_stops_the_endpoint_without_waiting_for_the_peer()
   {
      var host = MatrixEndpointHost.Create();
      var publisher = host.RegisterEndpoint(new PublisherDeclaration());
      await host.StartAsync();
      await publisher.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new NumberedExactlyOnceTevent(1));

      await host.DisposeAsync();
      publisher.IsRunning.Must().BeFalse();
   }

   sealed class PublisherDeclaration : ExactlyOnceEndpointDeclaration<PublisherDeclaration>, IEndpointIdentity
   {
      public static string Name => "PublisherRequiringANoShow";
      public static EndpointId Id { get; } = new(Guid.Parse("37c9e5a1-4d08-4b62-8f7e-9b1a6c3d2e50"));

      protected override IReadOnlyList<EndpointId> RequiredPeers => [new(Guid.Parse("d25f8b04-7a93-4e1c-b6d0-0c4e8a7f1b39"))];
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }
}
