using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._private.Indexes;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;
using Compze.Threading.Exceptions;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The committed, read-only taggregates and their indexes. Readers can access them without a lock.<br/>
/// Loads and commits install their changes under the same lock.</summary>
sealed class CommittedTaggregates
{
   readonly IReadOnlyList<ITaggregateIndexMaintenance> _indexes;
   readonly LoadingThreads _loadingThreads;
   readonly IMonitor _commitInstallationMonitor = IMonitor.New();
   volatile Thread? _consistentReadThread;
   bool _isInstallingCommit;

   //Replaced whole by a load, so that a reader sees either what was committed before it or what it loaded.
   volatile ConcurrentDictionary<EntityId, ITaggregate> _instances = new();

   internal CommittedTaggregates(IReadOnlyList<ITaggregateIndexMaintenance> indexes, LoadingThreads loadingThreads)
   {
      _indexes = indexes;
      _loadingThreads = loadingThreads;
   }

   internal bool IsCurrentThreadInConsistentRead => _consistentReadThread == Thread.CurrentThread;

   internal TResult ConsistentRead<TResult>(Func<TResult> read)
   {
      if(IsCurrentThreadInConsistentRead) return read();
      using var locked = _commitInstallationMonitor.TakeLock();
      State.Assert(!_isInstallingCommit, () => "An index key's equality or hash code cannot call ConsistentRead during installation of the commit that is filing it.");
      _consistentReadThread = Thread.CurrentThread;
      try { return read(); }
      finally { _consistentReadThread = null; }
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

   internal ITaggregate? FindInstance(EntityId id) => _instances.GetValueOrDefault(id);

   ///<summary>Committed instances by id. Enumerating this dictionary avoids the copy and locks required by <c>Values</c>.<br/>
   /// A concurrent load replaces the dictionary without changing an enumeration already in progress.</summary>
   internal IReadOnlyDictionary<EntityId, ITaggregate> Instances => _instances;

   ///<summary>Replaces the committed instances and their indexes with those built from <paramref name="loaded"/>.</summary>
   internal void ReplaceWith(IReadOnlyList<ITaggregate> loaded)
   {
      var instances = new ConcurrentDictionary<EntityId, ITaggregate>(loaded.Select(it => KeyValuePair.Create(it.Id, it)));
      foreach(var taggregate in instances.Values) MakeReadOnly(taggregate);
      var indexReplacements = BuildIndexReplacements(loaded);
      _commitInstallationMonitor.Locked(() =>
      {
         foreach(var indexReplacement in indexReplacements) indexReplacement.Install();
         _instances = instances;
      });
   }

   ///<summary>Builds replacement indexes for <paramref name="loaded"/>. The loading threads first extract all index keys<br/>
   /// for each taggregate, then build each index on one thread. A single batch needs only the loading thread.</summary>
   IReadOnlyList<IIndexReplacement> BuildIndexReplacements(IReadOnlyList<ITaggregate> loaded)
   {
      var replacements = _indexes.Select(it => it.CreateReplacement(loaded)).ToList();
      _loadingThreads.ForEach([..Enumerable.Range(0, loaded.Count)], LoadingThreads.TaggregatesPerBatch, position =>
      {
         foreach(var replacement in replacements) replacement.ExtractKeys(position);
      });
      _loadingThreads.ForEach(replacements, LoadingThreads.GetIndexesPerBatch(loaded.Count), it => it.BuildLookupByKey());
      return replacements;
   }

   ///<summary>Installs a unit of work's commit: each of <paramref name="changed"/> in its new state, or removed for a deleted one, and<br/>
   /// <paramref name="indexChanges"/>, which its prepare computed.</summary>
   ///<remarks>Unconditionally: the unit of work holds each taggregate's lock, so its commit is the newest of each.</remarks>
   internal void InstallCommit(IReadOnlyList<(EntityId Id, ITaggregate? NewState)> changed, IReadOnlyList<IPreparedIndexChange> indexChanges)
   {
      using var locked = TakeIrrevocableCommitLock();
      _isInstallingCommit = true;
      try
      {
         foreach(var (id, newState) in changed) Install(id, newState);
         foreach(var indexChange in indexChanges) indexChange.Apply();
      } finally { _isInstallingCommit = false; }
   }

   ILock TakeIrrevocableCommitLock()
   {
      try { return _commitInstallationMonitor.TakeLock(); }
      catch(LockTimeoutException timeout)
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
