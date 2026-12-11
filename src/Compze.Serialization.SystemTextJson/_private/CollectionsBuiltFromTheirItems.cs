using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.SystemCE.CollectionsCE.GenericCE;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes each collection that System.Text.Json can't read back by adding its items one by one as System.Text.Json writes it: a<br/>
/// sequence as the JSON array of its items, in the order it enumerates them, a dictionary as the JSON object of its entries. Reads it back<br/>
/// by reading all of its items first and then building the collection from them.</summary>
///<remarks>System.Text.Json reads a collection by creating an empty one and adding each item to it. Nothing can be added to the BCL's<br/>
/// read-only wrappers, such as the <see cref="ReadOnlyCollection{T}"/> that <see cref="List{T}.AsReadOnly"/> returns, nor to an<br/>
/// <see cref="ImmutableValueEqualityList{T}"/>, and System.Text.Json knows no way to add to a <see cref="ConcurrentBag{T}"/>: it refuses to<br/>
/// read them. A stack enumerates its items top first, so adding them in that order builds it upside down: System.Text.Json reads a stack back<br/>
/// reversed, with no error.</remarks>
///<remarks>Each item is written and read as the collection's item type, with the polymorphism of Compze's options, as an array's items are.<br/>
/// Each is written in a serialization of its own, and all are read in one: a <see cref="RefusedValue"/> within is thrown again within the<br/>
/// collection, so that its message names the path from the root of the document.</remarks>
sealed class CollectionsBuiltFromTheirItems : JsonConverterFactory
{
   ///<summary>For each generic type definition of a collection this converts, the generic method that makes the converter of a type constructed from it,<br/>
   /// given that type's type arguments.</summary>
   static readonly Dictionary<Type, MethodInfo> TheConverterMadeForEachCollection = new()
                                                                                   {
                                                                                      [typeof(ImmutableValueEqualityList<>)] = TheMethod(nameof(ImmutableValueEqualityListOf)),
                                                                                      [typeof(ReadOnlyCollection<>)] = TheMethod(nameof(ReadOnlyCollectionOf)),
                                                                                      [typeof(ReadOnlyObservableCollection<>)] = TheMethod(nameof(ReadOnlyObservableCollectionOf)),
                                                                                      [typeof(ReadOnlySet<>)] = TheMethod(nameof(ReadOnlySetOf)),
                                                                                      [typeof(ReadOnlyDictionary<,>)] = TheMethod(nameof(ReadOnlyDictionaryOf)),
                                                                                      [typeof(ConcurrentBag<>)] = TheMethod(nameof(ConcurrentBagOf)),
                                                                                      [typeof(Stack<>)] = TheMethod(nameof(StackOf)),
                                                                                      [typeof(ImmutableStack<>)] = TheMethod(nameof(ImmutableStackOf)),
                                                                                      [typeof(ConcurrentStack<>)] = TheMethod(nameof(ConcurrentStackOf))
                                                                                   };

