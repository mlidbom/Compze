using System.Collections.Concurrent;
using Compze.Contracts;
using Compze.Teventive.TaggregateStores;

namespace Compze.Teventive.MemoryImageStateStore._private.Indexes;

partial class TaggregateIndex<TTaggregate, TKey>
{
   ///<summary>The replacement of this index that a load builds, to file exactly the taggregates the load restored.</summary>
   sealed class Replacement : IIndexReplacement
   {
      readonly TaggregateIndex<TTaggregate, TKey> _index;
      readonly IReadOnlyList<ITaggregate> _loaded;
      readonly FiledTaggregate?[] _filedByPosition; //Each position written by the one loading thread that takes its keys, read once every thread has stopped.
      ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]>? _referencesByKey;

      internal Replacement(TaggregateIndex<TTaggregate, TKey> index, IReadOnlyList<ITaggregate> loaded)
      {
         _index = index;
         _loaded = loaded;
         _filedByPosition = new FiledTaggregate?[loaded.Count];
      }

      ///<remarks>Takes the taggregate's reference here too, on the loading thread that takes its keys for every index, so that the first index,<br/>
      /// in the order they are declared, that files it makes its reference, as when the indexes were built one after another.</remarks>
      public void TakeTheKeysOf(int position)
      {
         if(_loaded[position] is not TTaggregate taggregate) return;
         var keys = _index.KeysOf(taggregate);
         if(keys.Length > 0) _filedByPosition[position] = new FiledTaggregate(_index._store.GetReference<TTaggregate>(taggregate.Id), keys);
      }

      public void FileEachTaggregateUnderItsKeys() =>
         _referencesByKey = new ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]>(
            _filedByPosition.OfType<FiledTaggregate>()
                            .SelectMany(filed => filed.Keys.Select(key => (Key: key, filed.Reference)))
                            .GroupBy(it => it.Key, it => it.Reference)
                            .Select(group => KeyValuePair.Create(group.Key, group.ToArray())));

      public void Install() => _index._committedReferencesByKey = _referencesByKey._assert().NotNull();

      ///<summary>A taggregate the replacement files, with the keys it files it under.</summary>
      sealed class FiledTaggregate
      {
         internal FiledTaggregate(ITaggregateReference<TTaggregate> reference, TKey[] keys)
         {
            Reference = reference;
            Keys = keys;
         }

         internal ITaggregateReference<TTaggregate> Reference { get; }
         internal TKey[] Keys { get; }
      }
   }
}
