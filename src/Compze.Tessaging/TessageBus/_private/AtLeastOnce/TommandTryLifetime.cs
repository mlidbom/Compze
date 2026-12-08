using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Threading;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Arbitrates a domain method's return, timeout and endpoint stop. Its time, by the <see cref="InboxClock"/>, starts on the<br/>
/// invoking thread after dependencies have been resolved. Timing ends at the winning decision, even if cancellation cleanup runs longer.</summary>
sealed class TommandTryLifetime : IAsyncDisposable
{
   readonly InboxClock _clock;
   readonly TimeSpan _limit;
   readonly CancellationToken _stopping;
   readonly CancellationTokenSource _cancel = new();
   readonly CancellationTokenRegistration _stopRegistration;
   readonly InboxClock.Alarm _timeIsUp;
   readonly IMonitor _monitor = IMonitor.New();
   readonly TaskCompletionSource<End> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Task _notifying = Task.CompletedTask;
   long? _began;

   internal enum End { Returned, BindingFailed, Stopped, TimedOut }

   internal TommandTryLifetime(InboxClock clock, TimeSpan limit, CancellationToken stopping)
   {
      _clock = clock;
      _limit = limit;
      _stopping = stopping;
      _timeIsUp = clock.NewAlarm(TimeMayBeUp);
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
      _began = _clock.Timestamp();
      _timeIsUp.SetToRingIn(_limit, LongestAlarm);
   });

   ///<summary>Called as the bound method returns or throws, or when preparing to call it failed.</summary>
   internal void Returned() => _monitor.Locked(() =>
   {
      if(_ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) Finish(End.Stopped);
      else if(_began == null) Finish(End.BindingFailed);
      else Finish(TimeSinceInvocationBegan >= _limit ? End.TimedOut : End.Returned);
   });

   TimeSpan TimeSinceInvocationBegan => _began is not {} start ? TimeSpan.Zero : _clock.ElapsedSince(start);

   ///<summary>The longest a timer can be set for, about 24 days: a longer limit sets it again when it rings.</summary>
   static readonly TimeSpan LongestAlarm = TimeSpan.FromMilliseconds(int.MaxValue);

   void TimeMayBeUp() => _monitor.Locked(() =>
   {
      if(_began == null || _ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) { Finish(End.Stopped); return; }
      var left = _limit - TimeSinceInvocationBegan;
      if(left <= TimeSpan.Zero) Finish(End.TimedOut);
      else _timeIsUp.SetToRingIn(left, LongestAlarm);
   });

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
      _timeIsUp.Dispose();
      await _monitor.Locked(() => _notifying).caf();
      _cancel.Dispose();
   }
}
