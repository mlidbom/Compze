using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using SystemTextJsonExtensionData = System.Text.Json.Serialization.JsonExtensionDataAttribute;
using NewtonsoftExtensionData = Newtonsoft.Json.JsonExtensionDataAttribute;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A type with extension data of its own, a dictionary of <see cref="object"/>s with each serializer's attribute on it, keeps the stored<br/>
/// members it has no member for, and writes them back as they were stored.</summary>
public class When_a_type_keeps_the_stored_members_it_doesnt_have : SerializerTest
{
   const string StoredWithMembersTheTypeDoesntHave = """
                                                     {
                                                       "Total": 100,
                                                       "Discount": 30,
                                                       "Note": "gift",
                                                       "Lines": [
                                                         1,
                                                         2
                                                       ],
                                                       "Address": {
                                                         "City": "Kobe"
                                                       }
                                                     }
                                                     """;

   [PCTSerializer] public void they_are_read_into_its_extension_data() =>
      DocumentSerializer.Deserialize<OrderKeepingWhatItDoesntHave>(StoredWithMembersTheTypeDoesntHave).Kept.Keys.Order().ToList().Must().SequenceEqual(["Address", "Discount", "Lines", "Note"]);

   [PCTSerializer] public void they_are_written_back_as_they_were_stored() =>
      DocumentSerializer.Serialize(DocumentSerializer.Deserialize<OrderKeepingWhatItDoesntHave>(StoredWithMembersTheTypeDoesntHave)).Must().Be(StoredWithMembersTheTypeDoesntHave);

   [PCTSerializer] public void read_through_its_constructor_they_are_written_back_as_they_were_stored() =>
      DocumentSerializer.Serialize(DocumentSerializer.Deserialize<OrderReadThroughItsConstructor>(StoredWithMembersTheTypeDoesntHave)).Must().Be(StoredWithMembersTheTypeDoesntHave);

   [PCTSerializer] public void in_extension_data_that_is_null_until_read_they_are_written_back_as_they_were_stored() =>
      DocumentSerializer.Serialize(DocumentSerializer.Deserialize<OrderWithExtensionDataNullUntilRead>(StoredWithMembersTheTypeDoesntHave)).Must().Be(StoredWithMembersTheTypeDoesntHave);

   [PCTSerializer] public void a_member_the_type_puts_in_its_extension_data_itself_is_written() =>
      DocumentSerializer.Serialize(new OrderKeepingWhatItDoesntHave { Total = 100, Kept = { ["Note"] = "gift" } }).Must().Be("""
                                                                                                                       {
                                                                                                                         "Total": 100,
                                                                                                                         "Note": "gift"
                                                                                                                       }
                                                                                                                       """);

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderKeepingWhatItDoesntHave
   {
      public int Total { get; set; }
      [SystemTextJsonExtensionData, NewtonsoftExtensionData] public Dictionary<string, object> Kept { get; set; } = new();
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderReadThroughItsConstructor
   {
      public OrderReadThroughItsConstructor(int total) => Total = total;
      public int Total { get; }
      [SystemTextJsonExtensionData, NewtonsoftExtensionData] public Dictionary<string, object> Kept { get; set; } = new();
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class OrderWithExtensionDataNullUntilRead
   {
      public int Total { get; set; }
      [SystemTextJsonExtensionData, NewtonsoftExtensionData] public IDictionary<string, object>? Kept { get; set; }
   }
}
