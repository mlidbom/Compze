namespace Compze.Teventive.Taggregates._internal;

///<summary>Compze's serializer of taggregate snapshots (<see cref="ISnapshotable{TSelf,TSnapshot}"/>): what a store that keeps taggregates<br/>
/// as their state, such as the memory image state store, writes of each snapshot to its storage, and reads back.<br/>
/// A serializer package registers it, such as Compze.Serialization.Newtonsoft with <c>NewtonsoftTaggregateSnapshotSerializer()</c>.</summary>
///<remarks>A snapshot is a consumer's type, so it is serialized as Compze serializes every consumer's type it keeps, never with a<br/>
/// serializer or options of the store's own: a polymorphic value is written with the <c>TypeId</c> the type map gives its type, so<br/>
/// that the consumer can rename its types freely.</remarks>
interface ITaggregateSnapshotSerializer
{
   ///<summary>The text <paramref name="snapshot"/> is kept as, written as a <paramref name="snapshotType"/>, the snapshot type of its<br/>
   /// taggregate's class: so that a snapshot of a type derived from it is written with its own type.</summary>
   string Serialize(object snapshot, Type snapshotType);

   ///<summary>The <paramref name="snapshotType"/> that <paramref name="text"/>, written by <see cref="Serialize"/>, holds.</summary>
   object? Deserialize(Type snapshotType, string text);
}
