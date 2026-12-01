using System.Collections;
using System.ComponentModel;
using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Reads back a dictionary keyed by one of Compze's ids, an <see cref="EntityId"/>, a <see cref="TessageId"/> or an <see cref="EndpointId"/>:<br/>
/// each key is written as the text of its id's <see cref="Guid"/>, as <see cref="WriteIdsAsTheirGuids"/> writes an id as a value, and read<br/>
/// back as an id of the dictionary's key type.</summary>
///<remarks>Newtonsoft writes a key that isn't a string as its <see cref="object.ToString"/>, and reads it back only through a<br/>
/// <see cref="TypeConverter"/>, which no id has, so without this such a dictionary is written and can't be read.</remarks>
class ReadDictionariesKeyedByIdsBack : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonDictionaryContract { DictionaryKeyType: {} keyType } dictionary && CompzesIdType.Of(keyType) is {} idType)
         dictionary.Converter = new DictionaryKeyedByIds(keyType, idType);
   }

   ///<summary>Writes and reads a dictionary whose keys are <paramref name="keyType"/>s, ids of <paramref name="idType"/>.</summary>
   sealed class DictionaryKeyedByIds(Type keyType, CompzesIdType idType) : JsonConverter
   {
      readonly Type _keyType = keyType;
      readonly CompzesIdType _idType = idType;

      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         var dictionary = (IDictionary)value!;
         var valueType = DictionaryValueTypeOf(value!.GetType());
         writer.WriteStartObject();
         foreach(DictionaryEntry entry in dictionary)
         {
            writer.WritePropertyName(_idType.TextOf(entry.Key));
            WriteValue(writer, entry.Value, valueType, serializer);
         }
         writer.WriteEndObject();
      }

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
      {
         if(reader.TokenType == JsonToken.Null) return null;
         var valueType = DictionaryValueTypeOf(objectType);
         var dictionary = (IDictionary)Activator.CreateInstance(objectType.IsInterface ? typeof(Dictionary<,>).MakeGenericType(_keyType, valueType) : objectType, nonPublic: true)!;
         while(reader.Read() && reader.TokenType == JsonToken.PropertyName)
         {
            var key = _idType.IdOf((string)reader.Value!);
            reader.Read();
            dictionary.Add(key, serializer.Deserialize(reader, valueType));
         }

         return dictionary;
      }

      ///<summary>Writes <paramref name="value"/> as a member declared as <paramref name="valueType"/> is written: with a <c>$type</c><br/>
      /// when it is of another type, unless <paramref name="valueType"/> is a collection interface, as
      /// <see cref="WriteCollectionsBehindTheirInterfacesWithoutTypeNames"/> writes those.</summary>
      static void WriteValue(JsonWriter writer, object? value, Type valueType, JsonSerializer serializer)
      {
         if(WriteCollectionsBehindTheirInterfacesWithoutTypeNames.IsACollectionInterface(valueType)) serializer.Serialize(writer, value);
         else serializer.Serialize(writer, value, valueType);
      }

      Type DictionaryValueTypeOf(Type dictionaryType) =>
         (dictionaryType.IsInterface && dictionaryType.IsGenericType ? [dictionaryType] : dictionaryType.GetInterfaces())
        .First(it => it.IsGenericType && it.GetGenericTypeDefinition() is var definition && (definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>)) && it.GetGenericArguments()[0] == _keyType)
        .GetGenericArguments()[1];
   }
}
