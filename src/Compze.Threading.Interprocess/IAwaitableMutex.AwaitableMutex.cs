using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Exceptions;
using Compze.Threading._internal;
using Compze.Threading.Interprocess._private;

namespace Compze.Threading.Interprocess;

public partial interface IAwaitableMutex
{
#pragma warning disable CS0618 // Type or member is obsolete
   private class AwaitableMutex : IAwaitableMutex, ILockInternals
#pragma warning restore CS0618 // Type or member is obsolete
   {
      ///<summary>Bounds each <see cref="InterprocessSignal.TryAwait(TimeSpan, ref long, StartedWait, CancellationToken)"/> chunk while awaiting a condition:
      /// whenever a chunk times out without a signal, the waiter probes the mutex to detect abandonment.<br/>
      /// The interval is thus both the worst-case abandoned-mutex detection latency and a once-per-interval wakeup floor on the
      /// power cost of a long wait — keep it long; abandonment is a rare crash scenario.</summary>
      static readonly TimeSpan AbandonedMutexCheckInterval = TimeSpan.FromSeconds(1);

      readonly IMutex _mutex;
      readonly InterprocessSignal _signal;

      internal AwaitableMutex(string name, bool global, DirectoryInfo directory, LockTimeout? lockTimeout, WaitTimeout? waitTimeout, Action? onAbandonedMutex)
      {
         _signal = new InterprocessSignal(name, directory);

         // Wrap the user's callback so abandoned-mutex detection also raises the signal,
         // waking any thread stuck waiting for a signal.
         var wrappedOnAbandonedMutex = () =>
         {
            _signal.Raise();
            onAbandonedMutex?.Invoke();
         };

         _mutex = global
                     ? IMutex.Global(name, lockTimeout, wrappedOnAbandonedMutex)
                     : IMutex.Local(name, lockTimeout, wrappedOnAbandonedMutex);

         WaitTimeout = waitTimeout ?? WaitTimeout.Default;
      }

      public LockTimeout LockTimeout => _mutex.LockTimeout;
      public long ContentionCount => _mutex.ContentionCount;
      public WaitTimeout WaitTimeout { get; }
      public bool IsGlobal => _mutex.IsGlobal;
      public string Name => _mutex.Name;

      public IReadLock TakeReadLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null) => (IReadLock)_mutex.TakeLock(cancellationToken, timeout);

