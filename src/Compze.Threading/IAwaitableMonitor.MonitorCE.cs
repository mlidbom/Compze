using Compze.Threading._internal;
using System.Collections.Immutable;
using System.Diagnostics;
using Compze.Threading.Exceptions;
using Compze.Threading.Exceptions._private;

namespace Compze.Threading;

public partial interface IAwaitableMonitor
{
#pragma warning disable CA1001 // The read and update scopes release their caller's lock. The monitor reuses them between acquisitions and owns no disposable resource.
   // ReSharper disable once ArrangeTypeMemberModifiers A false positive on partial types nested in an interface: without private, MonitorCE would be public, a nested type's default in an interface.
   private partial class MonitorCE : IAwaitableMonitor, IMonitor, ILockInternals, MonitorCE.IUpdateLockOwner
#pragma warning restore CA1001
   {
      public ILock TakeLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null) => (ILock)TakeReadLock(cancellationToken, timeout);

      public IReadLock TakeReadLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         Enter(timeout ?? LockTimeout, cancellationToken);
         return _readLock;
      }

      public IUpdateLock TakeUpdateLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         Enter(timeout ?? LockTimeout, cancellationToken);
         return _updateLock;
      }

      public IReadLock TakeReadLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryTakeReadLockWhen(condition, cancellationToken, waitTimeout, lockTimeout) ?? throw new AwaitingConditionTimeoutException();

      public IUpdateLock TakeUpdateLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryTakeUpdateLockWhen(condition, cancellationToken, waitTimeout, lockTimeout) ?? throw new AwaitingConditionTimeoutException();

      public IReadLock? TryTakeReadLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryEnterWhen(condition, waitTimeout ?? WaitTimeout, lockTimeout ?? LockTimeout, cancellationToken) ? _readLock : null;

      public IUpdateLock? TryTakeUpdateLockWhen(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryEnterWhen(condition, waitTimeout ?? WaitTimeout, lockTimeout ?? LockTimeout, cancellationToken) ? _updateLock : null;

      public LockTimeout LockTimeout { get; }
      public WaitTimeout WaitTimeout { get; }
      public long ContentionCount => _monitor.ContentionCount;

      public void SetTimeToWaitForStackTrace(WaitTimeout timeToWaitForStackTrace) => _stackTraceFetchTimeout = timeToWaitForStackTrace;

      readonly ThinMonitorWrapper _monitor = new();

      ReadLock _readLock;
      UpdateLock _updateLock;

      static readonly WaitTimeout DefaultTimeToWaitForStackTrace = WaitTimeout.Seconds(10);

      WaitTimeout _stackTraceFetchTimeout;

      ImmutableArray<TakeMonitorLockTimeoutException> _timeoutExceptionsOnOtherThreads = [];

      ///<summary>Waiters snapshot this task under the monitor. The next update completes it and wakes everyone waiting for that change.</summary>
      TaskCompletionSource? _nextUpdate;

      public MonitorCE(LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
      {
         LockTimeout = lockTimeout ?? LockTimeout.Default;
         WaitTimeout = waitTimeout ?? WaitTimeout.Default;
         _readLock = new ReadLock(this);
         _updateLock = new UpdateLock(this);
         _stackTraceFetchTimeout = DefaultTimeToWaitForStackTrace;
      }

      void Enter(LockTimeout timeout, CancellationToken cancellationToken)
      {
         if(!_monitor.TryTakeLock(timeout, cancellationToken)) throw RegisterTimeoutException(timeout);
      }

      void ReleaseLock()
      {
         SetBlockingThreadsDisposeStackTraceOnRegisteredTimeoutExceptions();
         _monitor.ReleaseLock();
      }

      void IUpdateLockOwner.ReleaseUpdateLock()
      {
         NotifyWaitersAboutUpdate();
         ReleaseLock();
      }

      Exception RegisterTimeoutException(LockTimeout timedOutAfter, string operation = "")
      {
         var exception = new TakeMonitorLockTimeoutException(timedOutAfter, _stackTraceFetchTimeout, operation);
         ImmutableInterlocked.Update(ref _timeoutExceptionsOnOtherThreads, static (registered, newlyRegistered) => registered.Add(newlyRegistered), exception);
         return exception;
      }

      void SetBlockingThreadsDisposeStackTraceOnRegisteredTimeoutExceptions()
      {
         if(_timeoutExceptionsOnOtherThreads.IsEmpty) return;

         var stackTrace = new StackTrace(fNeedFileInfo: true);
         foreach(var exception in ImmutableInterlocked.InterlockedExchange(ref _timeoutExceptionsOnOtherThreads, []))
         {
            exception.SetBlockingThreadsDisposeStackTrace(stackTrace);
         }
      }
   }
}
