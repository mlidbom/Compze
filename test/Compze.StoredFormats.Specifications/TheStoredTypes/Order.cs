using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

#pragma warning disable CA1812 //Built by a store, through reflection, never by the specifications.

///<summary>An order: a taggregate whose tevents the tevent store keeps, and an exactly-once endpoint keeps in its outbox and inbox,<br/>
/// and which a memory image state store keeps as an <see cref="OrderSnapshot"/>.</summary>
sealed class Order : Taggregate<Order, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>, ISnapshotable<Order, OrderSnapshot>
{
   static readonly TeventRouting<Order, IOrderTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IOrderTevent>());

   protected override TeventRouting TeventAppliers => Appliers;

   public Order(TaggregateDependencies dependencies) : base(dependencies) {}

   public OrderSnapshot TakeSnapshot() => OrderSnapshot.Empty(Id);

   public void RestoreFrom(OrderSnapshot snapshot) => RestoreIdentity(snapshot.Id);
}
