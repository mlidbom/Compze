using Compze.Abstractions;
using Compze.DocumentDb.Testing;
using Compze.Serialization.Testing;
using Compze.StoredFormats.Specifications.TheStoredTypes;
using Compze.Tessaging.Testing;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.Tessaging.Testing;
using Compze.Teventive.TeventStore.Testing;

namespace Compze.StoredFormats.Specifications;

///<summary>What Compze itself decides of what its consumers' stores hold: the tevent store's wrapper, the members of Compze's tessage and<br/>
/// tevent base classes, how Compze's own values, such as <see cref="EntityId"/> and <see cref="Option{T}"/>, are written, and the forms<br/>
/// Compze's serializer gives values behind a declared type. Each is in the samples earlier builds of Compze wrote, beside this file, and<br/>
/// every later build must read them back with nothing lost: a change to one breaks every consumer's stored data.</summary>
///<remarks>A change to one of these forms on purpose deletes the samples it no longer reads, with a changelog entry that tells consumers that<br/>
/// what their stores hold no longer reads.</remarks>
public class What_earlier_builds_of_Compze_stored
{
   //todo: Compze's internal stored tessages, such as ScheduledTeventPublication, have no samples: the public API can't build them.
   static readonly EntityId AnOrder = new(Guid.Parse("4c2f8a1e-7b3d-4e9a-8f6c-1d5b2a9e0c37"));
   static readonly EntityId ACustomer = new(Guid.Parse("9e1b7c4a-2f8d-4a6e-b3c5-7d0f1e2a8b94"));
   static readonly EntityId AProduct = new(Guid.Parse("2a6d9f3b-8c1e-4b7a-9d2f-5e8c0b3a7f16"));
   static readonly string[] InABox = ["box"];

   [XF] public void reads_back_with_nothing_lost() =>
      ISerializationSamples.FromFolder("SerializationSamples",
                                       types => types.MapTypesFromAssemblyContaining<ShipOrder>(),
                                       stores => stores.MemoryImageStateStore().TeventStore().Tessaging().DocumentDb())
                           .Snapshot<Order, OrderSnapshot>("order", new OrderSnapshot(AnOrder,
                                                                                      note: "Leave it at the door",
                                                                                      coupon: Option.None,
                                                                                      tags: ["gift", "express"],
                                                                                      quantitiesByProduct: new Dictionary<EntityId, int> { [AProduct] = 2 },
                                                                                      lines: [new OrderLine(AProduct, quantity: 2)],
                                                                                      giftWrapped: InABox,
                                                                                      reference: new OrderLine(ACustomer, quantity: 1),
                                                                                      placedAt: new DateTimeOffset(2026, 12, 18, 19, 30, 0, TimeSpan.FromHours(1)),
                                                                                      total: 12.50m,
                                                                                      status: OrderStatus.Shipped))
                           .Snapshot<Order, OrderSnapshot>("order", new OrderSnapshot(AnOrder,
                                                                                      note: Option.None,
                                                                                      coupon: "SPRING",
                                                                                      tags: ["gift"],
                                                                                      quantitiesByProduct: new Dictionary<EntityId, int> { [AProduct] = 1 },
                                                                                      lines: [new OrderLine(AProduct, quantity: 1)],
                                                                                      giftWrapped: InABox,
                                                                                      reference: new OrderLine(ACustomer, quantity: 1),
                                                                                      placedAt: new DateTimeOffset(2026, 12, 18, 19, 30, 0, TimeSpan.FromHours(1)),
                                                                                      total: 6.25m,
                                                                                      status: OrderStatus.Placed))
                           .Tevent<Order>(new OrderTevent.Placed(AnOrder, ACustomer))
                           .Tevent<Order>(new OrderTevent.LineAdded(AProduct, quantity: 2, price: 6.25m))
                           .Tessage<Order>(new OrderTevent.Placed(AnOrder, ACustomer))
                           .Tessage<Order>(new OrderTevent.LineAdded(AProduct, quantity: 2, price: 6.25m))
                           .Tessage(new CarrierDelayed(carrier: "Posten"))
                           .Tessage(new ShipOrder(AnOrder, carrier: "Posten"))
                           .Document(new OrderSummary(AnOrder, total: 12.50m))
                           .AssertEachReadsBack();
}
