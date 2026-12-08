using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates._internal;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.TaggregateSnapshots;

///<summary>The System.Text.Json implementation of <see cref="ITaggregateSnapshotSerializer"/>, which writes and reads UTF-8 with no .NET string<br/>
/// between it and the bytes.</summary>
class SystemTextJsonTaggregateSnapshotSerializer : ITaggregateSnapshotSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .Register(CompzesSystemTextJsonSerializer.RegisterTheOneTheContainersSerializersShare)
        .Register(Singleton.For<ITaggregateSnapshotSerializer>()
                           .CreatedBy((CompzesSystemTextJsonSerializer serializer) => new SystemTextJsonTaggregateSnapshotSerializer(serializer)));

   SystemTextJsonTaggregateSnapshotSerializer(CompzesSystemTextJsonSerializer serializer) => _serializer = serializer;

   public string Serialize(object snapshot, Type snapshotType) => _serializer.Serialize(snapshot, snapshotType);
   public object? Deserialize(Type snapshotType, string text) => _serializer.Deserialize(snapshotType, text);
   public byte[] SerializeToUtf8(object snapshot, Type snapshotType) => _serializer.SerializeToUtf8(snapshot, snapshotType);
   public object? DeserializeFromUtf8(Type snapshotType, ReadOnlySpan<byte> utf8) => _serializer.DeserializeFromUtf8(snapshotType, utf8);
}
