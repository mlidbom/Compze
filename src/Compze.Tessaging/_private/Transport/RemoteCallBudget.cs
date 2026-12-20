using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A deadline on the clock of the caller or receiver that holds it. Only the time remaining travels on the wire.</summary>
readonly struct RemoteCallBudget(RemoteCallDeadline deadline, TimeProvider clock)
{
   internal RemoteCallDeadline Deadline { get; } = deadline;
   internal TimeProvider Clock { get; } = clock;
   internal TimeSpan Remaining => Deadline.Instant - Clock.GetUtcNow();
   internal bool Expired => Remaining <= TimeSpan.Zero;

   internal static RemoteCallBudget FromDeadline(RemoteCallDeadline? deadline, TimeProvider clock) =>
      new(deadline ?? RemoteCallDeadline.Minutes(5, clock), clock);

   ///<summary>The remaining time, rounded up to whole milliseconds when the transport writes the request.</summary>
   internal long MillisecondsRemaining => Math.Max(0, (long)Math.Ceiling(Remaining.TotalMilliseconds));

   internal static RemoteCallBudget FromRemainingMilliseconds(long millisecondsRemaining, TimeProvider clock)
   {
      if(millisecondsRemaining < 0) throw new InvalidDataException("A call's remaining time is negative.");
      var now = clock.GetUtcNow();
      var instant = millisecondsRemaining < (DateTimeOffset.MaxValue - now).TotalMilliseconds
                       ? now.AddMilliseconds(millisecondsRemaining)
                       : DateTimeOffset.MaxValue;
      return new RemoteCallBudget(new RemoteCallDeadline(instant), clock);
   }

   internal void ThrowIfCannotStart(CancellationToken caller)
   {
      if(caller.IsCancellationRequested) throw new RemoteCallCanceledException(false, caller);
      if(Expired) throw new TessageNotExecutedException("The deadline expired before the next navigation step.", new TimeoutException());
   }
}
