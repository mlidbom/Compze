using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

interface IOrderTevent<out T> : ITaggregateTevent<T> where T : IOrderTevent;

interface IOrderTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
{
   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //What an order's tevents tell their subscribers, which no specification here reads.
   interface Placed : IOrderTevent, ITaggregateCreatedTevent
   {
      EntityId Customer { get; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //What an order's tevents tell their subscribers, which no specification here reads.
   interface LineAdded : IOrderTevent
   {
      EntityId Product { get; }
      int Quantity { get; }
      decimal Price { get; }
   }
}

[UsedImplicitly] //Built by Compze, around each tevent an order publishes.
sealed class OrderTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IOrderTevent<T> where T : IOrderTevent;

abstract class OrderTevent : TaggregateTeventWithIdentity, IOrderTevent
{
   protected OrderTevent() {}
   protected OrderTevent(EntityId taggregateId) : base(taggregateId) {}

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
   internal sealed class Placed(EntityId order, EntityId customer) : OrderTevent(order), IOrderTevent.Placed
   {
      public EntityId Customer { get; private set; } = customer;
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
   internal sealed class LineAdded(EntityId order, EntityId product, int quantity, decimal price) : OrderTevent(order), IOrderTevent.LineAdded
   {
      public EntityId Product { get; private set; } = product;
      public int Quantity { get; private set; } = quantity;
      public decimal Price { get; private set; } = price;
   }
}
