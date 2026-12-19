using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.TeventStore._internal;

///<summary>The tevent store's serializer: what it writes of each tevent it keeps, wrapped as its taggregate publishes it, and reads back.</summary>
sealed class TeventStoreSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()
        .Register(Singleton.For<TeventStoreSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TeventStoreSerializer(typeMap)));

   internal TeventStoreSerializer(ITypeMap typeMap) =>
      _serializer = new CompzesSystemTextJsonSerializer(typeMap, IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql);

   ///<summary>Serializes the whole wrapped tevent - the <see cref="ITaggregateTevent{TTeventInterface}"/> wrapper with its inner tevent inside - as one object graph.</summary>
   internal string Serialize(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent) => _serializer.Serialize(wrappedTevent);

   ///<summary>Deserializes a wrapped tevent: <paramref name="wrapperTeventType"/> is the closed wrapper type the tevent was persisted under.</summary>
   internal ITaggregateTevent<ITaggregateTeventWithIdentity> Deserialize(Type wrapperTeventType, string json) => (ITaggregateTevent<ITaggregateTeventWithIdentity>)_serializer.Deserialize(wrapperTeventType, json);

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
