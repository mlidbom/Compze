namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>Measures handling attempts and failing durations and schedules retries and delayed work using the<br/>
/// endpoint's <see cref="System.TimeProvider"/>. Advancing a fake clock also triggers due timers.</summary>
sealed partial class InboxClock(TimeProvider clock)
{
   readonly TimeProvider _clock = clock;

   ///<summary>The endpoint clock supplied to consumer code through <see cref="AtLeastOnce.GivingUpContext"/>.</summary>
   internal TimeProvider TimeProvider => _clock;

   internal DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

   ///<summary>The time now, truncated to the whole microseconds that every database Compze supports stores, for a time the inbox<br/>
   /// stores and reads back.</summary>
   internal DateTime UtcNowToStore => UtcNow.TruncateToMicroseconds();

   internal bool HasReached(DateTime? time) => time is {} instant && instant <= UtcNow;

   ///<summary>A timestamp to measure time from with <see cref="ElapsedSince"/>.</summary>
   internal long Timestamp() => _clock.GetTimestamp();

   internal TimeSpan ElapsedSince(long timestamp) => _clock.GetElapsedTime(timestamp);

   ///<summary>An alarm on this clock that calls <paramref name="onElapsed"/> when the time it is set for has come. It is set for no<br/>
   /// time yet.</summary>
   internal Alarm CreateAlarm(Action onElapsed) => new(_clock.CreateTimer(_ => onElapsed(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));

   internal Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, _clock, cancellationToken);
}