   public override bool CanConvert(Type typeToConvert) =>
      typeToConvert.IsConstructedGenericType && TheConverterMadeForEachCollection.ContainsKey(typeToConvert.GetGenericTypeDefinition());

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)TheConverterMadeForEachCollection[typeToConvert.GetGenericTypeDefinition()].MakeGenericMethod(typeToConvert.GetGenericArguments()).Invoke(null, parameters: null)!;

   static MethodInfo TheMethod(string name) => typeof(CollectionsBuiltFromTheirItems).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!;

   static JsonConverter ImmutableValueEqualityListOf<TItem>() => new ItemsInAJsonArray<ImmutableValueEqualityList<TItem>, TItem>(items => ImmutableValueEqualityList.Create(items));
   static JsonConverter ReadOnlyCollectionOf<TItem>() => new ItemsInAJsonArray<ReadOnlyCollection<TItem>, TItem>(items => new ReadOnlyCollection<TItem>(items));
   static JsonConverter ReadOnlyObservableCollectionOf<TItem>() => new ItemsInAJsonArray<ReadOnlyObservableCollection<TItem>, TItem>(items => new ReadOnlyObservableCollection<TItem>(new ObservableCollection<TItem>(items)));
   static JsonConverter ReadOnlySetOf<TItem>() => new ItemsInAJsonArray<ReadOnlySet<TItem>, TItem>(items => new ReadOnlySet<TItem>(new HashSet<TItem>(items)));
   static JsonConverter ConcurrentBagOf<TItem>() => new ItemsInAJsonArray<ConcurrentBag<TItem>, TItem>(items => new ConcurrentBag<TItem>(items));
   static JsonConverter StackOf<TItem>() => new ItemsInAJsonArray<Stack<TItem>, TItem>(topFirst => new Stack<TItem>(Enumerable.Reverse(topFirst)));
   static JsonConverter ImmutableStackOf<TItem>() => new ItemsInAJsonArray<ImmutableStack<TItem>, TItem>(topFirst => ImmutableStack.CreateRange(Enumerable.Reverse(topFirst)));
   static JsonConverter ConcurrentStackOf<TItem>() => new ItemsInAJsonArray<ConcurrentStack<TItem>, TItem>(topFirst => new ConcurrentStack<TItem>(Enumerable.Reverse(topFirst)));
   static JsonConverter ReadOnlyDictionaryOf<TKey, TValue>() where TKey : notnull => new EntriesInAJsonObject<TKey, TValue>();

   ///<summary>Writes a <typeparamref name="TCollection"/> as the JSON array of its items, in the order it enumerates them, and reads it back by<br/>
   /// building it from the items of that array.</summary>
   sealed class ItemsInAJsonArray<TCollection, TItem> : JsonConverter<TCollection> where TCollection : IEnumerable<TItem>
   {
      readonly Func<TItem[], TCollection> _buildFromItsItems;

      internal ItemsInAJsonArray(Func<TItem[], TCollection> buildFromItsItems) => _buildFromItsItems = buildFromItsItems;

      public override TCollection Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         TItem[] items;
         try { items = JsonSerializer.Deserialize<TItem[]>(ref reader, options)!; } //Not null: System.Text.Json reads a null itself, never calling a converter that doesn't handle nulls.
         catch(RefusedValue nested) { throw nested.Within(""); }
         return _buildFromItsItems(items);
      }

      public override void Write(Utf8JsonWriter writer, TCollection value, JsonSerializerOptions options)
      {
         writer.WriteStartArray();
         var index = 0;
         foreach(var item in value)
         {
            try { JsonSerializer.Serialize(writer, item, options); }
            catch(RefusedValue nested) { throw nested.Within(string.Create(CultureInfo.InvariantCulture, $"[{index}]")); }
            index++;
         }

         writer.WriteEndArray();
      }
   }

   ///<summary>Writes a <see cref="ReadOnlyDictionary{TKey,TValue}"/> as the <see cref="Dictionary{TKey,TValue}"/> of its entries, and reads it<br/>
   /// back around the dictionary read.</summary>
   ///<remarks>It writes a copy of the entries, as a <see cref="ReadOnlyDictionary{TKey,TValue}"/> hides the dictionary it wraps: so its keys<br/>
   /// and values are written as a dictionary's are, keys with a type converted to and from text included.</remarks>
   sealed class EntriesInAJsonObject<TKey, TValue> : JsonConverter<ReadOnlyDictionary<TKey, TValue>> where TKey : notnull
   {
      public override ReadOnlyDictionary<TKey, TValue> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         try { return new ReadOnlyDictionary<TKey, TValue>(JsonSerializer.Deserialize<Dictionary<TKey, TValue>>(ref reader, options)!); } //Not null: System.Text.Json reads a null itself, never calling a converter that doesn't handle nulls.
         catch(RefusedValue nested) { throw nested.Within(""); }
      }

      public override void Write(Utf8JsonWriter writer, ReadOnlyDictionary<TKey, TValue> value, JsonSerializerOptions options)
      {
         try { JsonSerializer.Serialize(writer, new Dictionary<TKey, TValue>(value), options); }
         catch(RefusedValue nested) { throw nested.Within(""); }
      }
   }
}
