using Compze.Serialization.Newtonsoft._private.TeventStore;
using Newtonsoft.Json;

#pragma warning disable CA2326 //Todo about this resides elsewhere search for CA2326 to find it
#pragma warning disable CA2327 //Todo about this resides elsewhere search for CA2326 to find it

namespace Compze.Serialization.Newtonsoft._private;

static class RenamingAndNonPublicMembersSupportingJsonSettings
{
   ///<summary>The rules every one of Compze's serializers writes and reads a consumer's types by.</summary>
   static readonly IJsonContractModifier[] ForEveryConsumersType =
   [
      new IncludeMembersWithPrivateSetters(),
      new IncludeGetOnlyAutoProperties(),
      new LeaveComputedPropertiesUnread(),
      new HonourSystemTextJsonIgnore(),
      new WriteCollectionsBehindTheirInterfacesWithoutTypeNames(),
      new ReadValueWrapperKeysBack()
   ];

   static readonly JsonSerializerSettings Default =
      new()
      {
         TypeNameHandling = TypeNameHandling.Auto,
         ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
         ContractResolver = new CompositeContractResolver(ForEveryConsumersType)
      };

   public static readonly JsonSerializerSettings DocumentDb = Default;

   public static readonly JsonSerializerSettings Tessaging = Default;

   public static readonly JsonSerializerSettings Typermedia = Default;

   public static readonly JsonSerializerSettings TaggregateSnapshots = Default;

   public static readonly JsonSerializerSettings TeventStore =
      new(Default)
      {
         ContractResolver = new CompositeContractResolver([..ForEveryConsumersType, new IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql()])
      };
}
