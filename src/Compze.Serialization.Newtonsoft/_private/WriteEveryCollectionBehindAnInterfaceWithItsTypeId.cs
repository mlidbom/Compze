using System.Reflection;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

#pragma warning disable CA2326 // TypeNameHandling is safe here: each serializer copies these settings with a TypeMapSerializationBinder, which resolves a $type only through the type map.

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Writes a collection behind a member or an item declared as one of the BCL's collection interfaces with its <c>$type</c>, also when<br/>
/// it is the list, set or dictionary the interface is read back as, which Newtonsoft would otherwise write with none. Magnus: "Compze will<br/>
/// NEVER write a collection declared as an interface without <c>$type</c>": the <c>$type</c> keeps what it is, and demands its item types be<br/>
/// mapped, as every type Compze's serializer writes must be.</summary>
class WriteEveryCollectionBehindAnInterfaceWithItsTypeId : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      switch(contract)
      {
         case JsonArrayContract { CollectionItemType: {} itemType } array when IsACollectionInterface(itemType):
            array.ItemTypeNameHandling = TypeNameHandling.All;
            break;
         case JsonDictionaryContract { DictionaryValueType: {} valueType } dictionary when IsACollectionInterface(valueType):
            dictionary.ItemTypeNameHandling = TypeNameHandling.All;
            break;
      }
   }

   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.PropertyType is {} type && IsACollectionInterface(type)) property.TypeNameHandling = TypeNameHandling.All;
   }

   static bool IsACollectionInterface(Type type) => CollectionInterfaces.TheTypeReadBackAs(type) != null;
}
