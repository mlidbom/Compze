using Compze.Threading;

namespace Compze.Tessaging._private.Clocks;

partial class AlarmClock
{
   ///<summary>Rings once each time it is set, when the time left until then has run out by its <see cref="AlarmClock"/>, and never before.</summary>
   ///<remarks>A ring under way as the alarm is set again, cancelled or disposed still comes, so the callback must tolerate one that is<br/>
   /// no longer wanted.</remarks>
   internal sealed class Alarm : IDisposable
   {
      ///<summary>The longest the timer is set for at a time. The alarm then looks at the clock again, since an adjustment of the<br/>
      /// machine's clock may have changed the time left. It is also well within the longest a timer can be set for.</summary>
      static readonly TimeSpan MaxTimerInterval = TimeSpan.FromMinutes(1);

      ///<summary>The type of the system's timers, which count real time. A <see cref="System.TimeProvider"/> creates them unless it overrides<br/>
      /// <see cref="System.TimeProvider.CreateTimer"/>, as a fake clock does.</summary>
      static readonly Type SystemTimerType = GetSystemTimerType();

      readonly AlarmClock _clock;
      readonly Action _onRing;
      readonly ITimer _timer;
      readonly IMonitor _monitor = IMonitor.New();
      Func<TimeSpan>? _getTimeLeft;
      bool _isDisposed;

      internal Alarm(AlarmClock clock, Action onRing)
      {
         _clock = clock;
         _onRing = onRing;
         _timer = clock.TimeProvider.CreateTimer(_ => OnTimerElapsed(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
      }

      ///<summary>Sets the alarm to ring when <paramref name="getTimeLeft"/> returns zero or less, replacing any time it was set for. If the<br/>
      /// time has come already, it rings at once.</summary>
      ///<param name="getTimeLeft">Reads the alarm's clock and returns the time left. It is called several times, on any thread, so what else it<br/>
      /// reads must not change.</param>
      internal void Set(Func<TimeSpan> getTimeLeft) => _monitor.Locked(() =>
      {
         if(_isDisposed) return;
         _getTimeLeft = getTimeLeft;
         SetTimer(getTimeLeft);
      });

      internal void Cancel() => _monitor.Locked(() =>
      {
         if(_getTimeLeft == null) return;
         _getTimeLeft = null;
         _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
      });

      public void Dispose()
      {
         _monitor.Locked(() =>
         {
            _isDisposed = true;
            _getTimeLeft = null;
         });
         _timer.Dispose();
      }

      void SetTimer(Func<TimeSpan> getTimeLeft)
      {
         var isSet = _clock.Call(_ => _timer.GetType() == SystemTimerType ? TrySetSystemTimer(getTimeLeft) : TrySetAdvanceableTimer(getTimeLeft));
         if(!isSet) RingOnThreadPoolIfDue();
      }

      ///<summary>Sets the timer once. Real time has gone on a little since the clock was read, so the timer elapses that little late.<br/>
      /// Returns false if the time has come.</summary>
      ///<remarks>In whole milliseconds, rounded up: the system's timers cut off the rest, so within the last millisecond the timer would<br/>
      /// elapse at once and be set again, over and over until the time came.</remarks>
      bool TrySetSystemTimer(Func<TimeSpan> getTimeLeft)
      {
         var timeLeft = getTimeLeft();
         if(timeLeft <= TimeSpan.Zero) return false;
         StartTimer(TimeSpan.FromMilliseconds(Math.Ceiling(Min(timeLeft, MaxTimerInterval).TotalMilliseconds)));
         return true;
      }

      ///<summary>Sets the timer so that it elapses no later than the time comes, by a clock that may have been advanced between when it was<br/>
      /// read and when the timer began to count. Returns false if the time has come.</summary>
      ///<remarks>The timer elapses in time if, once it is set, at least as much time is left as it was set for. Otherwise the clock has<br/>
      /// moved, and the timer is set anew, for half the time left, so that the clock can move a little again and the timer still elapses<br/>
      /// in time. A round that fails has at least halved the time left, so the rounds end however the clock moves. A timer that elapses<br/>
      /// early is set again for the rest: one that wraps a system timer, hundreds of times within the last millisecond.</remarks>
      bool TrySetAdvanceableTimer(Func<TimeSpan> getTimeLeft)
      {
         var timeLeft = getTimeLeft();
         var interval = timeLeft;
         while(timeLeft > TimeSpan.Zero)
         {
            interval = Min(interval, MaxTimerInterval);
            StartTimer(interval);
            timeLeft = getTimeLeft();
            if(timeLeft >= interval) return true;
            interval = HalfRoundedUp(timeLeft);
         }
         return false;

         //To the tick, and never zero, which would have the timer elapse at once.
         static TimeSpan HalfRoundedUp(TimeSpan time) => TimeSpan.FromTicks((time.Ticks + 1) / 2);
      }

      void StartTimer(TimeSpan interval) => _timer.Change(interval, Timeout.InfiniteTimeSpan);

      static TimeSpan Min(TimeSpan first, TimeSpan second) => first < second ? first : second;

      static Type GetSystemTimerType()
      {
         using var timer = TimeProvider.System.CreateTimer(_ => {}, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
         return timer.GetType();
      }

      void OnTimerElapsed()
      {
         if(IsCalledByCurrentThread) RingOnThreadPoolIfDue();
         else RingIfDue();
      }

      void RingOnThreadPoolIfDue() => ThreadPool.UnsafeQueueUserWorkItem(static it => it.RingIfDue(), this, preferLocal: false);

      ///<summary>Rings if the time has come, and otherwise sets the timer for the time left.</summary>
      void RingIfDue()
      {
         if(_monitor.Locked(TryTakeRing)) _onRing();

         bool TryTakeRing()
         {
            if(_getTimeLeft is not {} getTimeLeft) return false;
            if(_clock.Call(_ => getTimeLeft()) > TimeSpan.Zero)
            {
               SetTimer(getTimeLeft);
               return false;
            }

            _getTimeLeft = null;
            return true;
         }
      }
   }
}
