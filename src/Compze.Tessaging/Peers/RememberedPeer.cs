using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Peers;

///<summary>One peer as this endpoint remembers it: the peer's identity (<see cref="EndpointId"/>) and its last-known<br/>
/// advertisement, with the advertised type strings resolved to types once, when the peer is remembered — so<br/>
/// <see cref="SubscribesTo"/> and <see cref="Handles"/> are pure type checks on every publish and send. The advertisement is<br/>
/// resolved as the router's route registration resolves it: tevent subscriptions are wrapper types matched by<br/>
/// assignability; the remotable single-handler types — exactly-once tommands, typermedia tommands, tueries — are matched<br/>
/// exactly; and a type this endpoint doesn't map is left out — so the registry and the routes always agree. The<br/>
/// single-handler memory serves two askers: send-time receiver binding for exactly-once tommands, and the known-but-down vs never-seen distinction waiting sends and readiness compute<br/>
/// their availability and failure wording from.</summary>
public class RememberedPeer
{
   ///<summary>The peer's identity — stable across restarts and address changes.</summary>
   public EndpointId Id { get; }

   ///<summary>The peer's last-known advertisement: the canonical type-id strings of every remotable tessage type it serves, of every kind.</summary>
   public IReadOnlySet<string> HandledTessageTypes { get; }

   readonly ResolvedAdvertisement _resolvedAdvertisement;

   internal RememberedPeer(EndpointId id, IReadOnlySet<string> handledTessageTypes, ITypeMap typeMap)
   {
      Id = id;
      HandledTessageTypes = handledTessageTypes;
      _resolvedAdvertisement = new ResolvedAdvertisement(id, handledTessageTypes, typeMap);
   }

   ///<summary>Whether this peer's last-known advertisement subscribes to <paramref name="wrappedTevent"/> — the same<br/>
   /// advertised-wrapper-type assignability test the router's routes apply.</summary>
   internal bool SubscribesTo(IPublisherTevent<IRemotableTevent> wrappedTevent) => SubscribesToTeventsOf(wrappedTevent.GetType());

   ///<summary>The type-level form of <see cref="SubscribesTo"/>, for tevents at rest — an outbox row carries the published<br/>
   /// wrapper's type, not an instance — asking the same question: does any advertised subscription match this wrapper type?</summary>
   internal bool SubscribesToTeventsOf(Type publishedWrapperType) => _resolvedAdvertisement.SubscribesToTeventsOf(publishedWrapperType);

   ///<summary>Whether this peer's last-known advertisement handles the remotable single-handler type<br/>
   /// <paramref name="tessageType"/> — an exactly-once tommand, a typermedia tommand, or a tuery — the same exact-type match<br/>
   /// the router's routes apply to these kinds. (Tevent subscriptions are a different question: <see cref="SubscribesTo"/>.)</summary>
   internal bool Handles(Type tessageType) => _resolvedAdvertisement.HandlesSingleHandlerType(tessageType);
}
