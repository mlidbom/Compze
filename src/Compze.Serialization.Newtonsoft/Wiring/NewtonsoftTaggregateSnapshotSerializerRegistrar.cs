using Compze.DependencyInjection.Abstractions;

namespace Compze.Serialization.Newtonsoft.Wiring;

public static class NewtonsoftTaggregateSnapshotSerializerRegistrar
{
   ///<summary>Registers the Newtonsoft implementation of the serializer of taggregate snapshots, which a store that keeps taggregates as<br/>
   /// their state, such as the memory image state store, writes them to its storage with<br/>
   /// (<see cref="Compze.Teventive.Taggregates._internal.ITaggregateSnapshotSerializer"/>).</summary>
   ///<remarks>A polymorphic value in a snapshot is written with the <c>TypeId</c> the type map gives its type, so its type needs a<br/>
   /// mapping, as a tevent's does. The snapshot type itself needs none: the store knows it from the taggregate's class.</remarks>
   public static IComponentRegistrar NewtonsoftTaggregateSnapshotSerializer(this IComponentRegistrar registrar) =>
      //review-naming: NewtonsoftTaggregateSnapshotSerializer, beside NewtonsoftTeventStoreSerializer and NewtonsoftDocumentDbSerializer.
      _private.TaggregateSnapshots.NewtonsoftTaggregateSnapshotSerializer.RegisterWith(registrar);
}
