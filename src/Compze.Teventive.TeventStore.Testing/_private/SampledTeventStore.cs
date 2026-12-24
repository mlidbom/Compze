using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.SerializedData;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore._internal;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.TeventStore.Testing._private;

///<summary>The tevent store, to the serialization samples: it persists tevents, each wrapped as its taggregate publishes it, and known by the<br/>
/// type id of its wrapper.</summary>
sealed class SampledTeventStore : ISampledStore
{
   internal static readonly SampledTeventStore Instance = new();
   SampledTeventStore() {}

   public string SampleKind => "Tevent";

   //refactor: TeventStoreSerializer.RequireTeventTypeMappings requires the same assemblies mapped of a container's type map. One declaration for both couldn't diverge.
   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) =>
      types.MapTypesFromAssemblyContaining<EntityId>()
           .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
           .MapTypesFromAssemblyContaining<ITaggregateTevent>();

   public bool IsStoredClass(Type type) => type.IsAssignableTo(typeof(ITaggregateTeventWithIdentity));
   public Type? FindStoredType(Type identifyingType) => identifyingType.IsAssignableTo(typeof(ITaggregateTevent<ITaggregateTeventWithIdentity>)) ? identifyingType : null;
   public bool IsNoneType(Type type) => OptionType.IsNone(type);

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new Serializer(new TeventStoreSerializer(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new Serializer(TeventStoreSerializer.At(versions, typeMap));

   sealed class Serializer(TeventStoreSerializer serializer) : IStoredValueSerializer
   {
      readonly TeventStoreSerializer _serializer = serializer;
      public string Serialize(object value, Type storedType) => _serializer.Serialize((ITaggregateTevent<ITaggregateTeventWithIdentity>)value);
      public object Deserialize(Type storedType, string json) => _serializer.Deserialize(storedType, json);
   }
}
