using Compze.Threading.Tasks;

namespace Compze.Tessaging._private.Clocks;

///<summary>Reads the time from a <see cref="System.TimeProvider"/>, and has <see cref="Alarm"/>s that ring when a time on it has come. They ring on<br/>
/// time by a clock that a test advances too, also when it advances just as an alarm is set.</summary>
///<remarks>An alarm never rings on a thread that is reading this clock or setting an alarm on it. That thread may hold a lock that the<br/>
/// alarm's callback takes, and be in the middle of a change to what the lock protects. A fake clock would ring it there: it runs the<br/>
/// callbacks of due timers on whichever thread calls it first once its time has moved, be it to advance it, to read it or to<br/>
/// set a timer. The alarm then rings on the thread pool. On a thread that advances the clock, it rings at once.</remarks>
partial class AlarmClock(TimeProvider timeProvider)
{
   ///<summary>How many calls to an <see cref="AlarmClock"/> are under way on the current thread.</summary>
   [ThreadStatic] static int _callDepth;

   internal TimeProvider TimeProvider { get; } = timeProvider;

   internal DateTime UtcNow => Call(static it => it.TimeProvider.GetUtcNow().UtcDateTime);

   ///<summary>A timestamp to measure time from with <see cref="ElapsedSince"/>.</summary>
   internal long Timestamp() => Call(static it => it.TimeProvider.GetTimestamp());

   internal TimeSpan ElapsedSince(long timestamp) => TimeProvider.GetElapsedTime(timestamp, Timestamp());

   ///<summary>An alarm on this clock that calls <paramref name="onRing"/> when it rings. It isn't set yet.</summary>
   internal Alarm CreateAlarm(Action onRing) => new(this, onRing);

   ///<summary>Completes when the time left has run out. <paramref name="getTimeLeft"/> is what <see cref="Alarm.Set"/> takes.</summary>
   internal async Task DelayAsync(Func<TimeSpan> getTimeLeft, CancellationToken cancellationToken)
   {
      var elapsed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      using var alarm = CreateAlarm(elapsed.SetResult);
      alarm.Set(getTimeLeft);
      await elapsed.Task.WaitAsync(cancellationToken).caf();
   }

   static bool IsCalledByCurrentThread => _callDepth > 0;

   TResult Call<TResult>(Func<AlarmClock, TResult> call)
   {
      _callDepth++;
      try { return call(this); }
      finally { _callDepth--; }
   }
}
