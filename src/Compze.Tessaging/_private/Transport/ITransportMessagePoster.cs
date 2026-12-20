using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport;

interface ITransportMessagePoster
{
   ///<summary>Posts <paramref name="bestEffortTevent"/> to the receiving endpoint's transport server and awaits its acknowledgement,<br/>
   /// written once the receiver's handlers have executed.</summary>
   Task PostAsync(TransportTessage.Outgoing bestEffortTevent, EndpointAddress endPointAddress, CancellationToken cancellationToken);

   ///<summary>Posts <paramref name="exactlyOnceTessages"/>, consecutive members of one delivery stream, in one exchange, each<br/>
   /// declaring the predecessor paired with it (see <see cref="Compze.Tessaging._internal.Transport.DeliveryStreamPosition"/>),<br/>
   /// and awaits the receiver's acknowledgement that its inbox has registered them all.</summary>
   Task PostAsync(IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)> exactlyOnceTessages, EndpointAddress endPointAddress, CancellationToken cancellationToken);
}
