using System.Reflection;
using Compze.Internals.SystemCE.LinqCE;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Newtonsoft's <see cref="DefaultContractResolver"/>, with each <see cref="IJsonContractModifier"/> applied to the contracts and<br/>
/// properties it makes.</summary>
class CompositeContractResolver : DefaultContractResolver
{
   readonly IJsonContractModifier[] _modifiers;

   internal CompositeContractResolver(Func<IContractResolver, IJsonContractModifier[]> modifiers) => _modifiers = modifiers(this);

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

   protected override IList<JsonProperty> CreateConstructorParameters(ConstructorInfo constructor, JsonPropertyCollection memberProperties)
   {
      if(!constructor.IsDefined(typeof(JsonConstructorAttribute))
      && constructor.DeclaringType!.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes) != null)
         return base.CreateConstructorParameters(constructor, memberProperties);

      var parameters = memberProperties.Any(HonourSystemTextJsonPropertyName.RenamedBySystemTextJson)
                          ? constructor.GetParameters().Where(it => it.Name != null)
                                       .Select(parameter => CreatePropertyFromConstructorParameter(HonourSystemTextJsonPropertyName.MemberFor(parameter, memberProperties), parameter))
                                       .ToList()
                          : base.CreateConstructorParameters(constructor, memberProperties);
      HonourSystemTextJsonPropertyName.RefuseCaseOnlyCollisionWithAConstructorParameter(constructor, memberProperties, parameters);
      HonourRemovedMembers.SkipRemovedConstructorArguments(constructor, parameters);
      return parameters;
   }
}
