using System.Reflection;
using Compze.Internals.SystemCE.LinqCE;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Newtonsoft's <see cref="DefaultContractResolver"/>, with each of <paramref name="modifiers"/> applied to the contracts and<br/>
/// properties it makes.</summary>
class CompositeContractResolver(params IJsonContractModifier[] modifiers) : DefaultContractResolver
{
   readonly IJsonContractModifier[] _modifiers = modifiers;

   protected override JsonContract CreateContract(Type objectType)
   {
      var contract = base.CreateContract(_modifiers.Aggregate(objectType, (type, modifier) => modifier.TypeWhoseContractStandsFor(type)));
      _modifiers.ForEach(it => it.ModifyContract(contract));
      return contract;
   }

   protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
   {
      JsonProperty property = base.CreateProperty(member, memberSerialization);
      _modifiers.ForEach(it => it.ModifyProperty(property, member, memberSerialization));
      return property;
   }
}
