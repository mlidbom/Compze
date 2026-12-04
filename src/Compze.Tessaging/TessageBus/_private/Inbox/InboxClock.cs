using Compze.Abstractions.Time;
using Compze.Abstractions.Time.Testing;
using Compze.Threading;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The UTC clock for due work and failure records in one endpoint's inbox.</summary>
sealed class InboxClock
{
   internal IUtcTimeTimeSource? TimeSource { private get; set; }
   internal DateTime UtcNow => TimeSource?.UtcNow ?? UtcTimeSource.UtcNow;
   internal bool SignalsTimeChanges => TimeSource is ManualUtcTimeSource;

   internal bool HasReached(DateTime? time) => time is {} instant && instant <= UtcNow;

   ///<summary>The dispatch thread can wait indefinitely when no work needs a timed wake. Recheck a production clock
   /// at least once per minute while work is pending, since a wall-clock correction can make a relative wait too long.</summary>
   internal WaitTimeout WaitUntil(DateTime? time)
   {
      if(time == null) return WaitTimeout.Infinite;
      var milliseconds = Math.Ceiling((time.Value - UtcNow).TotalMilliseconds);
      return WaitTimeout.Milliseconds(Math.Clamp(milliseconds, 0, TimeSpan.FromMinutes(1).TotalMilliseconds));
   }

   internal void WakeOnChange(Action wake)
   {
      if(TimeSource is ManualUtcTimeSource manual) manual.Changed += wake;
   }

   internal void StopWakingOnChange(Action wake)
   {
      if(TimeSource is ManualUtcTimeSource manual) manual.Changed -= wake;
   }
}
