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
      readonly long _startedAt;
      TimeSpan _pausedTime = TimeSpan.Zero;
      long? _pausedAt;

      internal Countdown(TimeSpan duration, TimeProvider clock)
      {
         _duration = duration;
         _clock = clock;
         _startedAt = clock.GetTimestamp();
      }

      internal void Pause() => _pausedAt = _clock.GetTimestamp();

      ///<summary>Ends the pause. The time it lasted doesn't count.</summary>
      internal void Resume()
      {
         if(_pausedAt is {} pausedAt) _pausedTime += _clock.GetElapsedTime(pausedAt);
         _pausedAt = null;
      }

      ///<summary>Ends the pause as if there had been none, so that the time it lasted counts: no endpoint had the call after all.</summary>
      internal void CancelPause() => _pausedAt = null;

      internal WaitTimeout Remaining =>
         _duration == Timeout.InfiniteTimeSpan ? WaitTimeout.Infinite
         : Counted < _duration ? new WaitTimeout(_duration - Counted)
         : WaitTimeout.Zero;

      TimeSpan Counted => _clock.GetElapsedTime(_startedAt, _pausedAt ?? _clock.GetTimestamp()) - _pausedTime;
   }
}
