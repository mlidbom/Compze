using System.Reflection;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Reads a collection declared as one of the BCL's collection interfaces, when it has no <c>$type</c>, as the list, set or dictionary<br/>
/// <see cref="CollectionInterfaces"/> says, as System.Text.Json's serializer does. So a collection of exactly that type is written with no<br/>
/// <c>$type</c>, and any other with its <c>$type</c>, by Newtonsoft's own rule for a value behind a declared type.</summary>
///<remarks>Newtonsoft reads an <see cref="IReadOnlyList{T}"/> as a <c>ReadOnlyCollection&lt;T&gt;</c> by itself, and can't read an<br/>
/// <see cref="IReadOnlySet{T}"/> at all.</remarks>
///<remarks>A settable member declared as such an interface is replaced when read, never filled. Otherwise Newtonsoft reads it as the type of<br/>
/// the value the member held before, such as the array an empty collection expression makes: what it read would depend on the default.</remarks>
class ReadCollectionInterfacesAsListsSetsAndDictionaries : IJsonContractModifier
{
   public Type TypeWhoseContractStandsFor(Type type) => CollectionInterfaces.TheTypeReadBackAs(type) ?? type;

   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property is { Writable: true, PropertyType: {} type } && CollectionInterfaces.TheTypeReadBackAs(type) != null)
         property.ObjectCreationHandling = ObjectCreationHandling.Replace;
   }
}
