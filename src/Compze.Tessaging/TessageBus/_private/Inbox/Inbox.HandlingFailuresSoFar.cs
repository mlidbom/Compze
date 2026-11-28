using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>How a tessage's handling has failed so far: how many of its tries failed, and for how long its handling has been<br/>
   /// failing. The count goes on across the endpoint's processes and across retries; the failing time, which the endpoint's<br/>
   /// <see cref="Endpoints.ExactlyOnce.RetryPolicy"/> decides on, starts over at a retry.</summary>
   internal sealed class HandlingFailuresSoFar
   {
      ///<summary>Those of a tessage no try of which has failed, such as one just received.</summary>
      internal static HandlingFailuresSoFar None { get; } = new(failedTries: 0, failingTime: TimeSpan.Zero);

      ///<summary>Those an unhandled tessage's row records: see <see cref="ITessagingSqlLayer.UnHandledTessage"/>.</summary>
      internal static HandlingFailuresSoFar RecordedFor(ITessagingSqlLayer.UnHandledTessage tessage) => new(tessage.FailedTries, tessage.FailingTime);

      HandlingFailuresSoFar(int failedTries, TimeSpan failingTime)
      {
         FailedTries = failedTries;
         FailingTime = failingTime;
      }

      internal int FailedTries { get; }
      internal TimeSpan FailingTime { get; }

      ///<summary>These, and one more failed try, after which the handling has been failing for <paramref name="failingTime"/>.</summary>
      internal HandlingFailuresSoFar AndAFailedTryAfterFailingFor(TimeSpan failingTime) => new(FailedTries + 1, failingTime);
   }
}
