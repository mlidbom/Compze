using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Abstractions.Serialization;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using static Compze.Must.MustActions;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_reading_a_stored_member_the_type_doesnt_have : SerializerTest
{
   const string StoredWithADiscount = """{ "Total": 100, "Discount": 30 }""";

   [PCTSerializer] public void the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => DocumentSerializer.Deserialize<Order>(StoredWithADiscount)).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [PCTSerializer] public void in_a_member_the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => DocumentSerializer.Deserialize<OrderHolder>("""{ "Order": { "Total": 100, "Discount": 30 } }""")).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [PCTSerializer] public void read_through_its_constructor_the_read_fails_naming_the_attribute_that_would_have_the_member_skipped() =>
      Invoking(() => DocumentSerializer.Deserialize<OrderOfAConstructor>(StoredWithADiscount)).Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Discount")]""");

   [PCTSerializer] public void stored_in_another_letter_case_it_is_never_lost_Newtonsoft_reads_it_and_System_Text_Json_refuses_it()
   {
      const string storedInCamelCase = """{ "total": 100 }""";
      if(PCTSerializerAttribute.Serializer == Serializer.Newtonsoft)
         DocumentSerializer.Deserialize<Order>(storedInCamelCase).Total.Must().Be(100);
      else
         Invoking(() => DocumentSerializer.Deserialize<Order>(storedInCamelCase)).Must().Throw<Exception>().Which.Message.Must().Contain("total");
   }

   [PCTSerializer] public void that_the_type_names_as_removed_the_member_is_skipped_and_the_rest_read() =>
      DocumentSerializer.Deserialize<OrderThatDroppedItsDiscount>(StoredWithADiscount).Total.Must().Be(100);

   [PCTSerializer] public void that_the_type_names_as_removed_and_reads_through_its_constructor_the_member_is_skipped_and_the_rest_read() =>
      DocumentSerializer.Deserialize<OrderReadThroughItsConstructor>(StoredWithADiscount).Total.Must().Be(100);

   [PCTSerializer] public void that_a_base_type_names_as_removed_the_member_is_skipped_and_the_rest_read() =>
      DocumentSerializer.Deserialize<GiftOrder>("""{ "Total": 100, "Discount": 30, "Recipient": "Kana" }""").Recipient.Must().Be("Kana");

   [PCTSerializer] public void a_removed_spelling_leaves_a_JsonElement_constructor_parameter_bound_to_its_current_JsonPropertyName() =>
      DocumentSerializer.Deserialize<RenamedDetails>("""{ "DETAILS": [1, 2], "details": { "total": 100 } }""")
                        .Details.GetProperty("total").GetInt32().Must().Be(100);

   [RemovedMembers("DETAILS")]
   [method: JsonConstructor]
   readonly record struct RenamedDetails([property: JsonPropertyName("details")] JsonElement Details);

   [PCTSerializer] public void a_member_the_type_names_as_removed_is_not_written() =>
      DocumentSerializer.Serialize(new OrderThatDroppedItsDiscount { Total = 100 }).Must().Satisfy(it => !it.Contains("Discount", StringComparison.Ordinal));

   [PCTSerializer] public void a_type_that_names_as_removed_a_member_it_still_has_fails_saying_so() =>
      Invoking(() => DocumentSerializer.Deserialize<OrderThatStillHasWhatItNamesAsRemoved>(StoredWithADiscount)).Must().Throw<Exception>().Which.ToString().Must().Contain("still has a member of that name");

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
