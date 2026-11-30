using Compze.Abstractions;
using JetBrains.Annotations;
using Compze.Tests.Infrastructure.XUnit;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>What a Compze version that had <c>TentityId</c> and <c>TaggregateId</c> stored: an id of either, in a member declared as another id<br/>
/// type, was written with the <c>$type</c> of its type's GUID. Both types were merged into <see cref="EntityId"/>.</summary>
public class Entity_ids_stored_with_the_type_GUIDs_of_TentityId_and_TaggregateId : SerializerTest
{
   const string AsAnEarlierVersionStoredThem = """
                                               {
                                                 "Ids": [
                                                   {
                                                     "Value": "10000000-0000-0000-0000-000000000000"
                                                   },
                                                   {
                                                     "$type": "a1d63763-f934-493b-ae92-aeb2f15368b7, 0",
                                                     "Value": "20000000-0000-0000-0000-000000000000"
                                                   },
                                                   {
                                                     "$type": "5d87bfa3-5f88-4d3b-8971-c994757286ce, 0",
                                                     "Value": "30000000-0000-0000-0000-000000000000"
                                                   }
                                                 ]
                                               }
                                               """;

   const string AsTheyAreWrittenNow = """
                                      {
                                        "Ids": [
                                          {
                                            "Value": "10000000-0000-0000-0000-000000000000"
                                          },
                                          {
                                            "Value": "20000000-0000-0000-0000-000000000000"
                                          },
                                          {
                                            "Value": "30000000-0000-0000-0000-000000000000"
                                          }
                                        ]
                                      }
                                      """;

   static readonly EntityId[] TheIdsStored = [new(Guid.Parse("10000000-0000-0000-0000-000000000000")),
                                               new(Guid.Parse("20000000-0000-0000-0000-000000000000")),
                                               new(Guid.Parse("30000000-0000-0000-0000-000000000000"))];

   [PCTSerializer] public void are_each_read_as_the_EntityId_of_its_value() =>
      DocumentSerializer.Deserialize<HoldingIds>(AsAnEarlierVersionStoredThem).Ids.Must().Satisfy(it => it.Select(id => id.GetType()).All(type => type == typeof(EntityId))
                                                                                                         && it.SequenceEqual(TheIdsStored));

   [PCTSerializer] public void are_written_as_EntityIds_are_now_with_no_type_GUID() =>
      DocumentSerializer.Serialize(new HoldingIds(TheIdsStored)).Must().Be(AsTheyAreWrittenNow);

   internal class HoldingIds
   {
      public HoldingIds(IEnumerable<EntityId> ids) => Ids = [..ids];
      [UsedImplicitly] HoldingIds() {}

      public List<EntityId> Ids { get; private set; } = [];
   }
}
