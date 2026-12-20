namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class InboxClock
{
   ///<summary>A timer on the <see cref="InboxClock"/>: it rings once each time it is set, when the time it is set for has come by<br/>
   /// that clock.</summary>
   internal sealed class Alarm(ITimer timer) : IDisposable
   {
      readonly ITimer _timer = timer;

      ///<summary>Sets the alarm to ring once, after <paramref name="dueIn"/>, at least a tick from now and at most<br/>
      /// <paramref name="maxDelay"/>, replacing any time it was set for.</summary>
      ///<remarks>To the tick, so that a fake clock moved to the very tick something is due at rings it. At least a tick, so that the<br/>
      /// alarm of a fake clock never rings on the thread that sets it, which may hold a lock the alarm's callback takes. At most<br/>
      /// <paramref name="maxDelay"/>, so that its owner can look at the clock again, such as after a correction of the machine's<br/>
      /// clock has made a wait measured from before it too long.</remarks>
      internal void Schedule(TimeSpan dueIn, TimeSpan maxDelay) =>
         _timer.Change(TimeSpan.FromTicks(Math.Clamp(dueIn.Ticks, 1, maxDelay.Ticks)), Timeout.InfiniteTimeSpan);

      internal void Cancel() => _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

      public void Dispose() => _timer.Dispose();
   }
}
