using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.TeventStore._internal;

///<summary>The tevent store's serializer: what it writes of each tevent it stores, wrapped as its taggregate publishes it, and reads back.</summary>
sealed class TeventStoreSerializer
{
   readonly ICompzeSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => RequireTheTypeMappingsItNeeds(registrar)
        .Register(Singleton.For<TeventStoreSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TeventStoreSerializer(typeMap)));

   ///<summary>Requires of the container's type map the mappings of the assemblies whose types every stored tevent's serialization may hold.</summary>
   internal static IComponentRegistrar RequireTheTypeMappingsItNeeds(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>();

   internal TeventStoreSerializer(ITypeMap typeMap) : this(ICompzeSerializer.For(typeMap, IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql)) {}

   TeventStoreSerializer(ICompzeSerializer serializer) => _serializer = serializer;

   ///<summary>The serializer of tevents stored at <paramref name="versions"/>: it reads and writes each tevent as it was serialized at those<br/>
   /// versions, as a migration reads what was stored before a change declared in a later version, leaving out what the store's columns<br/>
   /// hold, as this store's own serializer does. See <see cref="ICompzeSerializer.At"/>.</summary>
   internal static TeventStoreSerializer At(SerializedDataVersions versions, ITypeMap typeMap) =>
      new(ICompzeSerializer.At(versions, typeMap, IgnoreTaggregateTeventDeclaredPropertiesBecauseTheyAreAlreadyStoredInSql));

   ///<summary>Serializes the whole wrapped tevent - the <see cref="ITaggregateTevent{TTeventInterface}"/> wrapper with its inner tevent inside - as one object graph.</summary>
   internal string Serialize(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent) => _serializer.Serialize(wrappedTevent);

   ///<summary>Deserializes a wrapped tevent: <paramref name="wrapperTeventType"/> is the closed wrapper type the tevent was persisted under.</summary>
   internal ITaggregateTevent<ITaggregateTeventWithIdentity> Deserialize(Type wrapperTeventType, string json) => (ITaggregateTevent<ITaggregateTeventWithIdentity>)_serializer.Deserialize(wrapperTeventType, json)!;

   ///<summary>Leaves out what <see cref="TaggregateTevent"/> and <see cref="TaggregateTeventWithIdentity"/> declare: the tevent store stores it<br/>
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
