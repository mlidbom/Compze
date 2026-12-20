using Compze.SerializedData;

[assembly: SerializedDataVersion(1)]

namespace AnApplication;

///<summary>A stored type of an application, after three of its members were renamed in version 1 of its assembly's serialized data.<br/>
/// Data that was stored before the rename, at version 0, has them as <c>Offer</c>, <c>Kept</c> and <c>WhyRefused</c>.</summary>
///<remarks>On a positional record, the declaration targets the property: <c>[property: RenamedFrom("Offer", version: 1)] Guid MessageId</c>.</remarks>
public sealed class ReceiptSnapshot
{
   ///<summary>Creates the snapshot of a receipt.</summary>
   public ReceiptSnapshot(Guid messageId, bool accepted, string? refusalReason)
   {
      MessageId = messageId;
      Accepted = accepted;
      RefusalReason = refusalReason;
   }

   ///<summary>The message that the receipt is for.</summary>
   [RenamedFrom("Offer", version: 1)] public Guid MessageId { get; }

   ///<summary>Whether the message was accepted.</summary>
   [RenamedFrom("Kept", version: 1)] public bool Accepted { get; }

   ///<summary>Why the message was refused, or null if it was accepted.</summary>
   [RenamedFrom("WhyRefused", version: 1)] public string? RefusalReason { get; }
}
