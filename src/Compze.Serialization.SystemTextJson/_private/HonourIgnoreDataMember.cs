using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Leaves out a member that the BCL's <see cref="IgnoreDataMemberAttribute"/> marks, as Compze's Newtonsoft serializer does.<br/>
/// System.Text.Json honours its own <c>[JsonIgnore]</c> by itself.</summary>
static class HonourIgnoreDataMember
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      for(var index = typeInfo.Properties.Count - 1; index >= 0; index--)
         if(typeInfo.Properties[index].AttributeProvider is MemberInfo member && member.IsDefined(typeof(IgnoreDataMemberAttribute)))
            typeInfo.Properties.RemoveAt(index);
   }
}
