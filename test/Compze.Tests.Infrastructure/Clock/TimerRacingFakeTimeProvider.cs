using Compze.Threading;
using Microsoft.Extensions.Time.Testing;

namespace Compze.Tests.Infrastructure.Clock;

///<summary>A <see cref="FakeTimeProvider"/> that advances just as a timer is set on it: what a specification that advances its clock<br/>
/// on one thread, while the code under test sets a timer on another, meets only now and then.</summary>
public sealed class TimerRacingFakeTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
{
   readonly IMonitor _monitor = IMonitor.New();
   readonly List<Race> _races = [];

   ///<summary>Advances the clock when a timer is next set to be due in <paramref name="dueTime"/>: after the code that sets it has read<br/>
   /// the clock, and before the timer begins to count. The first of <paramref name="steps"/> is how far. Each later step advances the<br/>
   /// clock in the same way when that same timer is set again.</summary>
   ///<returns>A task that completes once the first step has been taken.</returns>
   public Task AdvanceBeforeTimerCounts(TimeSpan dueTime, params TimeSpan[] steps) => AddRace(new Race(dueTime, afterTimerCounts: false, steps));

   ///<summary>Advances the clock by <paramref name="step"/> when a timer is next set to be due in <paramref name="dueTime"/>: once the timer<br/>
   /// counts, and before the call that sets it returns. A timer that this makes due runs its callback on the thread that sets it.</summary>
   ///<returns>A task that completes once the step has been taken.</returns>
   public Task AdvanceOnceTimerCounts(TimeSpan dueTime, TimeSpan step) => AddRace(new Race(dueTime, afterTimerCounts: true, [step]));

   Task AddRace(Race race)
   {
      _monitor.Locked(() => _races.Add(race));
      return race.Begun;
   }

   Race? TakeRace(TimeSpan dueTime) => _monitor.Locked(() =>
   {
      var race = _races.Find(it => it.DueTime == dueTime);
      if(race != null) _races.Remove(race);
      return race;
   });

   public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
   {
      var timer = new RacedTimer(this, base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));
      timer.Change(dueTime, period);
      return timer;
   }

   sealed class Race(TimeSpan dueTime, bool afterTimerCounts, IEnumerable<TimeSpan> steps)
   {
      readonly bool _afterTimerCounts = afterTimerCounts;
      readonly Queue<TimeSpan> _steps = new(steps);
      readonly TaskCompletionSource _begun = new(TaskCreationOptions.RunContinuationsAsynchronously);

      internal TimeSpan DueTime { get; } = dueTime;
      internal Task Begun => _begun.Task;

      internal bool SetTimer(FakeTimeProvider clock, Func<bool> setTimer)
      {
         if(!_afterTimerCounts) TakeStep();
         var set = setTimer();
         if(_afterTimerCounts) TakeStep();
         return set;

         void TakeStep()
         {
            if(!_steps.TryDequeue(out var step)) return;
            clock.Advance(step);
            _begun.TrySetResult();
         }
      }
   }

   sealed class RacedTimer(TimerRacingFakeTimeProvider clock, ITimer timer) : ITimer
   {
      readonly TimerRacingFakeTimeProvider _clock = clock;
      readonly ITimer _timer = timer;
      Race? _race;

      public bool Change(TimeSpan dueTime, TimeSpan period)
      {
         if(dueTime == Timeout.InfiniteTimeSpan) return _timer.Change(dueTime, period);
         _race ??= _clock.TakeRace(dueTime);
         return _race?.SetTimer(_clock, SetTimer) ?? SetTimer();

         bool SetTimer() => _timer.Change(dueTime, period);
      }

      public void Dispose() => _timer.Dispose();
      public ValueTask DisposeAsync() => _timer.DisposeAsync();
   }
}
