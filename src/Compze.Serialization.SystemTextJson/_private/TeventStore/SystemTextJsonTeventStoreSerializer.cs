using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions._internal;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.TeventStore;

class SystemTextJsonTeventStoreSerializer : ITeventStoreSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<TentityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()
        .Register(Singleton.For<ITeventStoreSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new SystemTextJsonTeventStoreSerializer(typeMap)));

   SystemTextJsonTeventStoreSerializer(ITypeMap typeMap) =>
      _serializer = new CompzesSystemTextJsonSerializer(CompzesJsonSerializerOptions.For(typeMap, IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql));

   public string Serialize(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent) => _serializer.Serialize(wrappedTevent);
   public ITaggregateTevent<ITaggregateTeventWithIdentity> Deserialize(Type wrapperTeventType, string json) => (ITaggregateTevent<ITaggregateTeventWithIdentity>)_serializer.Deserialize(wrapperTeventType, json);

   ///<summary>Leaves out what <see cref="TaggregateTevent"/> and <see cref="TaggregateTeventWithIdentity"/> declare: the tevent store keeps it<br/>
   /// in columns of its own, and sets it on each tevent it reads.</summary>
   static void IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;

      for(var index = typeInfo.Properties.Count - 1; index >= 0; index--)
         if(typeInfo.Properties[index].AttributeProvider is MemberInfo { DeclaringType: var declaringType }
         && (declaringType == typeof(TaggregateTevent) || declaringType == typeof(TaggregateTeventWithIdentity)))
            typeInfo.Properties.RemoveAt(index);
   }
}
