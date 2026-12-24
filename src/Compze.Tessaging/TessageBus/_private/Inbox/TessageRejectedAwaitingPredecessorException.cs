using Compze.Internals.Contracts;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The inbox rejected a tessage because the declared predecessor disagrees with the last sequence number<br/>
/// admitted from this sender. The sender retries in sequence order so the missing predecessor can arrive first.<br/>
/// This protects admission order when new publications race recovery. A higher admission number can indicate<br/>
/// a lost acknowledgement for an earlier delivery.</summary>
class TessageRejectedAwaitingPredecessorException : TessageRejectedByInboxException
{
   ///<summary>The sequence number of the last tessage the inbox admitted from the sender's delivery stream, at rejection.</summary>
   internal long LastAdmittedSequenceNumber { get; }

   internal TessageRejectedAwaitingPredecessorException(TransportTessage.Incoming tessage, long lastAdmittedSequenceNumber)
      : base($"The inbox rejected tessage {tessage.TessageId} at {tessage.DeliveryStreamPosition._assert().NotNull()}: " +
             $"its predecessor in the stream has not been admitted yet: the last admitted is {lastAdmittedSequenceNumber}. The sender's sequence-ordered retry will redeliver the stream in order.") =>
      LastAdmittedSequenceNumber = lastAdmittedSequenceNumber;
}
