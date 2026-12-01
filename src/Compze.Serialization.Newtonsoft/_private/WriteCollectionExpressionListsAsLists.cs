using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Writes a list the compiler makes for a collection expression as the <see cref="List{T}"/> of its items, with that list's<br/>
/// <c>$type</c>: see <see cref="CollectionExpressionLists"/>. Each item keeps its own <c>$type</c>.</summary>
class WriteCollectionExpressionListsAsLists : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonArrayContract && CollectionExpressionLists.Include(contract.UnderlyingType))
         contract.Converter = AsTheListOfItsItems.Instance;
   }

   sealed class AsTheListOfItsItems : JsonConverter
   {
      internal static readonly AsTheListOfItsItems Instance = new();

      public override bool CanRead => false;

      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) =>
         serializer.Serialize(writer, CollectionExpressionLists.TheListOfItsItems(value!), typeof(object));

      public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
         throw new NotSupportedException("A list the compiler makes for a collection expression is read back as the List<T> it is written as, never as itself.");
   }
}
