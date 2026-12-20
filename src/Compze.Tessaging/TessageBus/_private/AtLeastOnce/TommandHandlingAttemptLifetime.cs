using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Threading;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Arbitrates a domain method's return, timeout and endpoint stop. Its time, by the <see cref="InboxClock"/>, starts on the<br/>
/// invoking thread after dependencies have been resolved. Timing ends at the winning decision, even if cancellation cleanup runs longer.</summary>
sealed class TommandHandlingAttemptLifetime : IAsyncDisposable
{
   readonly InboxClock _clock;
   readonly TimeSpan _timeout;
   readonly CancellationToken _stopping;
   readonly CancellationTokenSource _cancel = new();
   readonly CancellationTokenRegistration _stopRegistration;
   readonly InboxClock.Alarm _timeoutAlarm;
   readonly IMonitor _monitor = IMonitor.New();
   readonly TaskCompletionSource<End> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Task _notifying = Task.CompletedTask;
   long? _invocationStartedAt;

   internal enum End { Returned, BindingFailed, Stopped, TimedOut }

   internal TommandHandlingAttemptLifetime(InboxClock clock, TimeSpan timeout, CancellationToken stopping)
   {
      _clock = clock;
      _timeout = timeout;
      _stopping = stopping;
      _timeoutAlarm = clock.NewAlarm(OnTimeoutAlarm);
      _stopRegistration = stopping.Register(() => _monitor.Locked(() => Finish(End.Stopped)));
   }

   internal CancellationToken Token => _cancel.Token;
   internal Task<End> Ended => _ended.Task;
   internal DateTime EndedUtc { get; private set; }
   internal TimeSpan Elapsed { get; private set; }

   ///<summary>Called immediately before entering the consumer method.</summary>
   internal void StartInvocation() => _monitor.Locked(() =>
   {
      _stopping.ThrowIfCancellationRequested();
      _invocationStartedAt = _clock.Timestamp();
      _timeoutAlarm.SetToRingIn(_timeout, MaxAlarmDelay);
   });

   ///<summary>Called as the bound method returns or throws, or when preparing to call it failed.</summary>
   internal void OnInvocationEnded() => _monitor.Locked(() =>
   {
      if(_ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) Finish(End.Stopped);
      else if(_invocationStartedAt == null) Finish(End.BindingFailed);
      else Finish(InvocationDuration >= _timeout ? End.TimedOut : End.Returned);
   });

   TimeSpan InvocationDuration => _invocationStartedAt is not {} start ? TimeSpan.Zero : _clock.ElapsedSince(start);

   ///<summary>The longest a timer can be set for, about 24 days: a longer limit sets it again when it rings.</summary>
   static readonly TimeSpan MaxAlarmDelay = TimeSpan.FromMilliseconds(int.MaxValue);

   void OnTimeoutAlarm() => _monitor.Locked(() =>
   {
      if(_invocationStartedAt == null || _ended.Task.IsCompleted) return;
      if(_stopping.IsCancellationRequested) { Finish(End.Stopped); return; }
      var remaining = _timeout - InvocationDuration;
      if(remaining <= TimeSpan.Zero) Finish(End.TimedOut);
      else _timeoutAlarm.SetToRingIn(remaining, MaxAlarmDelay);
   });

   void Finish(End end)
   {
      if(_ended.Task.IsCompleted) return;
      EndedUtc = _clock.UtcNow;
      Elapsed = end == End.TimedOut ? _timeout : InvocationDuration;
      if(end is End.Stopped or End.TimedOut) _notifying = _cancel.CancelAsync();
      _ended.SetResult(end);
   }

   public async ValueTask DisposeAsync()
   {
      await _stopRegistration.DisposeAsync().caf();
      _timeoutAlarm.Dispose();
      await _monitor.Locked(() => _notifying).caf();
      _cancel.Dispose();
   }
}
