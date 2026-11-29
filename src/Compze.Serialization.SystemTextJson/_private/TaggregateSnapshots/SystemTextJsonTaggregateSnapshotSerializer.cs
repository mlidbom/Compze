using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates._internal;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.TaggregateSnapshots;

///<summary>The System.Text.Json implementation of <see cref="ITaggregateSnapshotSerializer"/>.</summary>
class SystemTextJsonTaggregateSnapshotSerializer : ITaggregateSnapshotSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<TentityId>()
        .Register(Singleton.For<ITaggregateSnapshotSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new SystemTextJsonTaggregateSnapshotSerializer(typeMap)));

   SystemTextJsonTaggregateSnapshotSerializer(ITypeMap typeMap) => _serializer = new CompzesSystemTextJsonSerializer(CompzesJsonSerializerOptions.For(typeMap));

   public string Serialize(object snapshot, Type snapshotType) => _serializer.Serialize(snapshot, snapshotType);
   public object? Deserialize(Type snapshotType, string text) => _serializer.Deserialize(snapshotType, text);
}
