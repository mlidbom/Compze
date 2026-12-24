using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>What a round numbers is passed to the peer's delivery stream once the round has committed. A peer that hadn't advertised when the round<br/>
/// looked may have by then, so that what was held for it has been bound or deleted, and its stream has started.</summary>
///<remarks>Specified through the outbox's storage, since nothing public can hold a round between its commit and that.</remarks>
public abstract class When_a_numbering_round_numbers_a_tessage_for_a_peer : UniversalTestBase
{
   static readonly EndpointId Peer = new(Guid.Parse("e2b6d079-8f41-4c3a-a5d8-17c90e4b6f25"));

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly ExactlyOnceEndpoint _sender;
   Outbox.NumberingRoundResult _round = Outbox.NumberingRoundResult.Nothing;

   protected When_a_numbering_round_numbers_a_tessage_for_a_peer() => _sender = _host.RegisterEndpoint(new Sender());

   protected virtual void BeforeRound() {}

   protected override async Task InitializeAsyncInternal()
   {
      var storage = _sender.ServiceLocator.Resolve<Outbox.ITessageStorage>();
      await storage.StartAsync();
      var tommand = new OrderedTommand();
      await storage.SaveTessageAsync(storage.CreateWireRepresentation(tommand, tommand.Id), [Peer]);
      BeforeRound();
      _round = await storage.NumberCommittedTessagesAsync(maxCount: 10, CancellationToken.None);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   public class that_has_advertised_since_the_endpoint_started : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override void BeforeRound() => _sender.ServiceLocator.Resolve<KnownPeerMap>().AddOrUpdate(CreateAdvertisedPeer());

      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_passes_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(1);
   }

   public class that_is_known_from_before_the_endpoint_started_and_has_not_advertised_since : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override void BeforeRound() => _sender.ServiceLocator.Resolve<KnownPeerMap>().Load([CreateAdvertisedPeer()]);

      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_does_not_pass_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(0);
   }

   public class that_the_endpoint_has_never_met : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_does_not_pass_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(0);
   }

   KnownPeer CreateAdvertisedPeer()
   {
      var typeMap = _sender.ServiceLocator.Resolve<ITypeMap>();
      return new KnownPeer(Peer, new HashSet<string> { typeMap.GetId(typeof(OrderedTommand)).CanonicalString }, typeMap);
   }

   class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderNumberingForAPeer";
      public static EndpointId Id { get; } = new(Guid.Parse("71d4f8a3-0c96-4e2b-b85d-c3a6907e1f48"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }
}
