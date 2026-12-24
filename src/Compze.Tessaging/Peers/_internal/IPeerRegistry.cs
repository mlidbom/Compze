using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Peers._private;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.Peers._internal;

///<summary>Known peers and their latest advertisements. A peer remains known while offline, so a restart<br/>
/// does not interrupt its subscriptions. See <c>src/Compze.Tessaging/dev_docs/peers.md</c>.</summary>
/// <remarks><see cref="DurablePeerRegistry"/> stores peers in the endpoint's domain database across restarts.<br/>
/// <see cref="ProcessLifetimePeerRegistry"/> retains them in memory for the lifetime of the process.</remarks>
interface IPeerRegistry
{
   ///<summary>Records <paramref name="advertisement"/> as the advertising peer's current one, replacing what was stored —<br/>
   /// creating the peer on first contact. Creates a new <see cref="KnownPeer"/> for each advertisement.</summary>
   Task RecordAdvertisementAsync(EndpointInformation advertisement, CancellationToken cancellationToken);

   ///<summary>Known peers and their latest advertisements, loaded at startup and updated by <see cref="RecordAdvertisementAsync"/>.</summary>
   IReadOnlyList<KnownPeer> Peers { get; }

   ///<summary>Identifies all known peers subscribed to <paramref name="wrappedTevent"/>, including offline peers.<br/>
   /// A subscription matches when the tevent is an instance of an advertised wrapper type.</summary>
   IReadOnlyList<EndpointId> GetSubscriberIds(IPublisherTevent<IRemotableTevent> wrappedTevent);

   ///<summary>Finds the known peers subscribed to <paramref name="wrappedTevent"/> (<see cref="GetSubscriberIds"/>), and those of<br/>
   /// <paramref name="requiredPeerIds"/> that have not advertised since this registry started and are not among them.</summary>
   ///<remarks>One read decides both, so a peer whose advertisement is recorded meanwhile is never missed by either.</remarks>
   TeventReceivers GetTeventReceivers(IPublisherTevent<IRemotableTevent> wrappedTevent, IReadOnlySet<EndpointId> requiredPeerIds);

   ///<summary>Identifies known peers advertising a handler for exactly <paramref name="tessageType"/>.<br/>
   /// With no live handler, a send can still bind an exactly-once tommand to a single known receiver.<br/>
   /// Multiple matches can occur after handler replacement if the previous peer is still known.<br/>
   /// An empty result means no known peer advertises a handler. Local handlers are outside the peer registry.</summary>
   IReadOnlyList<EndpointId> GetHandlerIds(Type tessageType);

   ///<summary>Initializes the registry's backing store, if any, and loads known peers into memory. Runs in the
   /// endpoint's listening phase, before any endpoint in the host starts sending. <paramref name="cancellationToken"/>, the<br/>
   /// starting caller's, ends the load.</summary>
   Task StartAsync(CancellationToken cancellationToken);
}
