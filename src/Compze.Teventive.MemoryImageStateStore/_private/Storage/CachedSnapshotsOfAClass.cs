using Compze.Teventive.MemoryImageStateStore._internal;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>What a load cache holds of one class, for one load: each snapshot by the key of what held it in the storage, with its stamp, as the<br/>
/// cache's parts hold them. It gives the load the snapshot it holds of what the storage holds unchanged, and after the load, if the load took<br/>
/// anything else, the cache's content anew.</summary>
///<remarks>The parts are read, and written, on the <see cref="LoadingThreads"/>, each part apart.</remarks>
sealed class CachedSnapshotsOfAClass
{
   ///<summary>How many snapshots a part of the cache holds at most: enough that a part's work dwarfs what handing it to a thread costs, few<br/>
   /// enough that a class of a few thousand taggregates has parts for several threads.</summary>
   const int SnapshotsPerPart = 1_000;

   readonly ILoadCacheFormat _format;
   readonly Type _snapshotType;
   readonly LoadingThreads _threads;
   readonly IReadOnlyDictionary<string, CachedSnapshot> _byKey;
   int _snapshotsGiven;

   CachedSnapshotsOfAClass(ILoadCacheFormat format, Type snapshotType, LoadingThreads threads, IReadOnlyDictionary<string, CachedSnapshot> byKey)
   {
      _format = format;
      _snapshotType = snapshotType;
      _threads = threads;
      _byKey = byKey;
   }

   ///<summary>What <paramref name="content"/>, a cache's content as <paramref name="format"/> wrote it, holds of snapshots of<br/>
   /// <paramref name="snapshotType"/>, its parts read on <paramref name="threads"/>: nothing if it is null, as before the first load, or the format<br/>
   /// finds it of another format or shape.</summary>
   internal static CachedSnapshotsOfAClass In(byte[]? content, ILoadCacheFormat format, Type snapshotType, LoadingThreads threads)
   {
      var parts = content == null ? [] : format.PartsIn(content, snapshotType);
      var snapshots = threads.Each(parts, LoadingThreads.LoadCachePartsPerBatch, part => format.SnapshotsIn(part, snapshotType));
      return new(format, snapshotType, threads, snapshots.SelectMany(it => it).ToDictionary(it => it.Key, StringComparer.Ordinal));
   }

   ///<summary>The snapshot the cache holds of what the storage holds under <paramref name="key"/>, if that has the <paramref name="stamp"/> it<br/>
   /// had when the cache was written. Null if it has another, or the cache holds no snapshot of it. Called on several threads at once.</summary>
   internal object? SnapshotOf(string key, byte[] stamp)
   {
      if(!_byKey.TryGetValue(key, out var cached) || !cached.Stamp.AsSpan().SequenceEqual(stamp)) return null;
      Interlocked.Increment(ref _snapshotsGiven);
      return cached.Snapshot;
   }

   ///<summary>What the store is to write as the cache, given every taggregate the load took, which <paramref name="asCached"/> gives as the cache<br/>
   /// is to hold it, with the key and stamp of what held it. Null if the load took every snapshot the cache holds, and nothing else: then the<br/>
   /// cache as written still holds, and <paramref name="asCached"/> is called for none.</summary>
   internal byte[]? ContentAfter<TLoaded>(IReadOnlyList<TLoaded> loaded, Func<TLoaded, CachedSnapshot> asCached) =>
      TookEverySnapshotAndOnlyThem(loaded.Count) ? null : ContentHolding(loaded, asCached);

   bool TookEverySnapshotAndOnlyThem(int loaded) => _snapshotsGiven == _byKey.Count && _snapshotsGiven == loaded;

   byte[] ContentHolding<TLoaded>(IReadOnlyList<TLoaded> loaded, Func<TLoaded, CachedSnapshot> asCached) =>
      _format.ContentOf(_threads.Each([..loaded.Chunk(SnapshotsPerPart)], LoadingThreads.LoadCachePartsPerBatch, part => _format.PartHolding([..part.Select(asCached)], _snapshotType)),
                        _snapshotType);
}
