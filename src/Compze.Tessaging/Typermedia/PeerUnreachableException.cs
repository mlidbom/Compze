using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging.Typermedia;

///<summary>Thrown when an exchange with another endpoint failed on the wire, before its answer came back: nothing listens<br/>
/// at the endpoint's address, the connection broke while the endpoint answered, or no answer came in time. Its inner<br/>
/// exception is the transport's own failure. Whether the endpoint got the tessage is unknown.</summary>
///<remarks>The failure is the other endpoint's absence, not this one's: the endpoint may not have started yet, or may have<br/>
/// stopped or crashed. So a caller may try again once that endpoint is back. Compze's own delivery does: an exactly-once<br/>
/// tessage is delivered again, and the receiver drops a copy it already has.</remarks>
public class PeerUnreachableException : Exception
{
   //review-naming: PeerUnreachableException, for an exchange that failed on the wire before its answer came back. "Peer" is
   //   the word the peer memory uses for another endpoint; EndpointUnreachableException is the other candidate.
   //   (unmappable-advertised-types, 2026-11-28)

   internal PeerUnreachableException(EndpointAddress address, Exception wireFailure)
      : base($"Could not reach the endpoint at {address.Uri}: the exchange failed on the wire, before its answer came back. Nothing listens at that address, the connection broke while the endpoint answered, or no answer came in time. Whether it got the tessage is unknown.", wireFailure) {}
}
