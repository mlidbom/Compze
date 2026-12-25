using System.Text;
using Compze.Internals.Contracts;
using Compze.Teventive.Taggregates._internal;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The JSON that Compze's storages, the files and the tables, hold of each taggregate: exactly what Compze's serializer of<br/>
/// snapshots (<see cref="TaggregateSnapshotSerializer"/>) makes of its snapshot, as the snapshot type of its class.</summary>
sealed class SnapshotJson
{
   readonly TaggregateSnapshotSerializer _serializer;
   readonly IReadOnlyDictionary<Type, SnapshotableTaggregateClass> _classes;

   ///<summary>The JSON of the snapshots of <paramref name="classes"/>, as <paramref name="serializer"/> writes and reads it.</summary>
   internal SnapshotJson(TaggregateSnapshotSerializer serializer, IEnumerable<SnapshotableTaggregateClass> classes)
   {
      _serializer = serializer;
      _classes = classes.ToDictionary(it => it.Class);
      TaggregateClasses = _classes.Keys.ToHashSet();
   }

   ///<summary>The classes whose snapshots it writes and reads.</summary>
   internal IReadOnlySet<Type> TaggregateClasses { get; }

   ///<summary>The declaration the store uses to take and restore snapshots of <paramref name="taggregateClass"/>.</summary>
   internal SnapshotableTaggregateClass GetDeclaredClass(Type taggregateClass)
   {
      Argument.Assert(_classes.TryGetValue(taggregateClass, out var declared),
                      $"The memory image state store persists no {taggregateClass.FullName} in JSON files: it persists {string.Join(", ", _classes.Keys.Select(it => it.FullName))}.");
      return declared!;
   }

   ///<summary>What the storage holds of <paramref name="snapshot"/>, a snapshot of a <paramref name="taggregateClass"/>.</summary>
   internal string Serialize(Type taggregateClass, object snapshot) => _serializer.Serialize(snapshot, _classes[taggregateClass].SnapshotType);

   ///<summary>The snapshot of a <paramref name="taggregateClass"/> that <paramref name="json"/> holds, or null for JSON that holds null.</summary>
   internal object? Deserialize(string json, SnapshotableTaggregateClass taggregateClass) => _serializer.Deserialize(taggregateClass.SnapshotType, json);

   ///<summary>What a storage whose medium is bytes, the files, holds of <paramref name="snapshot"/>: the text <see cref="Serialize"/> gives, in UTF-8<br/>
   /// without a byte order mark.</summary>
   internal byte[] SerializeToUtf8(Type taggregateClass, object snapshot) => _serializer.SerializeToUtf8(snapshot, _classes[taggregateClass].SnapshotType);

   ///<summary>The snapshot of a <paramref name="taggregateClass"/> that the file's <paramref name="content"/> holds.</summary>
   internal object DeserializeFile(byte[] content, SnapshotableTaggregateClass taggregateClass) =>
      _serializer.DeserializeFromUtf8(taggregateClass.SnapshotType, GetUtf8Json(content)) ?? throw new InvalidDataException("The file holds null.");

   ///<summary>The JSON in a file's <paramref name="content"/>, past the optional byte order mark an editor may have written.</summary>
   internal static ReadOnlySpan<byte> GetUtf8Json(byte[] content) => content.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? content.AsSpan(Encoding.UTF8.Preamble.Length) : content;

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the storage writes state: if the text it<br/>
   /// was read from is what the storage would write for <paramref name="heldSnapshot"/>, or else if <paramref name="loaded"/>'s snapshot<br/>
   /// serializes to that text too, the storage holding the same state written otherwise, such as indented differently.</summary>
   internal bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot)
   {
      var held = Serialize(loaded.TaggregateClass, heldSnapshot);
      return loaded.StoredJson == held || Serialize(loaded.TaggregateClass, loaded.Snapshot) == held;
   }
}
