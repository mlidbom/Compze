using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Threading;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Arbitrates a domain method's return, timeout and endpoint stop. Its clock starts on the invoking thread
/// after dependencies have been resolved. Timing ends at the winning decision, even if cancellation cleanup runs longer.</summary>
sealed class TommandTryLifetime : IAsyncDisposable
{
   readonly InboxClock _clock;
   readonly TimeSpan _limit;
   readonly CancellationToken _stopping;
   readonly CancellationTokenSource _cancel = new();
   readonly CancellationTokenRegistration _stopRegistration;
   readonly Timer? _timer;
   readonly IMonitor _monitor = IMonitor.New();
   readonly TaskCompletionSource<End> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Task _notifying = Task.CompletedTask;
   long? _began;
   DateTime _beganUtc;

   internal enum End { Returned, BindingFailed, Stopped, TimedOut }

   internal TommandTryLifetime(InboxClock clock, TimeSpan limit, CancellationToken stopping)
   {
      _clock = clock;
      _limit = limit;
      _stopping = stopping;
      if(!clock.SignalsTimeChanges)
         _timer = new Timer(static owner => ((TommandTryLifetime)owner!).ClockChanged(), this, Timeout.Infinite, Timeout.Infinite);
      _clock.WakeOnChange(ClockChanged);
      _stopRegistration = stopping.Register(() => _monitor.Locked(() => Finish(End.Stopped)));
   }

   internal CancellationToken Token => _cancel.Token;
   internal Task<End> Ended => _ended.Task;
   internal DateTime EndedUtc { get; private set; }
   internal TimeSpan Elapsed { get; private set; }

   ///<summary>Called immediately before entering the consumer method.</summary>
   internal void BeginInvocation() => _monitor.Locked(() =>
   {
      _stopping.ThrowIfCancellationRequested();
      _began = Stopwatch.GetTimestamp();
      _beganUtc = _clock.UtcNow;
      ArmTimer(_limit);
   });

   ///<summary>Called as the bound method returns or throws, or when preparing to call it failed.</summary>
   internal void Returned() => _monitor.Locked(() =>
   {
      if(_ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) Finish(End.Stopped);
      else if(_began == null) Finish(End.BindingFailed);
      else Finish(TimeSinceInvocationBegan >= _limit ? End.TimedOut : End.Returned);
   });

   TimeSpan TimeSinceInvocationBegan => _began is not {} start ? TimeSpan.Zero :
      _clock.SignalsTimeChanges ? TimeSpan.FromTicks(Math.Max(0, (_clock.UtcNow - _beganUtc).Ticks)) : Stopwatch.GetElapsedTime(start);

   void ClockChanged() => _monitor.Locked(() =>
   {
      if(_began == null || _ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) { Finish(End.Stopped); return; }
      var left = _limit - TimeSinceInvocationBegan;
      if(left <= TimeSpan.Zero) Finish(End.TimedOut);
      else ArmTimer(left);
   });

   void ArmTimer(TimeSpan remaining) =>
      _timer?.Change(TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling(remaining.TotalMilliseconds), 1, int.MaxValue)), Timeout.InfiniteTimeSpan);

   void Finish(End end)
   {
      if(_ended.Task.IsCompleted) return;
      EndedUtc = _clock.UtcNow;
      Elapsed = end == End.TimedOut ? _limit : TimeSinceInvocationBegan;
      if(end is End.Stopped or End.TimedOut) _notifying = _cancel.CancelAsync();
      _ended.SetResult(end);
   }

   public async ValueTask DisposeAsync()
   {
      await _stopRegistration.DisposeAsync().caf();
      _clock.StopWakingOnChange(ClockChanged);
      if(_timer != null) await _timer.DisposeAsync().caf();
      await _monitor.Locked(() => _notifying).caf();
      _cancel.Dispose();
   }
}
