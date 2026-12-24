using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.CQRS.TaggregateStores.Orders;

public class OrderTevent : TaggregateTeventWithIdentity, IOrderTevent
{
   OrderTevent(EntityId orderId) : base(orderId) {}

   public class Placed(EntityId orderId) : OrderTevent(orderId), IOrderTevent.IPlaced;
}

public class OrderTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), IOrderTevent<TTevent> where TTevent : IOrderTevent;
