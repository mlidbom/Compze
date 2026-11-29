using Compze.Teventive.Taggregates._internal;

namespace Compze.Teventive.MemoryImageStateStore._private.Migration;

///<summary>The one move of a store's storage from what an earlier serializer wrote to what Compze's serializer writes, which<br/>
/// <see cref="MemoryImageStateStoreBuilder.ReadingOnceWhatAnEarlierSerializerWrote"/> declares: the serializer the storage writes and<br/>
/// reads its snapshots with, which reads with the consumer's earlier reader while the storage loads what that serializer wrote, and<br/>
/// with Compze's otherwise.</summary>
///<remarks>Of the migration build only, which is never released: the storage that holds no record of the move reads everything with the<br/>
/// earlier reader at its first load, writes it all anew with Compze's serializer, and records the move in the same commit, so that a<br/>
/// later load, such as the next start's, reads with Compze's serializer.</remarks>
sealed class MoveFromAnEarlierSerializer(ITaggregateSnapshotSerializer compzesSerializer, Func<Type, string, object?> readAsTheEarlierSerializerWroteIt) : ITaggregateSnapshotSerializer
{
   readonly ITaggregateSnapshotSerializer _compzesSerializer = compzesSerializer;
   readonly Func<Type, string, object?> _readAsTheEarlierSerializerWroteIt = readAsTheEarlierSerializerWroteIt;
   bool _isReadingWhatTheEarlierSerializerWrote;

   ///<summary>The text of the record of the move, which the storage keeps with what it wrote.</summary>
   internal const string RecordOfTheMove = "Compze's serializer wrote this storage: the memory image state store moved it from what an earlier serializer wrote.";

   public string Serialize(object snapshot, Type snapshotType) => _compzesSerializer.Serialize(snapshot, snapshotType);

   public object? Deserialize(Type snapshotType, string text) =>
      _isReadingWhatTheEarlierSerializerWrote ? _readAsTheEarlierSerializerWroteIt(snapshotType, text) : _compzesSerializer.Deserialize(snapshotType, text);

   ///<summary>Runs <paramref name="load"/>, which reads what the earlier serializer wrote. Called under the storage's lock, by one load at a time.</summary>
   internal TResult WhileReadingWhatTheEarlierSerializerWrote<TResult>(Func<TResult> load)
   {
      _isReadingWhatTheEarlierSerializerWrote = true;
      try
      {
         return load();
      }
      finally
      {
         _isReadingWhatTheEarlierSerializerWrote = false;
      }
   }
}
