using Compze.SerializedData;

#pragma warning disable // Documentation example code: the stored types of an application, which declare how their serialization changed.
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

//This assembly, of Compze's documentation examples, declares the version of the example below. An application's assembly declares its own.
#region version
[assembly: SerializedDataVersion(2)]
#endregion

// ReSharper disable once CheckNamespace
namespace Compze.Documentation.SerializedData.SerializedDataVersions;

#region renamed
public class Receipt
{
   public Receipt(Guid messageId, bool accepted, string? refusalReason)
   {
      MessageId = messageId;
      Accepted = accepted;
      RefusalReason = refusalReason;
   }

   [RenamedFrom("Offer", version: 1)] public Guid MessageId { get; }
   [RenamedFrom("Kept", version: 1)] public bool Accepted { get; }
   [RenamedFrom("WhyRefused", version: 1)] public string? RefusalReason { get; }
}
#endregion

#region removed
[RemovedMember("Discount", version: 2)]
public class OrderSnapshot
{
   public OrderSnapshot(Guid id, decimal total)
   {
      Id = id;
      Total = total;
   }

   public Guid Id { get; }
   public decimal Total { get; }
}
#endregion
