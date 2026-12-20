using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>The inbox rejected an exactly-once tessage because its declared predecessor did not match<br/>
/// <see cref="LastAdmittedSequenceNumber"/>. No tessage was registered, so the sender can retry delivery.</summary>
sealed class DeliveryRejectedAwaitingPredecessorException : TessageNotExecutedException
{
   ///<summary>The sequence number of the last tessage the receiver's inbox admitted from this endpoint's delivery stream to it.</summary>
   internal long LastAdmittedSequenceNumber { get; }

   internal DeliveryRejectedAwaitingPredecessorException(string details, long lastAdmittedSequenceNumber) : base(details) =>
      LastAdmittedSequenceNumber = lastAdmittedSequenceNumber;
}
