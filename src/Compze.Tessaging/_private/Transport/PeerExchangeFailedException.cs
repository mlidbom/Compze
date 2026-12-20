using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A failed exchange with a peer. Delivery and discovery recognize this at the transport boundary so a new<br/>
/// caller-visible outcome cannot accidentally escape their retry policies and stop the endpoint.</summary>
sealed class PeerExchangeFailedException : Exception
{
   internal Exception CallerException { get; }

   internal PeerExchangeFailedException(Exception callerException) : base(callerException.Message, callerException) => CallerException = callerException;

   internal static PeerExchangeFailedException FromSendPreparationFailure(string details, Exception? cause = null) =>
      new(new TessageNotExecutedException(details, cause));

   internal static PeerExchangeFailedException FromMissingReply(EndpointAddress address, Exception cause) =>
      new(new TessageOutcomeUnknownException($"The exchange with {address.Uri} ended without a definitive reply.", cause));
}
