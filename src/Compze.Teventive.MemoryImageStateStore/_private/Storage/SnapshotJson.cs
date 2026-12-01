using Compze.Teventive.Taggregates._internal;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The JSON that Compze's storages, the files and the tables, hold of each taggregate: exactly what Compze's serializer of<br/>
/// snapshots (<see cref="ITaggregateSnapshotSerializer"/>) makes of its snapshot, as the snapshot type of its class.</summary>
sealed class SnapshotJson
{
   readonly ITaggregateSnapshotSerializer _serializer;
   readonly IReadOnlyDictionary<Type, SnapshotableTaggregateClass> _classes;

   ///<summary>The JSON of the snapshots of <paramref name="classes"/>, as <paramref name="serializer"/> writes and reads it.</summary>
   internal SnapshotJson(ITaggregateSnapshotSerializer serializer, IEnumerable<SnapshotableTaggregateClass> classes)
   {
      _serializer = serializer;
      _classes = classes.ToDictionary(it => it.Class);
   }

   ///<summary>What the storage holds of <paramref name="snapshot"/>, a snapshot of a <paramref name="taggregateClass"/>.</summary>
   internal string Of(Type taggregateClass, object snapshot) => _serializer.Serialize(snapshot, _classes[taggregateClass].SnapshotType);

   ///<summary>The snapshot of a <paramref name="taggregateClass"/> that <paramref name="json"/> holds, or null for JSON that holds null.</summary>
   internal object? SnapshotIn(string json, SnapshotableTaggregateClass taggregateClass) => _serializer.Deserialize(taggregateClass.SnapshotType, json);

   ///<summary>What a storage whose medium is bytes, the files, holds of <paramref name="snapshot"/>: the text <see cref="Of"/> gives, in UTF-8<br/>
   /// without a byte order mark.</summary>
   internal byte[] Utf8Of(Type taggregateClass, object snapshot) => _serializer.SerializeToUtf8(snapshot, _classes[taggregateClass].SnapshotType);

   ///<summary>The snapshot of a <paramref name="taggregateClass"/> that <paramref name="utf8Json"/>, JSON in UTF-8 without a byte order mark,<br/>
   /// holds, or null for JSON that holds null.</summary>
   internal object? SnapshotIn(ReadOnlySpan<byte> utf8Json, SnapshotableTaggregateClass taggregateClass) => _serializer.DeserializeFromUtf8(taggregateClass.SnapshotType, utf8Json);

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the storage writes state: if the text it<br/>
   /// was read from is what the storage would write for <paramref name="heldSnapshot"/>, or else if <paramref name="loaded"/>'s snapshot<br/>
   /// serializes to that text too, the storage holding the same state written otherwise, such as indented differently.</summary>
   internal bool HoldTheSameState(TaggregateSnapshot loaded, object heldSnapshot)
   {
      var held = Of(loaded.TaggregateClass, heldSnapshot);
      return loaded.TextReadFrom == held || Of(loaded.TaggregateClass, loaded.Snapshot) == held;
   }
}
