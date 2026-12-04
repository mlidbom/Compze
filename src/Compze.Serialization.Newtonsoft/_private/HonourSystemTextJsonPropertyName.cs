using System.Reflection;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Uses the stored spelling from <see cref="JsonPropertyNameAttribute"/> for a member and for the constructor parameter that reads it.</summary>
sealed class HonourSystemTextJsonPropertyName : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(memberInfo.GetCustomAttribute<JsonPropertyNameAttribute>() is {} attribute) property.PropertyName = attribute.Name;
   }

   ///<summary>Newtonsoft matches parameters against JSON spellings. Match the parameter to its renamed CLR member before asking
   /// Newtonsoft to inherit that member's JSON spelling, converter and other settings.</summary>
   internal static JsonProperty? MemberFor(ParameterInfo parameter, JsonPropertyCollection members)
   {
      var renamedMember = members.FirstOrDefault(it => it.PropertyType == parameter.ParameterType
                                                    && string.Equals(it.UnderlyingName, parameter.Name, StringComparison.OrdinalIgnoreCase)
                                                    && RenamedBySystemTextJson(it));
      if(renamedMember != null) return renamedMember;

      var byStoredName = members.GetClosestMatchProperty(parameter.Name!);
      return byStoredName?.PropertyType == parameter.ParameterType && !RenamedBySystemTextJson(byStoredName) ? byStoredName : null;
   }

   internal static bool RenamedBySystemTextJson(JsonProperty member) =>
      member.PropertyName != member.UnderlyingName && member.AttributeProvider!.GetAttributes(typeof(JsonPropertyNameAttribute), inherit: true).Count != 0;
}
