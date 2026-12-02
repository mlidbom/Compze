using Compze.Abstractions.Serialization;
using Compze.Contracts;
using Newtonsoft.Json.Serialization;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Skips a stored member that the type names as removed with <see cref="RemovedMembersAttribute"/>, which Compze's settings would<br/>
/// otherwise refuse as a member the type doesn't have.</summary>
///<remarks>Each removed member gets an ignored property of its name, which Newtonsoft never writes, and whose value it skips when reading.</remarks>
class HonourRemovedMembers : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is not JsonObjectContract objectContract) return;

      foreach(var name in RemovedMembersAttribute.NamesRemovedFrom(contract.UnderlyingType))
      {
         State.Assert(objectContract.Properties.GetProperty(name, StringComparison.Ordinal) == null,
                      () => $"{contract.UnderlyingType.FullName} names {name} as a removed member, and still has a member of that name.");
         objectContract.Properties.AddProperty(new JsonProperty
                                               {
                                                  PropertyName = name,
                                                  UnderlyingName = name,
                                                  PropertyType = typeof(object),
                                                  DeclaringType = contract.UnderlyingType,
                                                  Ignored = true,
                                                  Readable = false,
                                                  Writable = false
                                               });
      }
   }
}
