using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>The receiver's inbox refused an exactly-once tessage this endpoint delivered, since the predecessor it declared isn't<br/>
/// the last tessage the inbox admitted from this endpoint's delivery stream to it, and said which that is:<br/>
/// <see cref="LastAdmittedSequenceNumber"/>. The inbox registered nothing, so delivering it again duplicates nothing.</summary>
sealed class DeliveryRefusedAwaitingItsPredecessorException : TessageNotExecutedException
{
   ///<summary>The sequence number of the last tessage the receiver's inbox admitted from this endpoint's delivery stream to it.</summary>
   internal long LastAdmittedSequenceNumber { get; }

   internal DeliveryRefusedAwaitingItsPredecessorException(string details, long lastAdmittedSequenceNumber) : base(details) =>
      LastAdmittedSequenceNumber = lastAdmittedSequenceNumber;
}
