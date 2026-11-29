using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Writes a collection that a member or an item declares as one of the BCL's collection interfaces, such as<br/>
/// <see cref="IReadOnlyList{T}"/>, without a <c>$type</c>: the interface is all its declaration promises, so it is read back as the<br/>
/// collection Newtonsoft creates for the interface. Its items keep their own <c>$type</c>s.</summary>
///<remarks>Without this, <c>TypeNameHandling.Auto</c> writes a <c>$type</c> for every collection that isn't the one Newtonsoft would<br/>
/// create for the interface: a <see cref="List{T}"/> behind an <see cref="IReadOnlyList{T}"/>, and the types the compiler makes for a<br/>
/// collection expression, such as <c>&lt;&gt;z__ReadOnlyArray</c>. Through the type map, each such <c>$type</c> also demands a mapping<br/>
/// for the collection's item type, and the compiler's own types can't be mapped at all.</remarks>
///<remarks>An <see cref="IReadOnlySet{T}"/> is read back as a <see cref="HashSet{T}"/>, which Newtonsoft can't create for it by itself.</remarks>
class WriteCollectionsBehindTheirInterfacesWithoutTypeNames : IJsonContractModifier
{
   static readonly HashSet<Type> CollectionInterfaces =
   [
      typeof(IEnumerable<>), typeof(ICollection<>), typeof(IList<>), typeof(IReadOnlyCollection<>), typeof(IReadOnlyList<>),
      typeof(ISet<>), typeof(IReadOnlySet<>), typeof(IDictionary<,>), typeof(IReadOnlyDictionary<,>)
   ];

   internal static bool IsACollectionInterface(Type type) => type.IsInterface && type.IsGenericType && CollectionInterfaces.Contains(type.GetGenericTypeDefinition());

   public Type TypeWhoseContractStandsFor(Type type) =>
      type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlySet<>) ? typeof(HashSet<>).MakeGenericType(type.GetGenericArguments()) : type;

   public void ModifyContract(JsonContract contract)
   {
      switch(contract)
      {
         case JsonArrayContract array when array.CollectionItemType is {} itemType && IsACollectionInterface(itemType):
            array.ItemTypeNameHandling = TypeNameHandling.None;
            break;
         case JsonDictionaryContract dictionary when dictionary.DictionaryValueType is {} valueType && IsACollectionInterface(valueType):
            dictionary.ItemTypeNameHandling = TypeNameHandling.None;
            break;
      }
   }

   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.PropertyType is {} type && IsACollectionInterface(type)) property.TypeNameHandling = TypeNameHandling.None;
   }
}
