using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A single deadline and cancellation decision for this execution. The first signal owns the cause even if<br/>
/// the other one arrives while the waiting caller resumes. Timers use monotonic elapsed time.</summary>
sealed class RemoteCallLifetime : IAsyncDisposable
{
   enum EndedBy { None, Caller, Deadline, Endpoint }
   static readonly TimeSpan LongestTimerInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
   readonly CancellationTokenSource _source = new();
   readonly CancellationToken _caller;
   readonly CancellationTokenRegistration _callerRegistration;
   readonly CancellationTokenRegistration _stopRegistration;
   readonly TimeSpan _budget;
   readonly long _started = Stopwatch.GetTimestamp();
   readonly Timer _timer;
   int _endedBy;
   Task? _notifying;
   internal CancellationToken Token => _source.Token;
   internal bool DeadlineExpired => (EndedBy)Volatile.Read(ref _endedBy) == EndedBy.Deadline;
   internal RemoteCallDeadline Deadline { get; }

   internal RemoteCallLifetime(RemoteCallDeadline deadline, CancellationToken caller, CancellationToken stopping = default)
   {
      Deadline = deadline;
      _caller = caller;
      _budget = deadline.Instant - DateTimeOffset.UtcNow;
      _timer = new Timer(_ => ArmOrExpire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
      _callerRegistration = caller.Register(() => End(EndedBy.Caller));
      _stopRegistration = stopping.Register(() => End(EndedBy.Endpoint));
      ArmOrExpire();
   }

   void End(EndedBy reason)
   {
      if(Interlocked.CompareExchange(ref _endedBy, (int)reason, (int)EndedBy.None) == (int)EndedBy.None)
         _notifying = _source.CancelAsync();
   }

   void ArmOrExpire()
   {
      var remaining = _budget - Stopwatch.GetElapsedTime(_started);
      if(remaining <= TimeSpan.Zero) End(EndedBy.Deadline);
      else _timer.Change(remaining < LongestTimerInterval ? remaining : LongestTimerInterval, Timeout.InfiniteTimeSpan);
   }

   internal Exception CallerAbandoned(bool mayHaveExecuted)
   {
      if((EndedBy)Volatile.Read(ref _endedBy) == EndedBy.Caller)
         return new RemoteCallCanceledException(mayHaveExecuted, _caller);
      var cause = new TimeoutException($"The remote call deadline {Deadline.Instant:O} expired.");
      return mayHaveExecuted ? new TessageOutcomeUnknownException("The deadline expired after sending may have begun.", cause)
                             : new TessageNotExecutedException("The deadline expired before sending.", cause);
   }

   public async ValueTask DisposeAsync()
   {
      await _timer.DisposeAsync().caf();
      await _callerRegistration.DisposeAsync().caf();
      await _stopRegistration.DisposeAsync().caf();
      try { if(_notifying != null) await _notifying.caf(); }
      finally { _source.Dispose(); }
   }
}
