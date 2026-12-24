using Compze.Internals.Contracts;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Tracks concurrent handling attempts for all transactional handlers or one nontransactional registration.<br/>
         /// Retry delays consume no capacity. Once due, a retry has priority over the ready queue.</summary>
         sealed class HandlingAttemptCapacity(int maximumConcurrentHandlingAttempts)
         {
            readonly int _maximumConcurrentHandlingAttempts = maximumConcurrentHandlingAttempts;
            int _running;
            int _pendingRetries;
            bool _stopped;

            internal bool IsIdle => _running == 0;

            ///<summary>Whether another handling attempt can start before <see cref="Stop"/>.</summary>
            internal bool HasCapacity => !_stopped && _running < _maximumConcurrentHandlingAttempts;

            ///<summary>Whether capacity is available to the ready queue after giving priority to pending retries.</summary>
            internal bool CanDispatchFromReadyQueue => HasCapacity && _pendingRetries == 0;

            ///<summary>Prevents new handling attempts.</summary>
            internal void Stop() => _stopped = true;

            internal void OnHandlingAttemptStarted() => _running++;

            internal void OnHandlingAttemptEnded()
            {
               State.Assert(_running > 0, () => "A handling attempt ended with no handling attempts running.");
               _running--;
            }

            internal void OnRetryDue() => _pendingRetries++;

            ///<summary>Starts a pending retry using one available slot.</summary>
            internal void OnRetryStarted()
            {
               RemovePendingRetry();
               OnHandlingAttemptStarted();
            }

            internal void RemovePendingRetry()
            {
               State.Assert(_pendingRetries > 0, () => "Cannot remove a pending retry when no retries are pending.");
               _pendingRetries--;
            }
         }
      }
   }
}
