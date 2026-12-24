using Compze.Abstractions;
using JetBrains.Annotations;

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

///<summary>A document the document db keeps.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class OrderSummary(EntityId order, decimal total)
{
   public EntityId Order { get; private set; } = order;
   public decimal Total { get; private set; } = total;
}
