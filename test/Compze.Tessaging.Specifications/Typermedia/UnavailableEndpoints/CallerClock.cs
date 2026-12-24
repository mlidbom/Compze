using Compze.Threading;
using Microsoft.Extensions.Time.Testing;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Caller's clock, which stands still until a fact advances it. A fact that ends a wait of the Caller's first waits until that wait<br/>
/// counts on the clock: <see cref="AwaitTimedWaitAsync"/>.</summary>
///<remarks>A call determines how much of the timeout is left, and then begins to wait for that long. If a fact advanced the clock between the two,<br/>
/// the wait would count from the later time, on a clock that stands still from then on, and never end.</remarks>
sealed class CallerClock : FakeTimeProvider
{
   static readonly WaitTimeout TimedWaitTimeout = WaitTimeout.Seconds(30);

   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly HashSet<TimedWait> _timedWaits = [];

   ///<summary>Completes once a wait counts on this clock that has <paramref name="timeLeft"/> left.</summary>
   internal async Task AwaitTimedWaitAsync(TimeSpan timeLeft)
   {
      if(!await _monitor.TryAwaitAsync(() => _timedWaits.Any(it => it.EndsAt == GetUtcNow() + timeLeft), waitTimeout: TimedWaitTimeout))
         throw new TimeoutException($"No wait with {timeLeft} left began on the Caller's clock.");
   }

   ///<summary>Creates a timer, and observes it as a timed wait's if it is created already set, as a wait's is. The alarm of a call's deadline sets its<br/>
   /// timer only later, and for a minute at most, which could be taken for a wait.</summary>
   public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
   {
      var timer = base.CreateTimer(callback, state, dueTime, period);
      if(dueTime == Timeout.InfiniteTimeSpan) return timer;

      var timedWait = new TimedWait(this, endsAt: GetUtcNow() + dueTime, timer);
      _monitor.Update(() => { _timedWaits.Add(timedWait); });
      return timedWait;
   }

   void OnEnded(TimedWait timedWait) => _monitor.Update(() => { _timedWaits.Remove(timedWait); });

   ///<summary>The timer of a wait, which disposes it as it ends.</summary>
   sealed class TimedWait(CallerClock clock, DateTimeOffset endsAt, ITimer timer) : ITimer
   {
      readonly CallerClock _clock = clock;
      readonly ITimer _timer = timer;
      internal DateTimeOffset EndsAt { get; } = endsAt;

      public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException("A wait sets its timer once, as it creates it.");

      public void Dispose()
      {
         _clock.OnEnded(this);
         _timer.Dispose();
      }

      public ValueTask DisposeAsync()
      {
         _clock.OnEnded(this);
         return _timer.DisposeAsync();
      }
   }
}
