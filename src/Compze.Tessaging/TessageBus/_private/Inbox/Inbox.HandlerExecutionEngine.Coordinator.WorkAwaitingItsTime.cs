namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Committed inbox work that has given up its place in the ready line until its earliest handling time, by the<br/>
         /// <see cref="InboxClock"/>. Once the inbox has started, an alarm on that clock wakes the coordinator when the earliest of<br/>
         /// it comes due. The coordinator protects this queue with the same lock as its ready line.</summary>
         sealed class WorkAwaitingItsTime(InboxClock clock) : IDisposable
         {
            ///<summary>The longest the alarm waits before the coordinator looks at the clock again: a correction of the machine's<br/>
            /// clock can make a wait measured from before it too long.</summary>
            static readonly TimeSpan LongestWaitBeforeLookingAgain = TimeSpan.FromMinutes(1);

            readonly InboxClock _clock = clock;
            readonly PriorityQueue<HandlerExecutionTask, DateTime> _waiting = new();
            InboxClock.Alarm? _alarm;

            ///<summary>From now on, <paramref name="wakeForDueWork"/> is called when the earliest work waiting comes due.</summary>
            internal void StartWakingWith(Action wakeForDueWork)
            {
               _alarm = _clock.NewAlarm(wakeForDueWork);
               SetTheAlarmForTheEarliest();
            }

            internal bool TryPostpone(HandlerExecutionTask work)
            {
               if(work.EarliestHandlingTimeUtc is not {} earliest || earliest <= _clock.UtcNow) return false;

               _waiting.Enqueue(work, earliest);
               if(_waiting.Peek() == work) SetTheAlarmForTheEarliest();
               return true;
            }

            internal void ReleaseDueWork(Action<HandlerExecutionTask> enqueueReady)
            {
               while(_waiting.TryPeek(out _, out var earliest) && _clock.HasReached(earliest))
                  enqueueReady(_waiting.Dequeue());
               SetTheAlarmForTheEarliest();
            }

            ///<summary>Sets the alarm for the earliest work waiting, which isn't due yet, or unsets it when no work waits.</summary>
            void SetTheAlarmForTheEarliest()
            {
               if(_alarm == null) return;
               if(_waiting.TryPeek(out _, out var earliest)) _alarm.SetToRingIn(earliest - _clock.UtcNow, LongestWaitBeforeLookingAgain);
               else _alarm.Unset();
            }

            public void Dispose() => _alarm?.Dispose();
         }
      }
   }
}
