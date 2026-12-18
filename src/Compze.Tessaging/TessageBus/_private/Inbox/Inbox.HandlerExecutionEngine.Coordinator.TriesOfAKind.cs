using Compze.Contracts;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>The tries of one kind that the inbox runs at once, up to a most: its transactional tries, or the tries of one<br/>
         /// non-transactional registration. A tessage waiting to be tried again is none of them. Once it has waited long enough, it is<br/>
         /// due to be tried again, and goes before the tessages in the line to the room there is.</summary>
         sealed class TriesOfAKind(int mostRunningAtOnce)
         {
            readonly int _mostRunningAtOnce = mostRunningAtOnce;
            int _running;
            int _dueToBeTriedAgain;
            bool _stopped;

            internal bool NoneRun => _running == 0;

            ///<summary>Whether another try may begin: while fewer than the most run, until no more may begin (<see cref="Stop"/>).</summary>
            internal bool HaveRoom => !_stopped && _running < _mostRunningAtOnce;

            ///<summary>Whether a tessage waiting in the line may begin a try: there is room, and no tessage due to be tried again waits<br/>
            /// for it.</summary>
            internal bool HaveRoomForATessageFromTheLine => HaveRoom && _dueToBeTriedAgain == 0;

            ///<summary>From now on, no try of this kind begins.</summary>
            internal void Stop() => _stopped = true;

            internal void OneBegan() => _running++;

            internal void OneEnded()
            {
               State.Assert(_running > 0, () => "A try ended where none ran.");
               _running--;
            }

            internal void ATessageBecameDueToBeTriedAgain() => _dueToBeTriedAgain++;

            ///<summary>A tessage due to be tried again begins its next try, in the room it waited for.</summary>
            internal void ATessageDueToBeTriedAgainBegan()
            {
               ATessageDueToBeTriedAgainStoppedWaiting();
               OneBegan();
            }

            internal void ATessageDueToBeTriedAgainStoppedWaiting()
            {
               State.Assert(_dueToBeTriedAgain > 0, () => "A tessage due to be tried again stopped waiting where none waited.");
               _dueToBeTriedAgain--;
            }
         }
      }
   }
}
