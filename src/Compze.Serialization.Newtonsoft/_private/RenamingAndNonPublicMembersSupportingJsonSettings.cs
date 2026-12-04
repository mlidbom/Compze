using Compze.Serialization.Newtonsoft._private.TeventStore;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

#pragma warning disable CA2326 // TypeNameHandling is safe here: each serializer copies these settings with a TypeMapSerializationBinder, which resolves a $type only through the type map.
#pragma warning disable CA2327 // As above: the binder is set on each serializer's copy of these settings, not on these.

namespace Compze.Serialization.Newtonsoft._private;

static class RenamingAndNonPublicMembersSupportingJsonSettings
{
   ///<summary>The rules every one of Compze's serializers writes and reads a consumer's types by.</summary>
   static IJsonContractModifier[] ForEveryConsumersType(IContractResolver resolver) =>
   [
      new IncludeMembersWithPrivateSetters(),
      new IncludeGetOnlyAutoProperties(),
      new LeaveComputedPropertiesUnread(),
      new HonourSystemTextJsonIgnore(),
      new HonourSystemTextJsonPropertyName(),
      new DeclaredUnions(),
      new HonourSystemTextJsonStringEnums(),
      new HonourRemovedMembers(),
      new RefuseMembersTheTypeDoesntHave(),
      new RefuseSingleValuesBehindADeclaredType(resolver),
      new ReadCollectionInterfacesAsListsSetsAndDictionaries(),
      new WriteEveryCollectionBehindAnInterfaceWithItsTypeId(),
      new WriteCollectionExpressionListsAsLists(),
      new WriteIdsAsTheirGuids(),
      new RefuseUnsupportedSystemTextJsonConverters(),
      new WriteSystemTextJsonInline(),
      new ReadTypeConvertedValuesFromText()
   ];

   static readonly JsonSerializerSettings Default =
      new()
      {
         CheckAdditionalContent = true,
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
         ContractResolver = new CompositeContractResolver(resolver => [..ForEveryConsumersType(resolver), new IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql()])
      };
}
