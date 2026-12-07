using System.Collections.Concurrent;
using Compze.Contracts;
using Compze.Teventive.TaggregateStores;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private;

partial class TaggregateIndex<TTaggregate, TKey>
{
   ///<summary>The replacement of this index that a load builds, to file exactly the taggregates the load restored.</summary>
   sealed class Replacement : IIndexReplacement
   {
      readonly TaggregateIndex<TTaggregate, TKey> _index;
      readonly IReadOnlyList<ITaggregate> _loaded;
      readonly FiledTaggregate?[] _filedByPosition; //Each position written by the one loading thread that takes its keys, read once every thread has stopped.
      readonly ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]> _referencesByKey = new(); //Each share of the keys filed by one loading thread.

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
         if(keys.Length > 0) _filedByPosition[position] = new FiledTaggregate(_index._store.Reference<TTaggregate>(taggregate.Id), keys);
      }

      public void FileUnderTheKeysIn(KeyShare share)
      {
         var referencesByKey = new Dictionary<TKey, List<ITaggregateReference<TTaggregate>>>();
         foreach(var filed in _filedByPosition.OfType<FiledTaggregate>())
            for(var index = 0; index < filed.Keys.Length; index++)
               if(share.HoldsTheKeyHashedTo(filed.HashCodes[index])) ReferencesUnder(filed.Keys[index]).Add(filed.Reference);

         foreach(var (key, references) in referencesByKey)
         {
            var isTheFirstShareToFileUnderTheKey = _referencesByKey.TryAdd(key, [..references]);
            Invariant.Assert(isTheFirstShareToFileUnderTheKey);
         }

         List<ITaggregateReference<TTaggregate>> ReferencesUnder(TKey key) => referencesByKey.TryGetValue(key, out var references) ? references : referencesByKey[key] = [];
      }

      public void Install() => _index._committedReferencesByKey = _referencesByKey;

      ///<summary>A taggregate the replacement files, with the keys it files it under, and the hash code of each, which tells the share of the keys<br/>
      /// it is in.</summary>
      sealed class FiledTaggregate
      {
         internal FiledTaggregate(ITaggregateReference<TTaggregate> reference, TKey[] keys)
         {
            Reference = reference;
            Keys = keys;
            HashCodes = [..keys.Select(EqualityComparer<TKey>.Default.GetHashCode)];
         }

         internal ITaggregateReference<TTaggregate> Reference { get; }
         internal TKey[] Keys { get; }
         internal int[] HashCodes { get; }
      }
   }
}
