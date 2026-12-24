using System.Collections.Concurrent;
using Compze.Internals.Contracts;
using Compze.Teventive.TaggregateStores;

namespace Compze.Teventive.MemoryImageStateStore._private.Indexes;

partial class TaggregateIndex<TTaggregate, TKey>
{
   ///<summary>The replacement index for the taggregates restored by a load.</summary>
   sealed class Replacement : IIndexReplacement
   {
      readonly TaggregateIndex<TTaggregate, TKey> _index;
      readonly IReadOnlyList<ITaggregate> _loaded;
      readonly IndexEntry?[] _entriesByPosition; //Each position written by the one loading thread that takes its keys, read once every thread has stopped.
      ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]>? _referencesByKey;

      internal Replacement(TaggregateIndex<TTaggregate, TKey> index, IReadOnlyList<ITaggregate> loaded)
      {
         _index = index;
         _loaded = loaded;
         _entriesByPosition = new IndexEntry?[loaded.Count];
      }

      ///<remarks>The same loading thread extracts all keys for one taggregate in index declaration order.<br/>
      /// The first index that includes the taggregate therefore creates its reference, as in a sequential load.</remarks>
      public void ExtractKeys(int position)
      {
         if(_loaded[position] is not TTaggregate taggregate) return;
         var keys = _index.GetDistinctKeys(taggregate);
         if(keys.Length > 0) _entriesByPosition[position] = new IndexEntry(_index._store.GetReference<TTaggregate>(taggregate.Id), keys);
      }

      public void BuildLookupByKey() =>
         _referencesByKey = new ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]>(
            _entriesByPosition.OfType<IndexEntry>()
                            .SelectMany(entry => entry.Keys.Select(key => (Key: key, entry.Reference)))
                            .GroupBy(it => it.Key, it => it.Reference)
                            .Select(group => KeyValuePair.Create(group.Key, group.ToArray())));

      public void Install() => _index._committedReferencesByKey = _referencesByKey._assert().NotNull();

      ///<summary>A taggregate reference and the keys under which it belongs in the replacement index.</summary>
      sealed class IndexEntry
      {
         internal IndexEntry(ITaggregateReference<TTaggregate> reference, TKey[] keys)
         {
            Reference = reference;
            Keys = keys;
         }

         internal ITaggregateReference<TTaggregate> Reference { get; }
         internal TKey[] Keys { get; }
      }
   }
}
