using System.Collections;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Writes a list the compiler makes for a collection expression as a plain array, without the <c>$type</c> Newtonsoft would write<br/>
/// for it behind a declared interface: it is read back as the list the declared interface is read back as. See<br/>
/// <see cref="CollectionExpressionLists"/>. Each item keeps its own <c>$type</c>.</summary>
class WriteCollectionExpressionListsAsPlainArrays : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonArrayContract { CollectionItemType: {} itemType } && CollectionExpressionLists.Include(contract.UnderlyingType))
         contract.Converter = new AsAPlainArray(itemType);
   }

   ///<summary>Writes a collection's items as a plain array, each as a value declared as <paramref name="itemType"/> is: with a <c>$type</c><br/>
   /// unless it is of the type such a value is read back as.</summary>
   sealed class AsAPlainArray(Type itemType) : JsonConverter
   {
      readonly Type _itemType = itemType;

      public override bool CanRead => false;

      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         var theTypeItemsAreReadAs = serializer.ContractResolver.ResolveContract(_itemType).CreatedType;
         writer.WriteStartArray();
         foreach(var item in (IEnumerable)value!)
         {
            if(item == null || item.GetType() == theTypeItemsAreReadAs) serializer.Serialize(writer, item);
            else serializer.Serialize(writer, item, _itemType);
         }
         writer.WriteEndArray();
      }

      public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
         throw new NotSupportedException($"A list the compiler makes for a collection expression is read back as the list its declared interface is read back as, never as itself.");
   }
}
