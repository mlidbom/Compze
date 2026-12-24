using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>The other endpoints a tevent is stored for, as the peers were known when it was published: see <see cref="IPeerRegistry.GetTeventReceivers"/>.</summary>
class TeventReceivers
{
   internal TeventReceivers(IReadOnlyList<EndpointId> subscriberIds, IReadOnlyList<EndpointId> unadvertisedRequiredPeerIds)
   {
      SubscriberIds = subscriberIds;
      UnadvertisedRequiredPeerIds = unadvertisedRequiredPeerIds;
   }

   ///<summary>The known peers whose latest advertisement subscribes to the tevent.</summary>
   internal IReadOnlyList<EndpointId> SubscriberIds { get; }

   ///<summary>The required peers that have not advertised since this endpoint started, and are not among <see cref="SubscriberIds"/>:<br/>
   /// their next advertisement may subscribe to the tevent.</summary>
   internal IReadOnlyList<EndpointId> UnadvertisedRequiredPeerIds { get; }
}
