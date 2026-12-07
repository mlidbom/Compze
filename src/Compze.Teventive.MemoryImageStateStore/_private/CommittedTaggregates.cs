using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;
using Compze.Threading.Exceptions;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The taggregates a memory image state store holds as committed: read only instances that any thread reads without a lock, and the<br/>
/// indexes that file them. Whatever changes them installs under one lock: a load, and a unit of work's commit.</summary>
sealed class CommittedTaggregates
{
   readonly IReadOnlyList<ITaggregateIndexMaintenance> _indexes;
   readonly LoadingThreads _loadingThreads;
   readonly IMonitor _installingMonitor = IMonitor.New();
   volatile Thread? _threadInAConsistentRead;
   bool _installingACommit;

   //Replaced whole by a load, so that a reader sees either what was committed before it or what it loaded.
   volatile ConcurrentDictionary<EntityId, ITaggregate> _instances = new();

   internal CommittedTaggregates(IReadOnlyList<ITaggregateIndexMaintenance> indexes, LoadingThreads loadingThreads)
   {
      _indexes = indexes;
      _loadingThreads = loadingThreads;
   }

   internal bool ThisThreadIsInAConsistentRead => _threadInAConsistentRead == Thread.CurrentThread;

   internal TResult ConsistentRead<TResult>(Func<TResult> read)
   {
      if(ThisThreadIsInAConsistentRead) return read();
      using var locked = _installingMonitor.TakeLock();
      State.Assert(!_installingACommit, () => "An index key's equality or hash code cannot call ConsistentRead during installation of the commit that is filing it.");
      _threadInAConsistentRead = Thread.CurrentThread;
      try { return read(); }
      finally { _threadInAConsistentRead = null; }
   }

   internal static void AssertSynchronousCallback<TResult>(Func<TResult> read)
   {
      Argument.NotNull(read);
      foreach(var callback in Delegate.EnumerateInvocationList(read))
      {
         var returnType = callback.Method.ReturnType;
         Argument.Assert(!returnType.IsAssignableTo(typeof(Task)) && !returnType.IsDefined(typeof(AsyncMethodBuilderAttribute), inherit: false),
                         () => "ConsistentRead requires a synchronous callback. Finish reading on the calling thread before returning.");
      }
   }

   internal ITaggregate? InstanceOf(EntityId id) => _instances.GetValueOrDefault(id);

   ///<summary>The committed instances by id, as they are now. Enumerated, it doesn't copy, nor take every lock of the dictionary, as its<br/>
   /// <c>Values</c> would; a load that replaces them meanwhile doesn't change what an enumeration begun before it gives.</summary>
   internal IReadOnlyDictionary<EntityId, ITaggregate> Instances => _instances;

   ///<summary>Replaces everything with <paramref name="loaded"/>, what a load restored. The indexes file exactly them.</summary>
   internal void ReplaceWith(IReadOnlyList<ITaggregate> loaded)
   {
      var instances = new ConcurrentDictionary<EntityId, ITaggregate>(loaded.Select(it => KeyValuePair.Create(it.Id, it)));
      foreach(var taggregate in instances.Values) MakeReadOnly(taggregate);
      var indexReplacements = IndexReplacementsFiling(loaded);
      _installingMonitor.Locked(() =>
      {
         foreach(var indexReplacement in indexReplacements) indexReplacement.Install();
         _instances = instances;
      });
   }

   ///<summary>A replacement of each index, filing exactly <paramref name="loaded"/>, built on the loading threads: they take the keys of many<br/>
   /// taggregates at once, each one's for every index, then file many shares of the replacements' keys at once, as many shares of each as<br/>
   /// there are loading threads.</summary>
   IReadOnlyList<IIndexReplacement> IndexReplacementsFiling(IReadOnlyList<ITaggregate> loaded)
   {
      var replacements = _indexes.Select(it => it.BeginReplacement(loaded)).ToList();
      _loadingThreads.Each([..Enumerable.Range(0, loaded.Count)], LoadingThreads.TaggregatesPerBatch, position =>
      {
         foreach(var replacement in replacements) replacement.TakeTheKeysOf(position);
      });
      var shares = KeyShare.Split(_loadingThreads.AtMost);
      _loadingThreads.Each([..replacements.SelectMany(replacement => shares.Select(share => (Replacement: replacement, Share: share)))],
                           LoadingThreads.KeySharesPerBatch,
                           it => it.Replacement.FileUnderTheKeysIn(it.Share));
      return replacements;
   }

   ///<summary>Installs a unit of work's commit: each of <paramref name="changed"/> in its new state, or removed for a deleted one, and<br/>
   /// <paramref name="indexChanges"/>, which its prepare computed.</summary>
   ///<remarks>Unconditionally: the unit of work holds each taggregate's lock, so its commit is the newest of each.</remarks>
   internal void InstallACommit(IReadOnlyList<(EntityId Id, ITaggregate? NewState)> changed, IReadOnlyList<IPreparedIndexChange> indexChanges)
   {
      using var locked = TakeLockToInstallIrrevocableCommit();
      _installingACommit = true;
      try
      {
         foreach(var (id, newState) in changed) Install(id, newState);
         foreach(var indexChange in indexChanges) indexChange.Apply();
      } finally { _installingACommit = false; }
   }

   ILock TakeLockToInstallIrrevocableCommit()
   {
      try { return _installingMonitor.TakeLock(); }
      catch(TakeLockTimeoutException timeout)
      {
         Environment.FailFast("The memory image state store timed out installing an irrevocable commit. The process stops because the memory image is behind the committed state.", timeout);
         throw;
      }
   }

   void Install(EntityId id, ITaggregate? newState)
   {
      if(newState == null)
      {
         _instances.TryRemove(id, out _);
      } else
      {
         MakeReadOnly(newState);
         _instances[id] = newState;
      }
   }

   static void MakeReadOnly(ITaggregate taggregate) => ((ITaggregateStoreInternals)taggregate).MakeReadOnly();
}
