namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Committed inbox work that has given up its place in the ready line until its earliest handling
         /// time. The coordinator protects this queue with the same lock as its ready line.</summary>
         sealed class WorkAwaitingItsTime(InboxClock clock)
         {
            readonly InboxClock _clock = clock;
            readonly PriorityQueue<HandlerExecutionTask, DateTime> _waiting = new();

            ///<summary>The next UTC instant the dispatch thread must wake for. A manual clock wakes it on change.</summary>
            internal DateTime? NextTimedWakeUtc => !_clock.SignalsTimeChanges && _waiting.TryPeek(out _, out var first) ? first : null;

            internal bool TryPostpone(HandlerExecutionTask work)
            {
               if(work.EarliestHandlingTimeUtc is not {} earliest || earliest <= _clock.UtcNow) return false;

               _waiting.Enqueue(work, earliest);
               return true;
            }

            internal void ReleaseDueWork(Action<HandlerExecutionTask> enqueueReady)
            {
               while(_waiting.TryPeek(out _, out var earliest) && _clock.HasReached(earliest))
                  enqueueReady(_waiting.Dequeue());
            }
         }
      }
   }
}
