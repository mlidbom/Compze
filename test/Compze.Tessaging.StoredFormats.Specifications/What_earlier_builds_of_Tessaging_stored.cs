using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Tessaging.StoredFormats.Specifications.TheStoredTypes;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.StoredFormats.Specifications;

///<summary>What Tessaging itself decides of what its consumers' endpoints store in their outboxes and inboxes: the members of its tessage base<br/>
/// classes, the wrapper it publishes a tevent in, and how Compze's own values, such as <see cref="EntityId"/> and <see cref="Option{T}"/>, are<br/>
/// written. Each is in the samples earlier builds wrote, beside this file, and every later build must read them back with nothing lost: a<br/>
/// change to one breaks every consumer's stored tessages.</summary>
///<remarks>A change to one of these forms on purpose deletes the samples it no longer reads, with a changelog entry that tells consumers that<br/>
/// what their endpoints store no longer reads.</remarks>
public class What_earlier_builds_of_Tessaging_stored
{
   //todo: Compze's internal stored tessages, such as ScheduledTeventPublication, have no samples: the public API can't build them.
   static readonly EntityId AnOrder = new(Guid.Parse("4c2f8a1e-7b3d-4e9a-8f6c-1d5b2a9e0c37"));

   [XF] public void reads_back_with_nothing_lost() =>
      ISerializationSamples.FromFolder("SerializationSamples",
                                       types => types.MapTypesFromAssemblyContaining<ShipOrder>(),
                                       requireSampleOf: type => type.IsAssignableTo(typeof(IAtLeastOnceTessage)),
                                       declareForeignTypes: types => types.MapTypesFromAssemblyContaining<IExactlyOnceTevent>())
                           .Sample(new CarrierDelayed(carrier: "Posten"))
                           .Sample(PublisherTevent.WrapTevent(new CarrierDelayed(carrier: "Posten")))
                           .Sample(new ShipOrder(AnOrder, carrier: "Posten"))
                           .AssertEachReadsBack();
}
