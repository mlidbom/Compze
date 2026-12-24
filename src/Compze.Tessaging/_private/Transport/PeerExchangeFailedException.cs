using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A failed exchange with a peer. Delivery and discovery recognize this at the transport boundary so a new<br/>
/// caller-visible outcome cannot accidentally escape their retry policies and stop the endpoint.</summary>
sealed class PeerExchangeFailedException : Exception
{
   internal Exception CallerException { get; }

   ///<summary>Whether the peer rejected the request because it is stopping: its handler never ran.</summary>
   internal bool IsPeerStopping => CallerException is EndpointStoppingBeforeExecutionException;

   ///<summary>Whether no process that serves the peer's address could be reached, so that the request was never sent. The peer's next process<br/>
   /// may be reachable a moment later, and so may this one. Not when a process there denied the connection, or speaks another<br/>
   /// protocol or another version of it.</summary>
   internal bool IsPeerUnreachable { get; private init; }

   internal PeerExchangeFailedException(Exception callerException) : base(callerException.Message, callerException) => CallerException = callerException;

   internal static PeerExchangeFailedException FromUnreachablePeer(string details, Exception cause) =>
      new(new TessageNotExecutedException(details, cause)) { IsPeerUnreachable = true };

   internal static PeerExchangeFailedException FromSendPreparationFailure(string details, Exception? cause = null) =>
      new(new TessageNotExecutedException(details, cause));

   internal static PeerExchangeFailedException FromMissingReply(EndpointAddress address, Exception cause) =>
      new(new TessageOutcomeUnknownException($"The exchange with {address.Uri} ended without a definitive reply.", cause));
}
