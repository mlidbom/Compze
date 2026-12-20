using Compze.Threading;

namespace Compze.Tessaging._private.Transport;

///<summary>Ends a call on a supplied clock. Disposal waits for an expiry in progress, so a callback cannot cancel<br/>
/// a lifetime that has already disposed its token source. System time preserves the thread-pool independence of <see cref="DedicatedThreadTimer"/>.</summary>
sealed class RemoteCallTimer : IDisposable
{
   static readonly TimeSpan LongestInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
   readonly IMonitor _monitor = IMonitor.New();
   readonly ITimer _timer;
   readonly TimeProvider _clock;
   readonly Action _expire;
   readonly TimeSpan _duration;
   readonly long _startTimestamp;
   bool _disposed;

   internal static IDisposable Schedule(RemoteCallBudget budget, Action expire) =>
      budget.Clock == TimeProvider.System
         ? DedicatedThreadTimer.Schedule(budget.Remaining, expire)
         : new RemoteCallTimer(budget, expire);

   RemoteCallTimer(RemoteCallBudget budget, Action expire)
   {
      _clock = budget.Clock;
      _expire = expire;
      _startTimestamp = _clock.GetTimestamp();
      _duration = budget.Remaining;
      _timer = _clock.CreateTimer(_ => CheckDeadline(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
      CheckDeadline();
   }

   void CheckDeadline() => _monitor.Locked(() =>
   {
      if(_disposed) return;
      var remaining = _duration - _clock.GetElapsedTime(_startTimestamp);
      if(remaining <= TimeSpan.Zero) _expire();
      else _timer.Change(remaining > LongestInterval ? LongestInterval : remaining, Timeout.InfiniteTimeSpan);
   });

   public void Dispose()
   {
      _monitor.Locked(() => { _disposed = true; });
      _timer.Dispose();
   }
}
