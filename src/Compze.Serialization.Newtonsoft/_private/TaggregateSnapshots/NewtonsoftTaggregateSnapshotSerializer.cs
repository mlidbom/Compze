using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates._internal;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.Newtonsoft._private.TaggregateSnapshots;

///<summary>The Newtonsoft implementation of <see cref="ITaggregateSnapshotSerializer"/>: a snapshot written as the other Newtonsoft<br/>
/// serializers write a consumer's types, indented, with the type map's <c>TypeId</c> in each <c>$type</c>.</summary>
class NewtonsoftTaggregateSnapshotSerializer : ITaggregateSnapshotSerializer
{
   readonly RenamingSupportingJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<TentityId>()
        .Register(Singleton.For<ITaggregateSnapshotSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new NewtonsoftTaggregateSnapshotSerializer(typeMap)));

   NewtonsoftTaggregateSnapshotSerializer(ITypeMap typeMap) => _serializer = new RenamingSupportingJsonSerializer(RenamingAndNonPublicMembersSupportingJsonSettings.TaggregateSnapshots, typeMap);

   public string Serialize(object snapshot, Type snapshotType) => _serializer.Serialize(snapshot, snapshotType);
   public object? Deserialize(Type snapshotType, string text) => _serializer.Deserialize(snapshotType, text);
}
