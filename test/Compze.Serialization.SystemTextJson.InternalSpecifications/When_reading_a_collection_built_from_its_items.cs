using System.Collections.ObjectModel;
using System.Text.Json;
using static Compze.Must.MustActions;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

public class When_reading_a_collection_built_from_its_items : SerializerTest
{
   [XF] public void null_items_and_items_with_a_union_keep_their_positions_and_values()
   {
      var order = new Order { Lines = new([new Line { Price = 10 }, null, new Line { Price = "free" }]) };

      DocumentSerializer.Deserialize<Order>(DocumentSerializer.Serialize(order))
                        .Lines.Must().Satisfy(it => it is [{ Price.Value: 10 }, null, { Price.Value: "free" }]);
   }

   [XF] public void a_refusal_within_an_item_identifies_the_member_and_index_from_the_root_of_the_document() =>
      Invoking(() => DocumentSerializer.Deserialize<Order>("""{"Lines":[null,{"Price":{}}]}"""))
        .Must().Throw<JsonException>().Which.Message.Must().Contain("Path '$.Lines[1].Price'");

   sealed class Order
   {
      public required ReadOnlyCollection<Line?> Lines { get; init; }
   }

   sealed class Line
   {
      public required Price Price { get; init; }
   }

   union Price(int, string);
}
