using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.SerializedData;
using Compze.Tessaging._internal;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Testing._private;

///<summary>An endpoint's inbox and outbox, to the serialization samples: they store tommands, each known by its type id, and tevents, each in the<br/>
/// wrapper it was published in, and known by the wrapper's type id.</summary>
///<remarks>They also store a tevent without a wrapper, inside the publication scheduled for it: with the members and the type id it has in<br/>
/// its wrapper. Samples of such tevents, which 0.108.0-alpha and earlier stored of every tevent, still read.</remarks>
sealed class SampledTessaging : ISampledStore
{
   internal static readonly SampledTessaging Instance = new();
   SampledTessaging() {}

   public string SampleKind => "Tessage";

   //refactor: TessagingSerializer.RequireSerializationTypeMappings requires the same assemblies mapped of a container's type map. One declaration for both couldn't diverge.
   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) =>
      types.MapTypesFromAssemblyContaining<EntityId>()
           .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
           .MapTypesFromAssemblyContaining<TessagingSerializer>();

   public bool IsStoredClass(Type type) => type.IsAssignableTo(typeof(IAtLeastOnceTessage));
   public Type? FindStoredType(Type identifyingType) => IsStoredClass(identifyingType) || identifyingType.IsAssignableTo(typeof(IPublisherTevent<IExactlyOnceTevent>)) ? identifyingType : null;
   public bool IsNoneType(Type type) => OptionType.IsNone(type);

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new Serializer(new TessagingSerializer(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new Serializer(TessagingSerializer.At(versions, typeMap));

   sealed class Serializer(TessagingSerializer serializer) : IStoredValueSerializer
   {
      readonly TessagingSerializer _serializer = serializer;
      public string Serialize(object value, Type storedType) => _serializer.SerializeTessage((ITessage)value);
      public object Deserialize(Type storedType, string json) => _serializer.DeserializeTessage(storedType, json);
   }
}
