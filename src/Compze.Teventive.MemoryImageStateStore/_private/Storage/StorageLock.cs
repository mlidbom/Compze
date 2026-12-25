using Compze.Internals.Contracts;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The lock of a memory image state store's storage, such as its folder or its tables, which one memory image at a time holds: taken by<br/>
/// the first load, and released when the storage is disposed, but never while a write of this memory image can still land in the storage.</summary>
///<remarks>Every use of the storage is made through the lock: a load, a write outside any unit of work, such as of every taggregate anew, and a<br/>
/// unit of work's write, which is under way from its preparing until its unit of work has completed, for as long as it can still land.<br/>
/// Disposal rejects new uses, waits for those under way to end, and only then releases the lock. So the next memory<br/>
/// image to take the lock never shares the storage with a write of this one, which would land over what that one writes.</remarks>
///<remarks>A unit of work that hasn't prepared its write when disposal starts fails as it prepares, and rolls back. One that has prepared it<br/>
/// commits or rolls back as it would have, and the lock is released after that. Disposing waits at most<br/>
/// <see cref="ActiveUseTimeout"/>: should a use still be under way then, it throws, and the lock stays held, until the process ends,<br/>
/// rather than be released while a write can still land. A first load waiting for another memory image to release the storage is a use<br/>
/// under way too.</remarks>
sealed class StorageLock : IAsyncDisposable
{
   ///<summary>How long disposing waits for the uses under way to end. Each ends by itself: the wait is bounded so that a use that never ends<br/>
   /// fails disposing loudly, instead of hanging it.</summary>
   static readonly WaitTimeout ActiveUseTimeout = WaitTimeout.Minutes(1);

   readonly string _storageLocation;
   readonly Func<IAsyncDisposable> _take;
   readonly IAwaitableThreadShared<LockState> _state = IAwaitableThreadShared.New(new LockState());

   ///<summary>The lock for storage in <paramref name="storageLocation"/>, which <paramref name="take"/> takes, or throws<br/>
   /// a timeout exception if another memory image still holds the lock.</summary>
   internal StorageLock(string storageLocation, Func<IAsyncDisposable> take)
   {
      _storageLocation = storageLocation;
      _take = take;
   }

   ///<summary>Runs <paramref name="load"/>, a load of the storage, holding the lock: the first load takes it first. If taking it fails,<br/>
   /// nothing is taken, and the next load tries again. If <paramref name="load"/> fails, the lock stays held. Called under the store's loading monitor, so no two loads take the lock.</summary>
   internal TResult RunLoad<TResult>(Func<TResult> load)
   {
      var isTaken = _state.Update(it => it.StartLoad(_storageLocation));
      try
      {
         if(!isTaken)
         {
            var taken = _take();
            _state.Update(it => it.Hold(taken));
         }

         return load();
      }
      finally
      {
         EndUse();
      }
   }

   ///<summary>Runs <paramref name="write"/>, a write of the storage outside any unit of work, such as of every taggregate anew.</summary>
   internal void RunWrite(Action write)
   {
      _state.Update(it => it.StartWrite(_storageLocation));
      try
      {
         write();
      }
      finally
      {
         EndUse();
      }
   }

   ///<summary>Prepares a unit of work's write with <paramref name="prepare"/>, which is given the write under way, for the prepared write to<br/>
   /// end once its unit of work has completed. If <paramref name="prepare"/> throws, the write ends at once, as nothing can land.</summary>
   internal TPreparedWrite PrepareWrite<TPreparedWrite>(Func<ActiveWrite, TPreparedWrite> prepare)
   {
      var activeWrite = StartUnitOfWorkWrite();
      try
      {
         return prepare(activeWrite);
      }
      catch
      {
         activeWrite.End();
         throw;
      }
   }

   ///<summary>As <see cref="PrepareWrite{TPreparedWrite}"/>, for a <paramref name="prepareAsync"/> that awaits.</summary>
   internal async Task<TPreparedWrite> PrepareWriteAsync<TPreparedWrite>(Func<ActiveWrite, Task<TPreparedWrite>> prepareAsync)
   {
      var activeWrite = StartUnitOfWorkWrite();
      try
      {
         return await prepareAsync(activeWrite).caf();
      }
      catch
      {
         activeWrite.End();
         throw;
      }
   }

   ActiveWrite StartUnitOfWorkWrite()
   {
      _state.Update(it => it.StartWrite(_storageLocation));
      return new ActiveWrite(this);
   }

   void EndUse() => _state.Update(it => it.EndUse());

   ///<summary>Rejects every use from now on, waits for the uses under way to end, then releases the lock, if a load has taken it, for the<br/>
   /// next memory image to take.</summary>
   public async ValueTask DisposeAsync()
   {
      _state.Update(it => it.MarkDisposed());
      if(!await _state.TryAwaitAsync(it => it.IsIdle, timeout: ActiveUseTimeout).caf())
         throw new TimeoutException($"The memory image state store with its storage in {_storageLocation} is disposed, and waited {ActiveUseTimeout} for its uses of the storage under way to end: {_state.Read(it => it.ActiveUses)} still haven't. "
                                  + "It holds the storage until the process ends, so that no other memory image takes it while a write of this one can still land.");
      if(_state.Update(it => it.DetachLock()) is {} toRelease)
         await toRelease.DisposeAsync().caf();
   }

   ///<summary>A unit of work's write, under way from its preparing until its unit of work has completed: <see cref="End"/>.</summary>
   internal sealed class ActiveWrite
   {
      readonly StorageLock _lock;
      bool _hasEnded;

      internal ActiveWrite(StorageLock storageLock) => _lock = storageLock;

      ///<summary>The unit of work has completed, or the write failed to prepare: the write can no longer land.</summary>
      internal void End()
      {
         State.Assert(!_hasEnded, () => "A write of a memory image state store's storage ended twice.");
         _hasEnded = true;
         _lock.EndUse();
      }
   }

   ///<summary>Whether the lock is taken, how many uses of the storage are under way, and whether disposing has begun.</summary>
   sealed class LockState
   {
      IAsyncDisposable? _taken;
      bool _isDisposed;

      internal int ActiveUses { get; private set; }

      internal bool IsIdle => ActiveUses == 0;

      ///<summary>Starts a load and returns whether a previous load already took the lock.</summary>
      internal bool StartLoad(string storageLocation)
      {
         AssertNotDisposed(storageLocation);
         ActiveUses++;
         return _taken != null;
      }

      internal void StartWrite(string storageLocation)
      {
         AssertNotDisposed(storageLocation);
         State.Assert(_taken != null, $"The memory image state store with its storage in {storageLocation} writes before it has loaded, and so before it holds its storage.");
         ActiveUses++;
      }

      void AssertNotDisposed(string storageLocation) =>
         State.Assert(!_isDisposed, $"The memory image state store with its storage in {storageLocation} is disposed, as its container is, so it neither loads nor writes any more: another memory image may hold its storage by now.");

      internal void Hold(IAsyncDisposable taken)
      {
         State.Assert(_taken == null, () => "Two loads of a memory image state store took its storage's lock: loads are made one at a time, under the store's loading monitor.");
         _taken = taken;
      }

      internal void EndUse() => ActiveUses--;

      internal void MarkDisposed() => _isDisposed = true;

      ///<summary>The lock taken, to release now, once: a second disposal releases nothing.</summary>
      internal IAsyncDisposable? DetachLock()
      {
         var taken = _taken;
         _taken = null;
         return taken;
      }
   }
}
