using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>One rule of how Compze's serializer writes and reads a consumer's types, which <see cref="CompositeContractResolver"/><br/>
/// applies to what Newtonsoft's <see cref="DefaultContractResolver"/> would do: to the type it makes a contract for, to the<br/>
/// contract, and to each property. A rule changes what it is about, and leaves the rest as Newtonsoft has it.</summary>
interface IJsonContractModifier
{
   ///<summary>The type whose contract stands for <paramref name="type"/>: <paramref name="type"/> itself, unless Newtonsoft can't<br/>
   /// create instances of it, such as an interface it has no implementation for.</summary>
   Type TypeWhoseContractStandsFor(Type type) => type;

   void ModifyContract(JsonContract contract) {}

   // ReSharper disable once UnusedParameter.Global
   void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization) {}
}
