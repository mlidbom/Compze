using Compze.Serialization.Newtonsoft._private.TeventStore;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

#pragma warning disable CA2326 // TypeNameHandling is safe here: each serializer copies these settings with a TypeMapSerializationBinder, which resolves a $type only through the type map.
#pragma warning disable CA2327 // As above: the binder is set on each serializer's copy of these settings, not on these.

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Newtonsoft's read and write settings for a Compze serializer. Each caches contracts across all containers.</summary>
///<remarks>Only the writer installs <see cref="RefuseUnsupportedSystemTextJsonConverters"/>. Newtonsoft refuses even to read
/// arrays and read-only lists if their contracts have a callback for writing.</remarks>
sealed class RenamingAndNonPublicMembersSupportingJsonSettings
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

   RenamingAndNonPublicMembersSupportingJsonSettings(params IJsonContractModifier[] storageRules)
   {
      ForReading = Settings(resolver => [..ForEveryConsumersType(resolver).Where(it => it is not RefuseUnsupportedSystemTextJsonConverters), ..storageRules]);
      ForWriting = Settings(resolver => [..ForEveryConsumersType(resolver), ..storageRules]);
   }

   static JsonSerializerSettings Settings(Func<IContractResolver, IJsonContractModifier[]> rules) => new()
   {
      CheckAdditionalContent = true,
      TypeNameHandling = TypeNameHandling.Auto,
      ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
      ContractResolver = new CompositeContractResolver(rules)
   };

   internal JsonSerializerSettings ForReading { get; }
   internal JsonSerializerSettings ForWriting { get; }

   static readonly RenamingAndNonPublicMembersSupportingJsonSettings Default = new();
   internal static readonly RenamingAndNonPublicMembersSupportingJsonSettings DocumentDb = Default;
   internal static readonly RenamingAndNonPublicMembersSupportingJsonSettings Tessaging = Default;
   internal static readonly RenamingAndNonPublicMembersSupportingJsonSettings Typermedia = Default;
   internal static readonly RenamingAndNonPublicMembersSupportingJsonSettings TaggregateSnapshots = Default;
   internal static readonly RenamingAndNonPublicMembersSupportingJsonSettings TeventStore = new(new IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql());
}
