namespace Compze.Tessaging.TessageBus._private.TessageHandling;

///<summary>Runs the first three handling attempts without delay. Subsequent delays double from one second to a<br/>
/// maximum of one minute, allowing immediate recovery from deadlocks and slower retries during failover.</summary>
class HandlingRetrySchedule
{
   const int ImmediateHandlingAttempts = 3;
   static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(1);
   static readonly TimeSpan LongestDelay = TimeSpan.FromMinutes(1);

   int _consecutiveFailures;

   ///<summary>Records a consecutive failure and returns the delay before the next handling attempt.</summary>
   internal TimeSpan RecordFailureAndGetRetryDelay() => GetRetryDelay(++_consecutiveFailures);

   internal static TimeSpan GetRetryDelay(int failedHandlingAttempts)
   {
      if(failedHandlingAttempts < ImmediateHandlingAttempts) return TimeSpan.Zero;

      var doublings = Math.Min(failedHandlingAttempts - ImmediateHandlingAttempts, 10);
      var delay = FirstDelay * (1 << doublings);
      return delay < LongestDelay ? delay : LongestDelay;
   }
}