      public IUpdateLock TakeUpdateLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         var mutexLock = _mutex.TakeLock(cancellationToken, timeout);
         return new UpdateLockDisposer(_signal, mutexLock);
      }

      public IReadLock TakeReadLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         (IReadLock?)TryTakeLockWhen(condition, waitTimeout, lockTimeout, isUpdate: false, cancellationToken) ?? throw new AwaitingConditionTimeoutException();

      public IUpdateLock TakeUpdateLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         (IUpdateLock?)TryTakeLockWhen(condition, waitTimeout, lockTimeout, isUpdate: true, cancellationToken) ?? throw new AwaitingConditionTimeoutException();

      public IReadLock? TryTakeReadLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         (IReadLock?)TryTakeLockWhen(condition, waitTimeout, lockTimeout, isUpdate: false, cancellationToken);

      public IUpdateLock? TryTakeUpdateLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         (IUpdateLock?)TryTakeLockWhen(condition, waitTimeout, lockTimeout, isUpdate: true, cancellationToken);

      IDisposable? TryTakeLockWhen(Func<bool> condition, WaitTimeout? waitTimeout, LockTimeout? lockTimeout, bool isUpdate, CancellationToken cancellationToken)
      {
         var effectiveWaitTimeout = waitTimeout ?? WaitTimeout;
         var effectiveLockTimeout = lockTimeout ?? LockTimeout;

         var wait = StartedWait.Begin(effectiveWaitTimeout);

         // Take the lock (reentrant if caller already holds it)
         var mutexLock = _mutex.TakeLock(cancellationToken, effectiveLockTimeout);
         try
         {
            while(!condition())
            {
               cancellationToken.ThrowIfCancellationRequested();

               if(wait.HasExpired)
               {
                  // Timeout, with the condition just evaluated false: release our lock level, keeping the caller's, and return null
                  mutexLock.Dispose();
                  return null;
               }

               // Snapshot the signal baseline while holding the lock — any signal raised after this point will be visible to TryAwait.
               var baseline = _signal.Snapshot();

               // Release ALL nesting levels (including outer locks held by the caller),
               // analogous to Monitor.Wait() which releases all recursive lock levels.
               var depth = _mutex.ReleaseAllNestingLevels();
               if(Thread.GetData(Thread.GetNamedDataSlot("EndpointStopStudyOwner")) is "Receiver" &&
                  AppContext.GetData("EndpointStopStudyAtWait") is Action reachedTheWait)
                  reachedTheWait();

               try
               {
                  while(!_signal.TryAwait(wait.TimeRemainingButNoMoreThan(AbandonedMutexCheckInterval), ref baseline, wait, cancellationToken))
                  {
                     // On expiry, go back to evaluating the condition once more before giving up, as the monitor's waits do: a wait that times out has seen its condition false.
                     if(wait.HasExpired) break;

                     // Probe the mutex to detect abandoned-mutex scenarios (triggers AbandonedMutexException → callback raises signal)
                     _mutex.TryTakeLock(LockTimeout.Zero, cancellationToken)?.Dispose();
                  }
               }
               catch
               {
                  // Mirror Monitor.Wait() semantics: always reacquire the lock before letting exceptions propagate.
                  // This ensures callers' using blocks can dispose locks without hitting "mutex not owned" errors.
                  _mutex.ReacquireToNestingDepth(depth, effectiveLockTimeout);
                  throw;
               }

               // Signal received, or the wait expired — reacquire to full depth (including our level) and re-check condition
               _mutex.ReacquireToNestingDepth(depth, effectiveLockTimeout);
            }
         }
         catch
         {
            mutexLock.Dispose();
            throw;
         }

         // Condition is true while holding the lock
         return isUpdate ? new UpdateLockDisposer(_signal, mutexLock) : (IReadLock)mutexLock;
      }

      public Task<bool> TryAwaitAsync(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryExecuteWhenAsync(condition, static () => {}, isUpdate: false, waitTimeout, lockTimeout, cancellationToken);

      public Task<bool> TryUpdateWhenAsync(Func<bool> condition, Action action, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryExecuteWhenAsync(condition, action, isUpdate: true, waitTimeout, lockTimeout, cancellationToken);

      ///<summary>The async condition wait <see cref="TryAwaitAsync"/> and <see cref="TryUpdateWhenAsync"/> share: the synchronous wait's steps, with the wait for the<br/>
      /// signal done by <see cref="InterprocessSignal.TryAwaitChangeFromAsync"/>, which holds no thread between its polls.</summary>
      ///<remarks>Only an evaluation that finds <paramref name="condition"/> true, for an update, raises the signal: one that finds it false changed nothing, and raising<br/>
      /// the signal for it would have two waits with false conditions keep waking each other.</remarks>
      async Task<bool> TryExecuteWhenAsync(Func<bool> condition, Action executeOnceTheConditionHolds, bool isUpdate, WaitTimeout? waitTimeout, LockTimeout? lockTimeout, CancellationToken cancellationToken)
      {
         State.Assert(!_mutex.IsHeldByTheCurrentThread, () => "A thread holding this mutex can't start an async condition wait on it: the wait could not release the lock while it waits, as a synchronous wait does, because it may resume on another thread.");

         var effectiveWaitTimeout = waitTimeout ?? WaitTimeout;
         var effectiveLockTimeout = lockTimeout ?? LockTimeout;
         var wait = StartedWait.Begin(effectiveWaitTimeout);

         while(true)
         {
            long signalBaseline;
            var conditionHolds = false;
            var mutexLock = _mutex.TakeLock(cancellationToken, effectiveLockTimeout);
            try
            {
               conditionHolds = condition();
               if(conditionHolds)
               {
                  executeOnceTheConditionHolds();
                  return true;
               }

               cancellationToken.ThrowIfCancellationRequested();
               if(wait.HasExpired) return false;
               // Snapshot the signal baseline while holding the lock — any signal raised after this point will be visible to the wait.
               signalBaseline = _signal.Snapshot();
            }
            finally
            {
               if(conditionHolds && isUpdate) _signal.Raise();
               mutexLock.Dispose();
            }

            await AwaitTheSignalProbingForAnAbandonedMutexAsync(signalBaseline, wait, cancellationToken).caf();
         }
      }

      ///<summary>Awaits the signal changing from <paramref name="signalBaseline"/>, or the wait's expiry, whichever comes first, probing the mutex for abandonment<br/>
      /// whenever an <see cref="AbandonedMutexCheckInterval"/> passes without a signal. Either way the caller evaluates its condition once more next.</summary>
      async Task AwaitTheSignalProbingForAnAbandonedMutexAsync(long signalBaseline, StartedWait wait, CancellationToken cancellationToken)
      {
         while(!await _signal.TryAwaitChangeFromAsync(signalBaseline, wait.TimeRemainingButNoMoreThan(AbandonedMutexCheckInterval), wait, cancellationToken).caf())
         {
            if(wait.HasExpired) return;

            // Probe the mutex to detect abandoned-mutex scenarios (triggers AbandonedMutexException → callback raises signal)
            _mutex.TryTakeLock(LockTimeout.Zero, cancellationToken)?.Dispose();
         }
      }

      public void SetTimeToWaitForStackTrace(WaitTimeout timeToWaitForStackTrace) =>
         ((ILockInternals)_mutex).SetTimeToWaitForStackTrace(timeToWaitForStackTrace);

      public void Dispose()
      {
         _signal.Dispose();
         _mutex.Dispose();
      }

      class UpdateLockDisposer(InterprocessSignal signal, IDisposable mutexLock) : IUpdateLock
      {
#pragma warning disable CA2213
         readonly InterprocessSignal _signal = signal;
#pragma warning restore CA2213
         readonly IDisposable _mutexLock = mutexLock;

         public void Dispose()
         {
            _signal.Raise();
            _mutexLock.Dispose();
         }
      }
   }
}
