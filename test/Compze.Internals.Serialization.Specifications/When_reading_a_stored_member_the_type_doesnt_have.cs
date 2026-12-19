using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;
using static Compze.Must.MustActions;

namespace Compze.Internals.Serialization.Specifications;

public class When_reading_a_stored_member_the_type_doesnt_have : SerializerTest
{
   const string StoredWithADiscount = """{ "Total": 100, "Discount": 30 }""";

   [XF] public void the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => Serializer.Deserialize<Order>(StoredWithADiscount)).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [XF] public void in_a_member_the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => Serializer.Deserialize<OrderHolder>("""{ "Order": { "Total": 100, "Discount": 30 } }""")).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [XF] public void read_through_its_constructor_the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => Serializer.Deserialize<OrderOfAConstructor>(StoredWithADiscount)).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [XF] public void stored_in_another_letter_case_the_read_fails_naming_it() =>
      Invoking(() => Serializer.Deserialize<Order>("""{ "total": 100 }""")).Must().Throw<Exception>().Which.Message.Must().Contain("total");

   [XF] public void that_the_type_names_as_removed_the_member_is_skipped_and_the_rest_read() =>
      Serializer.Deserialize<OrderThatDroppedItsDiscount>(StoredWithADiscount).Total.Must().Be(100);

   [XF] public void that_the_type_names_as_removed_and_reads_through_its_constructor_the_member_is_skipped_and_the_rest_read() =>
      Serializer.Deserialize<OrderReadThroughItsConstructor>(StoredWithADiscount).Total.Must().Be(100);

   [XF] public void that_a_base_type_names_as_removed_the_member_is_skipped_and_the_rest_read() =>
      Serializer.Deserialize<GiftOrder>("""{ "Total": 100, "Discount": 30, "Recipient": "Kana" }""").Recipient.Must().Be("Kana");

   [XF] public void a_removed_spelling_leaves_a_JsonElement_constructor_parameter_bound_to_its_current_JsonPropertyName() =>
      Serializer.Deserialize<RenamedDetails>("""{ "DETAILS": [1, 2], "details": { "total": 100 } }""")
                .Details.GetProperty("total").GetInt32().Must().Be(100);

   [RemovedMembers("DETAILS")]
   [method: JsonConstructor]
   readonly record struct RenamedDetails([property: JsonPropertyName("details")] JsonElement Details);

   [XF] public void a_member_the_type_names_as_removed_is_not_written() =>
      Serializer.Serialize(new OrderThatDroppedItsDiscount { Total = 100 }).Must().Satisfy(it => !it.Contains("Discount", StringComparison.Ordinal));

   [XF] public void a_type_that_names_as_removed_a_member_it_still_has_fails_saying_so() =>
      Invoking(() => Serializer.Deserialize<OrderThatStillHasWhatItNamesAsRemoved>(StoredWithADiscount)).Must().Throw<Exception>().Which.ToString().Must().Contain("still has a member of that name");

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class Order
   {
      public int Total { get; set; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderHolder
   {
      public Order Order { get; set; } = new();
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderOfAConstructor
   {
      public OrderOfAConstructor(int total) => Total = total;
      public int Total { get; }
   }

   [RemovedMembers("Discount"), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderThatDroppedItsDiscount
   {
      public int Total { get; set; }
   }

   [RemovedMembers("Discount"), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderReadThroughItsConstructor
   {
      public OrderReadThroughItsConstructor(int total) => Total = total;
      public int Total { get; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class GiftOrder : OrderThatDroppedItsDiscount
   {
      public string Recipient { get; set; } = "";
   }

   [RemovedMembers("Discount"), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderThatStillHasWhatItNamesAsRemoved
   {
      public int Total { get; set; }
      public int Discount { get; set; }
   }
}
