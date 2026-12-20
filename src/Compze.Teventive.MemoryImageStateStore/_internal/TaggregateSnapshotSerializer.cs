using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Teventive.Taggregates;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.MemoryImageStateStore._internal;

///<summary>The memory image state store's serializer of taggregate snapshots (<see cref="ISnapshotable{TSelf,TSnapshot}"/>): what its storages,<br/>
/// the files and the tables, hold of each snapshot, and read back.</summary>
///<remarks>A snapshot is a consumer's type, so it is serialized as Compze serializes every consumer's type it stores: a polymorphic value is<br/>
/// written with the <c>TypeId</c> the type map gives its type, so that the consumer can rename its types freely.</remarks>
///<remarks>The tables, whose medium is text, use <see cref="Serialize"/> and <see cref="Deserialize"/>. The files, whose medium is bytes, use<br/>
/// <see cref="SerializeToUtf8"/> and <see cref="DeserializeFromUtf8"/>, with no .NET string between the serializer and the bytes.</remarks>
sealed class TaggregateSnapshotSerializer
{
   readonly ICompzeSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .Register(Singleton.For<TaggregateSnapshotSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TaggregateSnapshotSerializer(typeMap)));

   internal TaggregateSnapshotSerializer(ITypeMap typeMap) : this(ICompzeSerializer.For(typeMap)) {}

   TaggregateSnapshotSerializer(ICompzeSerializer serializer) => _serializer = serializer;

   ///<summary>The serializer of snapshots stored at <paramref name="versions"/>: it reads and writes each snapshot as it was serialized at<br/>
   /// those versions, as a migration reads what was stored before a change declared in a later version. See<br/>
   /// <see cref="ICompzeSerializer.At"/>.</summary>
   internal static TaggregateSnapshotSerializer At(SerializedDataVersions versions, ITypeMap typeMap) => new(ICompzeSerializer.At(versions, typeMap));

   ///<summary>The text <paramref name="snapshot"/> is stored as, written as a <paramref name="snapshotType"/>, the snapshot type of its<br/>
   /// taggregate's class: so that a snapshot of a type derived from it is written with its own type.</summary>
   internal string Serialize(object snapshot, Type snapshotType) => _serializer.Serialize(snapshot, snapshotType);

   ///<summary>The <paramref name="snapshotType"/> that <paramref name="text"/>, written by <see cref="Serialize"/>, holds.</summary>
   internal object? Deserialize(Type snapshotType, string text) => _serializer.Deserialize(snapshotType, text);

   ///<summary>The text <see cref="Serialize"/> writes, in UTF-8 without a byte order mark.</summary>
   internal byte[] SerializeToUtf8(object snapshot, Type snapshotType) => _serializer.SerializeToUtf8(snapshot, snapshotType);

   ///<summary>The <paramref name="snapshotType"/> that <paramref name="utf8"/>, the text <see cref="Serialize"/> writes in UTF-8 without a byte<br/>
   /// order mark, holds.</summary>
   internal object? DeserializeFromUtf8(Type snapshotType, ReadOnlySpan<byte> utf8) => _serializer.DeserializeFromUtf8(snapshotType, utf8);
}
