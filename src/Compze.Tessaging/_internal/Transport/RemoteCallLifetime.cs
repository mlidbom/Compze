using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Tessaging._internal.Transport;

///<summary>A deadline is converted to a monotonic timer once. Rearm long deadlines in intervals representable by a CLR timer.</summary>
sealed class RemoteCallLifetime : IAsyncDisposable
{
   static readonly TimeSpan LongestTimerInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
   readonly CancellationTokenSource _source;
   readonly TimeSpan _budget;
   readonly long _started = Stopwatch.GetTimestamp();
   readonly Timer _timer;
   Task? _expiring;
   internal CancellationToken Token => _source.Token;

   internal RemoteCallLifetime(DateTimeOffset deadline, CancellationToken caller, CancellationToken stopping = default)
   {
      _source = CancellationTokenSource.CreateLinkedTokenSource(caller, stopping);
      _budget = deadline - DateTimeOffset.UtcNow;
      _timer = new Timer(_ => ArmOrExpire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
      ArmOrExpire();
   }

   void ArmOrExpire()
   {
      var remaining = _budget - Stopwatch.GetElapsedTime(_started);
      if(remaining <= TimeSpan.Zero) _expiring = _source.CancelAsync();
      else _timer.Change(remaining < LongestTimerInterval ? remaining : LongestTimerInterval, Timeout.InfiniteTimeSpan);
   }

   public async ValueTask DisposeAsync()
   {
      await _timer.DisposeAsync().caf();
      try { if(_expiring != null) await _expiring.caf(); }
      finally { _source.Dispose(); }
   }
}
