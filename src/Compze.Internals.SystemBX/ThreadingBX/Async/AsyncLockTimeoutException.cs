using System.Diagnostics;
using Compze.Threading;

namespace Compze.Internals.SystemBX.ThreadingBX.Async;

public class AsyncLockTimeoutException : Exception
{
   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.WithDefaultTimeout();
   readonly WaitTimeout _stackTraceFetchTimeout;
   string? _blockingThreadStackTrace;

   internal AsyncLockTimeoutException(LockTimeout timeout, WaitTimeout stackTraceFetchTimeout) : base($"Timed out awaiting async lock after {timeout}. This likely indicates an in-memory deadlock. See below for the stacktrace of the blocking thread as it disposes the lock.") =>
      _stackTraceFetchTimeout = stackTraceFetchTimeout;

   public override string Message
   {
      get
      {
         //Todo:review: Blocking loggers and similar in production is not great: This only happens on in-memory deadlocks though, so it does not seem too urgent.
         if(!_monitor.TryAwait(() => _blockingThreadStackTrace != null, waitTimeout: _stackTraceFetchTimeout))
         {
            _blockingThreadStackTrace = $"Failed to get blocking thread stack trace. Timed out after: {_stackTraceFetchTimeout}";
         }
         return $"""
                 {base.Message}
                 ----- Blocking thread lock disposal stack trace-----
                 {_blockingThreadStackTrace}

                 """;
      }
   }

   internal void SetLockReleaseStackTrace(StackTrace blockingThreadStackTrace) =>
      _monitor.Update(() => _blockingThreadStackTrace = blockingThreadStackTrace.ToString());
}
