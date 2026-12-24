using Compze.Abstractions;
using Compze.Tessaging.Typermedia;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Typermedia;

namespace Compze.Tests.Integration.CQRS.TaggregateStores.Orders;

///<summary>A taggregate each of whose tevents is an exactly-once tevent.</summary>
public sealed class Order : Taggregate<Order, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
{
   //An order has no state, so no tevent has an applier.
   static readonly TeventRouting<Order, IOrderTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IOrderTevent>());

   protected override TeventRouting TeventAppliers => Appliers;

   internal Order(TaggregateDependencies dependencies) : base(dependencies) {}

   internal static void Place(ITaggregateStoreUpdater taggregates, EntityId id) => taggregates.Create<Order>().Publish(new OrderTevent.Placed(id));

   ///<summary>Places the order through the tevent store's local typermedia API.</summary>
   internal static void Place(ILocalTypermediaNavigatorSession navigator, EntityId id) =>
      navigator.Execute(new TeventStoreApi().Tommands.Create<Order>()).Publish(new OrderTevent.Placed(id));
}
