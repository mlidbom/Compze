using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>An exactly-once endpoint accepts such a peer, and holds its exactly-once tevents for it. A best-effort endpoint publishes none.</summary>
public class When_a_best_effort_endpoint_declares_a_peer_both_as_required_and_as_not_queued_for : UniversalTestBase
{
   static readonly EndpointId Peer = new(Guid.Parse("9e47d1b0-52c8-4f3a-8b96-e10c7a5d3f28"));

   readonly string _failure = Invoking(() => new Publisher().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment()))
                             .Must().Throw<InvalidOperationException>().Which.Message;

   [PCT] public void building_it_fails_naming_the_endpoint_and_the_peer() => _failure.Must().Contain("'PublisherDeclaringAPeerInBoth'").Contain(Peer.ToString());
   [PCT] public void the_failure_says_to_declare_the_peer_in_one_of_the_two_or_an_exactly_once_endpoint() => _failure.Must().Contain("Declare the peer in one of the two.").Contain("declare an exactly-once endpoint");

   sealed class Publisher : BestEffortEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "PublisherDeclaringAPeerInBoth";
      public static EndpointId Id { get; } = new(Guid.Parse("2c58f6e3-a90d-4b71-94e2-7d3b0f18c6a5"));

      protected override IReadOnlyList<EndpointId> RequiredPeers => [Peer];
      protected override IReadOnlyList<EndpointId> UnqueuedPeers => [Peer];
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }
}
