using Compze.Tessaging._private.Clocks;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport;

///<summary>Ends a call when the clock of its <see cref="RemoteCallBudget"/> reaches its deadline. Disposal waits for an expiry in progress,<br/>
/// so a callback cannot cancel a lifetime that has already disposed its token source. System time preserves the thread-pool<br/>
/// independence of <see cref="DedicatedThreadTimer"/>.</summary>
sealed class RemoteCallTimer : IDisposable
{
   readonly IMonitor _monitor = IMonitor.New();
   readonly AlarmClock.Alarm _alarm;
   readonly Action _expire;
   bool _disposed;

   internal static IDisposable Schedule(RemoteCallBudget budget, Action expire) =>
      budget.Clock == TimeProvider.System
         ? DedicatedThreadTimer.Schedule(budget.Remaining, expire)
         : new RemoteCallTimer(budget, expire);

   RemoteCallTimer(RemoteCallBudget budget, Action expire)
   {
      _expire = expire;
      _alarm = new AlarmClock(budget.Clock).CreateAlarm(Expire);
      _alarm.Set(() => budget.Remaining);
   }

   void Expire() => _monitor.Locked(() =>
   {
      if(!_disposed) _expire();
   });

   public void Dispose()
   {
      _monitor.Locked(() => { _disposed = true; });
      _alarm.Dispose();
   }
}
