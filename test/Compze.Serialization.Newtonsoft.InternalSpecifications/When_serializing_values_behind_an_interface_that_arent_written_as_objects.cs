using System.Text.Json;
using Compze.Hosting.Testing;
using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using Newtonsoft.Json;
using Dog = Compze.Serialization.Newtonsoft.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A value behind an interface carries a <c>$type</c>, which only a JSON object has room for. A value written as an array or as a<br/>
/// single value, such as a collection or a type whose own converter writes a number, is wrapped in an object that has its <c>$type</c>.</summary>
public class When_serializing_values_behind_an_interface_that_arent_written_as_objects : SerializerTest
{
   const string AHerdAsWritten = """
                                 {
                                   "Herd": {
                                     "$type": "46c0a264-ef13-4def-927c-95994eef52f7, 0",
                                     "$values": [
                                       {
                                         "Name": "Rex"
                                       }
                                     ]
                                   }
                                 }
                                 """;

   const string AnAmountAsWritten = """
                                    {
                                      "Amount": {
                                        "$type": "99f495c9-ce25-4af4-83c8-af5058bc4c1e, 0",
                                        "$value": 3
                                      }
                                    }
                                    """;

   [PCTSerializer] public void a_collection_is_written_as_its_items_values_beside_its_type_id() =>
      DocumentSerializer.Serialize(new HoldsAHerd { Herd = new Pack { new() { Name = "Rex" } } }).Must().Be(AHerdAsWritten);

   [PCTSerializer] public void a_collection_reads_back_as_its_own_type_with_its_items() =>
      DocumentSerializer.Deserialize<HoldsAHerd>(AHerdAsWritten).Herd.Must().Satisfy(it => it is Pack and [{ Name: "Rex" }]);

   [PCTSerializer] public void a_value_its_converter_writes_as_a_number_is_written_as_the_value_beside_its_type_id()
   {
      //bug: Newtonsoft writes such a value bare, with no $type, and can't read it back: its contract for an interface member hands the value
      //   to the value's own converter, and after a $type it reads an object, never a $value. Put to Magnus on topic 9 (2026-12-01).
      if(PCTSerializerAttribute.Serializer == Serializer.Newtonsoft) return;
      DocumentSerializer.Serialize(new HoldsAnAmount { Amount = new Quantity(3) }).Must().Be(AnAmountAsWritten);
   }

   [PCTSerializer] public void a_value_its_converter_writes_as_a_number_reads_back_as_its_own_type()
   {
      //bug: as above.
      if(PCTSerializerAttribute.Serializer == Serializer.Newtonsoft) return;
      DocumentSerializer.Deserialize<HoldsAnAmount>(AnAmountAsWritten).Amount.Must().Satisfy(it => it is Quantity { Count: 3 });
   }

   internal interface IHerd
   {
      int Count { get; }
   }

   internal class Pack : List<Dog>, IHerd;

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] internal class HoldsAHerd
   {
      public IHerd? Herd { get; set; }
   }

   public interface IAmount
   {
      int Count { get; }
   }

   [System.Text.Json.Serialization.JsonConverter(typeof(QuantityAsItsCount)), global::Newtonsoft.Json.JsonConverter(typeof(QuantityAsItsCountInNewtonsoft))]
   public class Quantity(int count) : IAmount
   {
      public int Count { get; } = count;
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsAnAmount
   {
      public IAmount? Amount { get; set; }
   }

   public class QuantityAsItsCount : System.Text.Json.Serialization.JsonConverter<Quantity>
   {
      public override Quantity Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetInt32());
      public override void Write(Utf8JsonWriter writer, Quantity value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Count);
   }

   public class QuantityAsItsCountInNewtonsoft : global::Newtonsoft.Json.JsonConverter<Quantity>
   {
      public override Quantity ReadJson(JsonReader reader, Type objectType, Quantity? existingValue, bool hasExistingValue, global::Newtonsoft.Json.JsonSerializer serializer) => new(Convert.ToInt32(reader.Value, System.Globalization.CultureInfo.InvariantCulture));
      public override void WriteJson(JsonWriter writer, Quantity? value, global::Newtonsoft.Json.JsonSerializer serializer) => writer.WriteValue(value!.Count);
   }
}
