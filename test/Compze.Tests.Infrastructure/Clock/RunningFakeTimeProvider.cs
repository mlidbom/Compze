using System.Diagnostics;
using Compze.Threading;
using Microsoft.Extensions.Time.Testing;

namespace Compze.Tests.Infrastructure.Clock;

///<summary>A <see cref="FakeTimeProvider"/> that runs as fast as real time, starting at the system clock's now, and that a specification<br/>
/// advances past a timeout or an interval at once, rather than wait it out: whatever else runs on the clock, such as an endpoint's look for<br/>
/// an ask every half second, goes on as on the system clock.</summary>
///<remarks>It follows real time every 10 milliseconds, on a thread of the pool, which runs what timers come due then.</remarks>
public sealed class RunningFakeTimeProvider : FakeTimeProvider, IDisposable
{
   readonly PeriodicTimer _ticks = new(TimeSpan.FromMilliseconds(10));
   readonly IMonitor _monitor = IMonitor.New();
   readonly List<(TimeSpan DueTime, TaskCompletionSource Created)> _awaitedTimers = [];

   public RunningFakeTimeProvider() : base(DateTimeOffset.UtcNow) => _ = Task.Run(FollowRealTimeUntilDisposedAsync);

   ///<summary>Completes once a timer due <paramref name="dueTime"/> after it is created is created on the clock, after this call: such as the<br/>
   /// timer of a <see cref="Task.Delay(TimeSpan, TimeProvider)"/> of that time. A specification that awaits it, then advances the clock<br/>
   /// <paramref name="dueTime"/>, brings that timer's end on at once.</summary>
   public Task ATimerIsCreatedDueIn(TimeSpan dueTime) => _monitor.Locked(() =>
   {
      var created = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      _awaitedTimers.Add((dueTime, created));
      return created.Task;
   });

   ///<summary>Advances the clock <paramref name="step"/> at a time, a tenth of a second of real time apart, until <paramref name="task"/> has<br/>
   /// completed: for a wait on the clock whose beginning the specification can't see, which the first step after it began ends. Throws a<br/>
   /// <see cref="TimeoutException"/> if <paramref name="task"/> hasn't completed within a minute of real time.</summary>
   public async Task AdvanceUntilCompletedAsync(Task task, TimeSpan step)
   {
      var realTime = Stopwatch.StartNew();
      while(!task.IsCompleted)
      {
         if(realTime.Elapsed > TimeSpan.FromMinutes(1)) throw new TimeoutException($"The task had not completed a minute after the clock began to be advanced {step} at a time.");
         Advance(step);
         await task.WaitAsync(TimeSpan.FromMilliseconds(100)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); //Ends at the step's tenth of a second, or as the task completes, however it does.
      }
   }

   public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
   {
      var timer = base.CreateTimer(callback, state, dueTime, period);
      foreach(var created in _monitor.Locked(() => TheAwaitedTimersDueIn(dueTime))) created.TrySetResult();
      return timer;
   }

   ///<summary>Stops the clock following real time: it then moves only as it is advanced.</summary>
   public void Dispose() => _ticks.Dispose();

   async Task FollowRealTimeUntilDisposedAsync()
   {
      var realTime = Stopwatch.StartNew();
      var followedUntil = TimeSpan.Zero;
      while(await _ticks.WaitForNextTickAsync().ConfigureAwait(false))
      {
         var now = realTime.Elapsed;
         Advance(now - followedUntil);
         followedUntil = now;
      }
   }

   ///<summary>Takes the awaited timers due <paramref name="dueTime"/> after they are created out of those awaited. Called in the monitor.</summary>
   List<TaskCompletionSource> TheAwaitedTimersDueIn(TimeSpan dueTime)
   {
      var dueThen = _awaitedTimers.Where(it => it.DueTime == dueTime).Select(it => it.Created).ToList();
      _awaitedTimers.RemoveAll(it => it.DueTime == dueTime);
      return dueThen;
   }
}
