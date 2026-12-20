using Compze.SerializedData;
using MemoryPack;

namespace Compze.SerializedDataMigrations.Specifications.TheStoredTypes;

///<summary>A receipt for a message, as the build of version 1 has it: its three members were renamed in version 1, and data stored at<br/>
/// version 0 has them as <c>Offer</c>, <c>Kept</c> and <c>WhyRefused</c>, as <see cref="ReceiptAsOfVersion0"/> has them. The application<br/>
/// stores it in its memory image, in its tevent store and in its document db, and sends it in its tessages.</summary>
[MemoryPackable]
public sealed partial class Receipt : IEquatable<Receipt>
{
   public Receipt(Guid messageId, bool accepted, string? refusalReason)
   {
      MessageId = messageId;
      Accepted = accepted;
      RefusalReason = refusalReason;
   }

   [RenamedFrom("Offer", version: ApplicationBuilds.Version1)] public Guid MessageId { get; }
   [RenamedFrom("Kept", version: ApplicationBuilds.Version1)] public bool Accepted { get; }
   [RenamedFrom("WhyRefused", version: ApplicationBuilds.Version1)] public string? RefusalReason { get; }

   ///<summary>The receipt as the build of version 0 had it.</summary>
   public ReceiptAsOfVersion0 AsOfVersion0() => new(MessageId, Accepted, RefusalReason);

   public bool Equals(Receipt? other) => other is not null && MessageId == other.MessageId && Accepted == other.Accepted && RefusalReason == other.RefusalReason;
   public override bool Equals(object? obj) => Equals(obj as Receipt);
   public override int GetHashCode() => HashCode.Combine(MessageId, Accepted, RefusalReason);
   public override string ToString() => $"{MessageId} {(Accepted ? "accepted" : $"refused: {RefusalReason}")}";
}

///<summary>A <see cref="Receipt"/> as the build of version 0 had it, before its members were renamed.</summary>
[MemoryPackable]
public sealed partial class ReceiptAsOfVersion0
{
   public ReceiptAsOfVersion0(Guid offer, bool kept, string? whyRefused)
   {
      Offer = offer;
      Kept = kept;
      WhyRefused = whyRefused;
   }

   public Guid Offer { get; }
   public bool Kept { get; }
   public string? WhyRefused { get; }

   ///<summary>The receipt as the build of version 1 has it.</summary>
   public Receipt AsOfVersion1() => new(Offer, Kept, WhyRefused);
}
