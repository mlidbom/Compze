namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Holds committed work until its earliest handling time. An alarm on the <see cref="InboxClock"/> wakes the<br/>
         /// coordinator when work is due. This queue and the ready queue share the coordinator's lock.</summary>
         sealed class DelayedWorkQueue(InboxClock clock) : IDisposable
         {
            ///<summary>Maximum interval between clock checks to account for adjustments to the machine clock.</summary>
            static readonly TimeSpan MaxClockCheckInterval = TimeSpan.FromMinutes(1);

            readonly InboxClock _clock = clock;
            readonly PriorityQueue<HandlerExecutionTask, DateTime> _waiting = new();
            InboxClock.Alarm? _alarm;

            ///<summary>From now on, <paramref name="wakeForDueWork"/> is called when the earliest work waiting comes due.</summary>
            internal void Start(Action wakeForDueWork)
            {
               _alarm = _clock.CreateAlarm(wakeForDueWork);
               ScheduleNextWakeup();
            }

            internal bool TryPostpone(HandlerExecutionTask work)
            {
               if(work.EarliestHandlingTimeUtc is not {} earliest || earliest <= _clock.UtcNow) return false;

               _waiting.Enqueue(work, earliest);
               if(_waiting.Peek() == work) ScheduleNextWakeup();
               return true;
            }

            internal void ReleaseDueWork(Action<HandlerExecutionTask> enqueueReady)
            {
               while(_waiting.TryPeek(out _, out var earliest) && _clock.HasReached(earliest))
                  enqueueReady(_waiting.Dequeue());
               ScheduleNextWakeup();
            }

            ///<summary>Schedules the earliest pending work or cancels the alarm if the queue is empty.</summary>
            void ScheduleNextWakeup()
            {
               if(_alarm == null) return;
               //bug: A fake clock advanced between the reading of UtcNow and the setting of the timer makes the alarm ring late, up to
               //   MaxClockCheckInterval, and a fake clock doesn't go on by itself: the due tessage never comes. Read the clock again once
               //   the timer is set, and set it anew if the clock has moved. TommandHandlingAttemptLifetime.StartInvocation and
               //   RemoteCallTimer.CheckDeadline read a clock and then set a timer in the same way, so InboxClock.Alarm may be the place.
               if(_waiting.TryPeek(out _, out var earliest)) _alarm.Schedule(earliest - _clock.UtcNow, MaxClockCheckInterval);
               else _alarm.Cancel();
            }

            public void Dispose() => _alarm?.Dispose();
         }
      }
   }
}
