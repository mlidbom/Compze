using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes an <see cref="ImmutableValueEqualityList{T}"/> as the JSON array of its items, and reads one back from that array, which<br/>
/// System.Text.Json can't: it builds a collection it reads by adding each item to it, and nothing can be added to an immutable list.</summary>
///<remarks>Each item is written and read as the list's item type, with the polymorphism of Compze's options, as an array's items are.</remarks>
sealed class ImmutableValueEqualityListsAsJsonArrays : JsonConverterFactory
{
   public override bool CanConvert(Type typeToConvert) => typeToConvert.IsConstructedGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ImmutableValueEqualityList<>);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)TheConverterOfAnItemType.MakeGenericMethod(typeToConvert.GetGenericArguments()[0]).Invoke(null, parameters: null)!;

   static readonly MethodInfo TheConverterOfAnItemType = typeof(ImmutableValueEqualityListsAsJsonArrays).GetMethod(nameof(TheConverterOf), BindingFlags.Static | BindingFlags.NonPublic)!;

   static JsonConverter<ImmutableValueEqualityList<TItem>> TheConverterOf<TItem>() => new Converter<TItem>();

   sealed class Converter<TItem> : JsonConverter<ImmutableValueEqualityList<TItem>>
   {
      public override ImmutableValueEqualityList<TItem> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         ImmutableValueEqualityList.Create(JsonSerializer.Deserialize<TItem[]>(ref reader, options)!); //Not null: System.Text.Json reads a null itself, never calling a converter that doesn't handle nulls.

      public override void Write(Utf8JsonWriter writer, ImmutableValueEqualityList<TItem> value, JsonSerializerOptions options)
      {
         writer.WriteStartArray();
         foreach(var item in value) JsonSerializer.Serialize(writer, item, options);
         writer.WriteEndArray();
      }
   }
}
