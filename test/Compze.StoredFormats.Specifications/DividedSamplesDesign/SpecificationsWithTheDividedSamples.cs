using Compze.Abstractions;
using Compze.StoredFormats.Specifications.TheStoredTypes;

namespace Compze.StoredFormats.Specifications.DividedSamplesDesign;

///<summary>How specifications read with the design. None runs: the design has no implementation yet.</summary>
static class SpecificationsWithTheDividedSamples
{
   static readonly EntityId AnOrder = new(Guid.Parse("4c2f8a1e-7b3d-4e9a-8f6c-1d5b2a9e0c37"));
   static readonly EntityId ACustomer = new(Guid.Parse("9e1b7c4a-2f8d-4a6e-b3c5-7d0f1e2a8b94"));
   static readonly EntityId AProduct = new(Guid.Parse("2a6d9f3b-8c1e-4b7a-9d2f-5e8c0b3a7f16"));

   ///<summary>Our own <see cref="What_earlier_builds_of_Compze_stored"/>, which covers all four stores: only the third argument is new.</summary>
   internal static void What_earlier_builds_of_Compze_stored_reads_back(OrderSnapshot anOrderWithEveryMemberSet) =>
      ISerializationSamples.FromFolder("SerializationSamples",
                                       types => types.MapTypesFromAssemblyContaining<ShipOrder>(),
                                       stores => stores.MemoryImageStateStore().TeventStore().Tessaging().DocumentDb())
                           .Snapshot<Order, OrderSnapshot>("order", anOrderWithEveryMemberSet)
                           .Tevent<Order>(new OrderTevent.Placed(AnOrder, ACustomer))
                           .Tevent<Order>(new OrderTevent.LineAdded(AnOrder, AProduct, quantity: 2, price: 6.25m))
                           .Tessage(new OrderTevent.Placed(AnOrder, ACustomer))
                           .Tessage(new OrderTevent.LineAdded(AnOrder, AProduct, quantity: 2, price: 6.25m))
                           .Tessage(new ShipOrder(AnOrder, carrier: "Posten"))
                           .Document(new OrderSummary(AnOrder, total: 12.50m))
                           .AssertEachReadsBack();

   ///<summary>As JAStudio's: snapshots in JSON files, and nothing else. It would reference one store's testing package, not all four stores.</summary>
   internal static void What_an_application_with_only_a_memory_image_stored_reads_back(OrderSnapshot anOrderWithEveryMemberSet) =>
      ISerializationSamples.FromFolder("SerializationSamples",
                                       [typeof(Order).Assembly],
                                       stores => stores.MemoryImageStateStore())
                           .Snapshot<Order, OrderSnapshot>("order", anOrderWithEveryMemberSet)
                           .AssertEachReadsBack();
}
