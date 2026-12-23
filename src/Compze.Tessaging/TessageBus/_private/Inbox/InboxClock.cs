using Compze.Tessaging._private.Clocks;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The endpoint's <see cref="System.TimeProvider"/>, which the inbox measures handling attempts and failing durations by, and which<br/>
/// wakes it for delayed work, retries and timeouts.</summary>
sealed class InboxClock(TimeProvider timeProvider) : AlarmClock(timeProvider)
{
   ///<summary>The time now, truncated to the whole microseconds that every database Compze supports stores, for a time the inbox<br/>
   /// stores and reads back.</summary>
   internal DateTime UtcNowToStore => UtcNow.TruncateToMicroseconds();

   internal bool HasReached(DateTime? time) => time is {} instant && instant <= UtcNow;
}
