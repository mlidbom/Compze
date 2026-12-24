using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.SerializedData;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.MemoryImageStateStore.Testing._private;

///<summary>The memory image state store, to the serialization samples: it persists snapshots, each known by its taggregate class.</summary>
sealed class SampledMemoryImageStateStore : ISampledStore
{
   internal static readonly SampledMemoryImageStateStore Instance = new();
   SampledMemoryImageStateStore() {}

   public string SampleKind => "Snapshot";

   //refactor: TaggregateSnapshotSerializer.RegisterWith requires the same assembly mapped of a container's type map. One declaration for both couldn't diverge.
   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) => types.MapTypesFromAssemblyContaining<EntityId>();

   public bool IsStoredClass(Type type) => FindStoredType(type) is not null;
   public Type? FindStoredType(Type identifyingType) => SnapshotableClass.FindSnapshotType(identifyingType);
   public bool IsNoneType(Type type) => OptionType.IsNone(type);

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new Serializer(new TaggregateSnapshotSerializer(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new Serializer(TaggregateSnapshotSerializer.At(versions, typeMap));

   public string MemberChangeGuidance =>
      "Only a migration of a domain database reads those declarations. A snapshot that a memory image state store persists in JSON files, which "
    + "no migration rewrites, retains a renamed member's stored name with [JsonPropertyName(\"…\")] on its property, and names a member removed on "
    + "purpose on its type with [RemovedMembers(\"…\")]: both hold at every version.";

   sealed class Serializer(TaggregateSnapshotSerializer serializer) : IStoredValueSerializer
   {
      readonly TaggregateSnapshotSerializer _serializer = serializer;
      public string Serialize(object value, Type storedType) => _serializer.Serialize(value, storedType);
      public object Deserialize(Type storedType, string json) => _serializer.Deserialize(storedType, json)!;
   }
}
