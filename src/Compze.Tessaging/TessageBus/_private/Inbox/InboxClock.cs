namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The consumer's clock, the endpoint's <see cref="TimeProvider"/>, as one endpoint's inbox reads it: when scheduled work and<br/>
/// tries come due, how long a try has run and a tessage has been failing, and when failures happened.</summary>
///<remarks>A test that registers a fake <see cref="TimeProvider"/>, which it moves, moves all of these: the timers fire as it passes<br/>
/// the time they were set for.</remarks>
sealed partial class InboxClock(TimeProvider clock)
{
   readonly TimeProvider _clock = clock;

   ///<summary>The endpoint's <see cref="System.TimeProvider"/> itself, which this clock reads, for consumer code the inbox hands the<br/>
   /// endpoint's clock to, such as <see cref="AtLeastOnce.GivingUpContext"/>.</summary>
   internal TimeProvider TimeProvider => _clock;

   internal DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

   ///<summary>The time now, truncated to the whole microseconds that every database Compze supports stores, for a time the inbox<br/>
   /// stores and reads back.</summary>
   internal DateTime UtcNowToStore => UtcNow.TruncateToMicroseconds();

   internal bool HasReached(DateTime? time) => time is {} instant && instant <= UtcNow;

   ///<summary>A timestamp to measure time from with <see cref="ElapsedSince"/>.</summary>
   internal long Timestamp() => _clock.GetTimestamp();

   internal TimeSpan ElapsedSince(long timestamp) => _clock.GetElapsedTime(timestamp);

   ///<summary>An alarm on this clock that calls <paramref name="ring"/> when the time it is set for has come. It is set for no<br/>
   /// time yet.</summary>
   internal Alarm NewAlarm(Action ring) => new(_clock.CreateTimer(_ => ring(), state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));

   internal Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, _clock, cancellationToken);
}
