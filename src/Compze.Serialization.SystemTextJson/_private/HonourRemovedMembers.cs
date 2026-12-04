using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization;
using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Skips a stored member that the type names as removed with <see cref="RemovedMembersAttribute"/>, which Compze's options would<br/>
/// otherwise refuse as a member the type doesn't have.</summary>
///<remarks>Each removed member gets a property with neither getter nor setter, so System.Text.Json skips its value. Its private type
/// prevents it from binding a consumer's constructor parameter that happens to have the removed spelling.</remarks>
static class HonourRemovedMembers
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      foreach(var name in RemovedMembersAttribute.NamesRemovedFrom(typeInfo.Type))
      {
         State.Assert(typeInfo.Properties.All(it => it.Name != name), () => $"{typeInfo.Type.FullName} names {name} as a removed member, and still has a member of that name.");
         typeInfo.Properties.Add(typeInfo.CreateJsonPropertyInfo(typeof(RemovedMember), name));
      }
   }

   static class RemovedMember;
}
