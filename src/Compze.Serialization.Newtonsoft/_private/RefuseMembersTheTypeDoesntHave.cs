using Compze.Abstractions.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Refuses a stored member that the type has no member for, so that what it holds is never lost without a word. The failure names<br/>
/// the member, the type, and the <see cref="RemovedMembersAttribute"/> that would have it skipped.</summary>
///<remarks>Newtonsoft's own refusal, <see cref="MissingMemberHandling.Error"/>, names neither the attribute nor any way around it. So each object<br/>
/// contract gets an extension data setter, which Newtonsoft hands each member it doesn't read, and which refuses one the contract has no<br/>
/// property for. One it has a property for, such as an ignored one, or one that <see cref="HonourRemovedMembers"/> adds, is skipped, as<br/>
/// Newtonsoft skips it. A type with extension data of its own keeps it, and takes in what it doesn't have.</remarks>
class RefuseMembersTheTypeDoesntHave : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is not JsonObjectContract { ExtensionDataSetter: null } objectContract) return;

      objectContract.ExtensionDataSetter = (_, member, _) =>
      {
         if(objectContract.Properties.GetClosestMatchProperty(member) == null) throw new StoredMemberRefused(contract.UnderlyingType, member);
      };
   }

   ///<summary>A stored member refused, as one the type has no member for.</summary>
   internal sealed class StoredMemberRefused(Type type, string member) : JsonSerializationException(RemovedMembersAttribute.WhyAStoredMemberCantBeRead(type, member));
}
