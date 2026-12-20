using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>The failed handling attempt count spans restarts and administrative retries. An administrative retry resets<br/>
   /// the failing duration used by the retry policy.</summary>
   internal sealed class HandlingFailureHistory
   {
      ///<summary>No recorded handling failures.</summary>
      internal static HandlingFailureHistory None { get; } = new(failedHandlingAttempts: 0, failingDuration: TimeSpan.Zero);

      ///<summary>Those an unhandled tessage's row records: see <see cref="ITessagingSqlLayer.UnhandledTessage"/>.</summary>
      internal static HandlingFailureHistory FromStoredTessage(ITessagingSqlLayer.UnhandledTessage tessage) => new(tessage.FailedHandlingAttempts, tessage.FailingDuration);

      HandlingFailureHistory(int failedHandlingAttempts, TimeSpan failingDuration)
      {
         FailedHandlingAttempts = failedHandlingAttempts;
         FailingDuration = failingDuration;
      }

      internal int FailedHandlingAttempts { get; }
      internal TimeSpan FailingDuration { get; }

      ///<summary>Includes the latest failed handling attempt and the resulting <paramref name="failingDuration"/>.</summary>
      internal HandlingFailureHistory WithFailedHandlingAttempt(TimeSpan failingDuration) => new(FailedHandlingAttempts + 1, failingDuration);
   }
}
