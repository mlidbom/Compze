using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Routing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>What a round passes to the peers' delivery streams once it has committed. By then, a peer that hadn't advertised when the round looked<br/>
/// may have, and its stream may have started. The outbox has then bound or deleted what was held for the peer, but nothing has made the<br/>
/// stream wait for a round that numbered only tessages bound to it.</summary>
///<remarks>Specified through the outbox's storage, since nothing public shows what a round passes on. That a peer gets everything in that case is<br/>
/// specified by <c>RequiredPeers.When_a_known_peer_is_discovered_while_the_outbox_numbers_what_is_stored_for_it</c>.</remarks>
public abstract class When_a_numbering_round_numbers_a_tessage_for_a_peer : UniversalTestBase
{
   static readonly EndpointId Peer = new(Guid.Parse("e2b6d079-8f41-4c3a-a5d8-17c90e4b6f25"));

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly ExactlyOnceEndpoint _sender;
   Outbox.NumberingRoundResult _round = Outbox.NumberingRoundResult.Nothing;

   protected When_a_numbering_round_numbers_a_tessage_for_a_peer() => _sender = _host.RegisterEndpoint(new Sender());

   Outbox.ITessageStorage Storage => _sender.ServiceLocator.Resolve<Outbox.ITessageStorage>();
   KnownPeerMap KnownPeers => _sender.ServiceLocator.Resolve<KnownPeerMap>();

   protected abstract Task StoreAsync();

   protected override async Task InitializeAsyncInternal()
   {
      await Storage.StartAsync();
      await StoreAsync();
      _round = await Storage.NumberCommittedTessagesAsync(maxCount: 10, CancellationToken.None);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   Task StoreBoundTommandAsync()
   {
      var tommand = new OrderedTommand();
      return Storage.SaveTessageAsync(Storage.CreateWireRepresentation(tommand, tommand.Id), [Peer]);
   }

   Task StoreHeldTeventAsync()
   {
      var tevent = new PublisherTevent<OrderedTevent>(new OrderedTevent());
      var typeClosure = _sender.ServiceLocator.Resolve<TeventTypeClosures>().GetTypeClosure(tevent.GetType());
      return Storage.SaveTessageAsync(Storage.CreateWireRepresentation(tevent, tevent.Tevent.Id), [], new ITessagingSqlLayer.HeldDeliveries([Peer], typeClosure));
   }

   KnownPeer CreatePeerThatSubscribesToTheTevent()
   {
      var typeMap = _sender.ServiceLocator.Resolve<ITypeMap>();
      return new KnownPeer(Peer, new HashSet<string> { typeMap.GetId(typeof(IPublisherTevent<IOrderedTevent.Published>)).CanonicalString }, typeMap);
   }

   public class that_is_bound_to_it_and_it_has_not_advertised_since_the_endpoint_started : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override Task StoreAsync()
      {
         KnownPeers.Load([CreatePeerThatSubscribesToTheTevent()]);
         return StoreBoundTommandAsync();
      }

      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_passes_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(1);
   }

   public class that_is_bound_to_it_and_comes_with_a_tevent_held_for_it : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override async Task StoreAsync()
      {
         KnownPeers.Load([CreatePeerThatSubscribesToTheTevent()]);
         await StoreHeldTeventAsync();
         await StoreBoundTommandAsync();
      }

      [PCT] public void it_numbers_both() => _round.NumberedTessages.Count.Must().Be(2);
      [PCT] public void it_passes_only_the_bound_one_to_the_peers_stream() => _round.DeliverableTessages.Select(it => it.Tessage.Type.Type).Must().SequenceEqual([typeof(OrderedTommand)]);
   }

   public class that_is_held_for_it_and_it_has_never_been_met : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override Task StoreAsync() => StoreHeldTeventAsync();

      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_does_not_pass_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(0);
   }

   public class that_is_held_for_it_and_it_has_advertised_that_it_subscribes_to_it : When_a_numbering_round_numbers_a_tessage_for_a_peer
   {
      protected override Task StoreAsync()
      {
         KnownPeers.AddOrUpdate(CreatePeerThatSubscribesToTheTevent());
         return StoreHeldTeventAsync();
      }

      [PCT] public void it_numbers_it() => _round.NumberedTessages.Count.Must().Be(1);
      [PCT] public void it_passes_it_to_the_peers_stream() => _round.DeliverableTessages.Count.Must().Be(1);
   }

   class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderNumberingForAPeer";
      public static EndpointId Id { get; } = new(Guid.Parse("71d4f8a3-0c96-4e2b-b85d-c3a6907e1f48"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }
}
