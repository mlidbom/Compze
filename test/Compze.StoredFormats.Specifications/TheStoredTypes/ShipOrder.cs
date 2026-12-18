using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

///<summary>A tommand on Compze's base class of exactly-once tommands, which an endpoint keeps in its outbox and its inbox.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class ShipOrder(EntityId order, Option<string> carrier) : Remotable.ExactlyOnce.Tommand
{
   public EntityId Order { get; private set; } = order;
   public Option<string> Carrier { get; private set; } = carrier;
}

///<summary>A document the document db keeps.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class OrderSummary(EntityId order, decimal total)
{
   public EntityId Order { get; private set; } = order;
   public decimal Total { get; private set; } = total;
}
