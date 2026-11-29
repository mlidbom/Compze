using System.Collections;
using System.ComponentModel;
using System.Reflection;
using Compze.Abstractions.Infrastructure;
using Compze.Contracts;
using static Compze.Contracts.Contract;
using Compze.Internals.SystemCE.ReflectionCE;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Reads back a dictionary keyed by a <see cref="ValueWrapper{TValue}"/>, such as a <c>Dictionary&lt;TaggregateId, …&gt;</c>:<br/>
/// each key is written as the value it wraps, and read back through the key type's constructor that takes that value alone.</summary>
///<remarks>Newtonsoft writes a key that isn't a string as its <see cref="object.ToString"/>, and reads it back only through a<br/>
/// <see cref="TypeConverter"/>, which no id has, so without this such a dictionary is written and can't be read. A key is read back as<br/>
/// the dictionary's key type: a key of a type derived from it loses that type, as any key written as a string does.</remarks>
class ReadValueWrapperKeysBack : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonDictionaryContract { DictionaryKeyType: {} keyType } dictionary && ValueWrapped(keyType) is {} wrapped)
         dictionary.Converter = new DictionaryKeyedByValueWrappers(keyType, wrapped);
   }

   ///<summary>The type of the value <paramref name="type"/> wraps, if it is a <see cref="ValueWrapper{TValue}"/>.</summary>
   static Type? ValueWrapped(Type type)
   {
      for(var current = type; current != null; current = current.BaseType)
         if(current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ValueWrapper<>)) return current.GetGenericArguments()[0];
      return null;
   }

   ///<summary>Writes and reads a dictionary whose keys are <paramref name="keyType"/>s, each wrapping a <paramref name="wrapped"/>.</summary>
   sealed class DictionaryKeyedByValueWrappers(Type keyType, Type wrapped) : JsonConverter
   {
      readonly TypeConverter _wrappedAsText = AssertedConvertibleToText(keyType, wrapped);
      readonly ConstructorInfo _keyFromWrapped = AssertedConstructorTakingOnly(keyType, wrapped);
      readonly PropertyInfo _wrappedValue = typeof(ValueWrapper<>).MakeGenericType(wrapped).GetProperty(nameof(ValueWrapper<int>.Value))!;

      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         var dictionary = (IDictionary)value!;
         var valueType = DictionaryValueTypeOf(value!.GetType());
         writer.WriteStartObject();
         foreach(DictionaryEntry entry in dictionary)
         {
            writer.WritePropertyName(_wrappedAsText.ConvertToInvariantString(_wrappedValue.GetValue(entry.Key))!);
            WriteValue(writer, entry.Value, valueType, serializer);
         }
         writer.WriteEndObject();
      }

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
      {
         if(reader.TokenType == JsonToken.Null) return null;
         var valueType = DictionaryValueTypeOf(objectType);
         var dictionary = (IDictionary)Activator.CreateInstance(objectType.IsInterface ? typeof(Dictionary<,>).MakeGenericType(keyType, valueType) : objectType, nonPublic: true)!;
         while(reader.Read() && reader.TokenType == JsonToken.PropertyName)
         {
            var key = _keyFromWrapped.Invoke([_wrappedAsText.ConvertFromInvariantString((string)reader.Value!)]);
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
        .First(it => it.IsGenericType && it.GetGenericTypeDefinition() is var definition && (definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>)) && it.GetGenericArguments()[0] == keyType)
        .GetGenericArguments()[1];

      static TypeConverter AssertedConvertibleToText(Type keyType, Type wrapped)
      {
         var converter = TypeDescriptor.GetConverter(wrapped);
         Argument.Assert(converter.CanConvertFrom(typeof(string)) && converter.CanConvertTo(typeof(string)),
                                  () => $"A dictionary keyed by {keyType.GetFullNameCompilable()} can't be serialized: its keys are written as the {wrapped.GetFullNameCompilable()} they wrap, and there is no text for a {wrapped.GetFullNameCompilable()}.");
         return converter;
      }

      static ConstructorInfo AssertedConstructorTakingOnly(Type keyType, Type wrapped)
      {
         var constructor = keyType.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, [wrapped]);
         Argument.Assert(constructor != null,
                         () => $"A dictionary keyed by {keyType.GetFullNameCompilable()} can't be read back: its keys are read through a constructor that takes a {wrapped.GetFullNameCompilable()} alone, and {keyType.GetFullNameCompilable()} has none.");
         return constructor!;
      }
   }
}
