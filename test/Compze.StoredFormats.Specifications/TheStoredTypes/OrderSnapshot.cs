using Compze.Abstractions;
using Compze.SystemBX.CollectionsBX.GenericBX;
using JetBrains.Annotations;

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

///<summary>An <see cref="Order"/>'s whole state, as a memory image state store keeps it: a member of each kind of value whose stored form<br/>
/// Compze decides, Compze's own values and the forms its serializer gives values behind a declared type.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class OrderSnapshot(
   EntityId id,
   Option<string> note,
   Option<string> coupon,
   ImmutableValueEqualityList<string> tags,
   IReadOnlyDictionary<EntityId, int> quantitiesByProduct,
   IReadOnlyList<IOrderLine> lines,
   IReadOnlyList<string> giftWrapped,
   object reference,
   DateTimeOffset placedAt,
   decimal total,
   OrderStatus status)
{
   public EntityId Id { get; } = id;

   ///<summary>An <see cref="Option{T}"/>: <see cref="Option{T}.Some"/> in one sample and <see cref="Option{T}.None"/> in another.</summary>
   public Option<string> Note { get; } = note;

   ///<summary>An <see cref="Option{T}"/>: <see cref="Option{T}.None"/> in one sample and <see cref="Option{T}.Some"/> in another.</summary>
   public Option<string> Coupon { get; } = coupon;

   public ImmutableValueEqualityList<string> Tags { get; } = tags;

   ///<summary>A dictionary keyed by <see cref="EntityId"/>s.</summary>
   public IReadOnlyDictionary<EntityId, int> QuantitiesByProduct { get; } = quantitiesByProduct;

   ///<summary>Values behind an interface, each written with its type id.</summary>
   public IReadOnlyList<IOrderLine> Lines { get; } = lines;

   ///<summary>An array behind a collection interface, which is written with its type.</summary>
   public IReadOnlyList<string> GiftWrapped { get; } = giftWrapped;

   ///<summary>A value behind <see cref="object"/>, written with its type id.</summary>
   public object Reference { get; } = reference;

   public DateTimeOffset PlacedAt { get; } = placedAt;
   public decimal Total { get; } = total;
   public OrderStatus Status { get; } = status;

   internal static OrderSnapshot Empty(EntityId id) =>
      new(id, Option.None, Option.None, [], new Dictionary<EntityId, int>(), [], [], new OrderLine(id, 0), DateTimeOffset.MinValue, 0, OrderStatus.Placed);
}

interface IOrderLine
{
   EntityId Product { get; }
}

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class OrderLine(EntityId product, int quantity) : IOrderLine
{
   public EntityId Product { get; } = product;
   public int Quantity { get; } = quantity;
}

enum OrderStatus
{
   Placed,
   Shipped
}
