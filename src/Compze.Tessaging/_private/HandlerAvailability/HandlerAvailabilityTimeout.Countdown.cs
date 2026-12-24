using Compze.Threading;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailabilityTimeout
{
   ///<summary>What is left of the timeout for one call. It is paused while an endpoint has the call, so that only the time the call<br/>
   /// waits for a handler counts, and all of its waits count together.</summary>
   internal sealed class Countdown
   {
      readonly TimeSpan _duration;
      readonly TimeProvider _clock;
      TimeSpan _countedBeforePause = TimeSpan.Zero;
      long? _resumedAt;

      internal Countdown(TimeSpan duration, TimeProvider clock)
      {
         _duration = duration;
         _clock = clock;
         Resume();
      }

      internal void Resume() => _resumedAt = _clock.GetTimestamp();

      internal void Pause()
      {
         _countedBeforePause = Counted;
         _resumedAt = null;
      }

      internal WaitTimeout Remaining =>
         _duration == Timeout.InfiniteTimeSpan ? WaitTimeout.Infinite
         : Counted < _duration ? new WaitTimeout(_duration - Counted)
         : WaitTimeout.Zero;

      TimeSpan Counted => _resumedAt is {} resumedAt ? _countedBeforePause + _clock.GetElapsedTime(resumedAt) : _countedBeforePause;
   }
}
