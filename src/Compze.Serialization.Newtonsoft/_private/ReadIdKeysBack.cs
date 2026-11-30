using System.Collections;
using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Reads back a dictionary keyed by one of Compze's ids, an <see cref="EntityId"/>, a <see cref="TessageId"/> or an<br/>
/// <see cref="EndpointId"/>: each key is written as the <see cref="Guid"/> it holds, and read back as an id of the dictionary's key type.</summary>
///<remarks>Newtonsoft writes a key that isn't a string as its <see cref="object.ToString"/>, and reads it back only through a<br/>
/// <see cref="System.ComponentModel.TypeConverter"/>, which no id has, so without this such a dictionary is written and can't be read.</remarks>
class ReadIdKeysBack : IJsonContractModifier
{
   ///<summary>Each of Compze's id types, with how to make one of a <see cref="Guid"/>, and the <see cref="Guid"/> one holds.</summary>
   static readonly Dictionary<Type, (Func<Guid, object> Of, Func<object, Guid> GuidOf)> IdTypes = new()
   {
      [typeof(EntityId)] = (it => new EntityId(it), it => ((EntityId)it).Value),
      [typeof(TessageId)] = (it => new TessageId(it), it => ((TessageId)it).Value),
      [typeof(EndpointId)] = (it => new EndpointId(it), it => ((EndpointId)it).Value)
   };

   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonDictionaryContract { DictionaryKeyType: {} keyType, DictionaryValueType: {} valueType } dictionary && IdTypes.TryGetValue(keyType, out var id))
         dictionary.Converter = new DictionaryKeyedByIds(keyType, valueType, id.Of, id.GuidOf);
   }

   ///<summary>Writes and reads a dictionary whose keys are <paramref name="keyType"/>s and whose values are <paramref name="valueType"/>s.</summary>
   sealed class DictionaryKeyedByIds(Type keyType, Type valueType, Func<Guid, object> idOf, Func<object, Guid> guidOf) : JsonConverter
   {
      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         writer.WriteStartObject();
         foreach(DictionaryEntry entry in (IDictionary)value!)
         {
            writer.WritePropertyName(guidOf(entry.Key).ToString());
            WriteValue(writer, entry.Value, serializer);
         }
         writer.WriteEndObject();
      }

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
      {
         if(reader.TokenType == JsonToken.Null) return null;
         var dictionary = (IDictionary)Activator.CreateInstance(objectType.IsInterface ? typeof(Dictionary<,>).MakeGenericType(keyType, valueType) : objectType, nonPublic: true)!;
         while(reader.Read() && reader.TokenType == JsonToken.PropertyName)
         {
            var key = idOf(Guid.Parse((string)reader.Value!));
            reader.Read();
            dictionary.Add(key, serializer.Deserialize(reader, valueType));
         }

         return dictionary;
      }

      ///<summary>Writes <paramref name="value"/> as a member declared as the dictionary's value type is written: with a <c>$type</c> when it<br/>
      /// is of another type, unless the value type is a collection interface, as <see cref="WriteCollectionsBehindTheirInterfacesWithoutTypeNames"/><br/>
      /// writes those.</summary>
      void WriteValue(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         if(WriteCollectionsBehindTheirInterfacesWithoutTypeNames.IsACollectionInterface(valueType)) serializer.Serialize(writer, value);
         else serializer.Serialize(writer, value, valueType);
      }
   }
}
