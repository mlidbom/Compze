using System.Text;

namespace Compze.Teventive.Taggregates._internal;

///<summary>Compze's serializer of taggregate snapshots (<see cref="ISnapshotable{TSelf,TSnapshot}"/>): what a store that keeps taggregates<br/>
/// as their state, such as the memory image state store, writes of each snapshot to its storage, and reads back.<br/>
/// A serializer package registers it, such as Compze.Serialization.Newtonsoft with <c>NewtonsoftTaggregateSnapshotSerializer()</c>.</summary>
///<remarks>A snapshot is a consumer's type, so it is serialized as Compze serializes every consumer's type it keeps, never with a<br/>
/// serializer or options of the store's own: a polymorphic value is written with the <c>TypeId</c> the type map gives its type, so<br/>
/// that the consumer can rename its types freely.</remarks>
///<remarks>A storage whose medium is text, such as a table's column, uses <see cref="Serialize"/> and <see cref="Deserialize"/>. One whose<br/>
/// medium is bytes, such as a file, uses <see cref="SerializeToUtf8"/> and <see cref="DeserializeFromUtf8"/>, which a serializer that works in<br/>
/// UTF-8, as System.Text.Json does, implements without a .NET string between it and the bytes. Their default implementations encode<br/>
/// and decode the text, for a serializer that works in text, as Newtonsoft does.</remarks>
interface ITaggregateSnapshotSerializer
{
   ///<summary>The text <paramref name="snapshot"/> is kept as, written as a <paramref name="snapshotType"/>, the snapshot type of its<br/>
   /// taggregate's class: so that a snapshot of a type derived from it is written with its own type.</summary>
   string Serialize(object snapshot, Type snapshotType);

   ///<summary>The <paramref name="snapshotType"/> that <paramref name="text"/>, written by <see cref="Serialize"/>, holds.</summary>
   object? Deserialize(Type snapshotType, string text);

   ///<summary>The text <see cref="Serialize"/> writes, in UTF-8 without a byte order mark.</summary>
   byte[] SerializeToUtf8(object snapshot, Type snapshotType) => Utf8WithoutByteOrderMark.GetBytes(Serialize(snapshot, snapshotType));

   ///<summary>The <paramref name="snapshotType"/> that <paramref name="utf8"/>, the text <see cref="Serialize"/> writes in UTF-8 without a byte<br/>
   /// order mark, holds.</summary>
   object? DeserializeFromUtf8(Type snapshotType, ReadOnlySpan<byte> utf8) => Deserialize(snapshotType, Utf8WithoutByteOrderMark.GetString(utf8));

   static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);
}
