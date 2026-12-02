using Compze.Tessaging._private.Transport;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Routing;

///<summary>A connection through which tessages are delivered to one remote endpoint's transport server. It carries one ordered<br/>
/// stream per delivery tier the endpoint wires: the best-effort stream — draining the peer's in-memory queue in the endpoint's<br/>
/// best-effort delivery wiring, which is enqueued into directly and outlives the connection — always, and the exactly-once<br/>
/// stream, enqueued through this interface, when the outbox is wired — see<br/>
/// <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>.</summary>
interface ITessagingInboxConnection
{
    EndpointInformation EndpointInformation { get; }

    ///<summary>Queues the exact serialized tessage the outbox saved, at its assigned sequence in this peer's delivery stream.</summary>
    void EnqueueForExactlyOnceDelivery(TransportTessage.OutGoing tessage);
}
