using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.SystemCE.CollectionsCE.GenericCE;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes each collection that System.Text.Json can't read back by adding its items one by one as the JSON array of its items, in<br/>
/// the order it enumerates them, and reads it back by reading all of its items first and then building the collection from them.</summary>
///<remarks>System.Text.Json reads a collection by creating an empty one and adding each item to it. Nothing can be added to an<br/>
/// <see cref="ImmutableValueEqualityList{T}"/>.</remarks>
///<remarks>Each item is written and read as the collection's item type, with the polymorphism of Compze's options, as an array's items are.</remarks>
sealed class CollectionsBuiltFromTheirItems : JsonConverterFactory
{
   ///<summary>For each generic type definition of a collection this converts, the generic method that makes the converter of a type constructed from it,<br/>
   /// given that type's type arguments.</summary>
   static readonly Dictionary<Type, MethodInfo> TheConverterMadeForEachCollection = new()
                                                                                   {
                                                                                      [typeof(ImmutableValueEqualityList<>)] = TheMethod(nameof(ImmutableValueEqualityListOf))
                                                                                   };

   public override bool CanConvert(Type typeToConvert) =>
      typeToConvert.IsConstructedGenericType && TheConverterMadeForEachCollection.ContainsKey(typeToConvert.GetGenericTypeDefinition());

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)TheConverterMadeForEachCollection[typeToConvert.GetGenericTypeDefinition()].MakeGenericMethod(typeToConvert.GetGenericArguments()).Invoke(null, parameters: null)!;

   static MethodInfo TheMethod(string name) => typeof(CollectionsBuiltFromTheirItems).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!;

   static JsonConverter ImmutableValueEqualityListOf<TItem>() => new ItemsInAJsonArray<ImmutableValueEqualityList<TItem>, TItem>(items => ImmutableValueEqualityList.Create(items));

   ///<summary>Writes a <typeparamref name="TCollection"/> as the JSON array of its items, in the order it enumerates them, and reads it back by<br/>
   /// building it from the items of that array.</summary>
   sealed class ItemsInAJsonArray<TCollection, TItem> : JsonConverter<TCollection> where TCollection : IEnumerable<TItem>
   {
      readonly Func<TItem[], TCollection> _buildFromItsItems;

      internal ItemsInAJsonArray(Func<TItem[], TCollection> buildFromItsItems) => _buildFromItsItems = buildFromItsItems;

      public override TCollection Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         _buildFromItsItems(JsonSerializer.Deserialize<TItem[]>(ref reader, options)!); //Not null: System.Text.Json reads a null itself, never calling a converter that doesn't handle nulls.

      public override void Write(Utf8JsonWriter writer, TCollection value, JsonSerializerOptions options)
      {
         writer.WriteStartArray();
         foreach(var item in value) JsonSerializer.Serialize(writer, item, options);
         writer.WriteEndArray();
      }
   }
}
