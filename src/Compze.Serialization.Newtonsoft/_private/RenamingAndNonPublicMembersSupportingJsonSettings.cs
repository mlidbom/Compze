using Compze.Serialization.Newtonsoft._private.TeventStore;
using Newtonsoft.Json;

#pragma warning disable CA2326 // TypeNameHandling is safe here: each serializer copies these settings with a TypeMapSerializationBinder, which resolves a $type only through the type map.
#pragma warning disable CA2327 // As above: the binder is set on each serializer's copy of these settings, not on these.

namespace Compze.Serialization.Newtonsoft._private;

static class RenamingAndNonPublicMembersSupportingJsonSettings
{
   static readonly JsonSerializerSettings Default =
      new()
      {
         TypeNameHandling = TypeNameHandling.Auto,
         ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
         ContractResolver = new CompositeContractResolver(new IncludeMembersWithPrivateSetters(), new IncludeGetOnlyAutoProperties())
      };

   public static readonly JsonSerializerSettings DocumentDb = Default;

   public static readonly JsonSerializerSettings Tessaging = Default;

   public static readonly JsonSerializerSettings Typermedia = Default;

   public static readonly JsonSerializerSettings TeventStore =
      new(Default)
      {
         ContractResolver = new CompositeContractResolver(new IncludeMembersWithPrivateSetters(),
                                                          new IncludeGetOnlyAutoProperties(),
                                                          new IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql())
      };
}
