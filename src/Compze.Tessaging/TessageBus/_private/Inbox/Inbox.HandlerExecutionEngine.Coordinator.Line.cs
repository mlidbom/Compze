using Compze.Contracts;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>The inbox's line: the tessages waiting to be handled, in the order they took their places in it, and the rule for<br/>
         /// which of them may be dispatched next. A tessage that keeps its place in the handling order waits for every tessage it must<br/>
         /// stay in order with that executes or is ahead of it in the line (<see cref="PlaceInTheHandlingOrder.MustStayInOrderWith"/>).<br/>
         /// One that keeps no place waits for nothing.</summary>
         ///<remarks>Each waiting tessage is in a queue for its place, so the next one is found among the queues' heads rather than by<br/>
         /// walking the line. The tessages the endpoint sends itself wait apart until they are ready: while their sender hasn't<br/>
         /// committed, and while an own tessage ahead of them that they must stay in order with waits apart, since the endpoint's stream<br/>
         /// to itself is handled in the order its senders committed. Other streams don't wait for them.</remarks>
         sealed class Line
         {
            ///<summary>How many places in the line have been taken: the next one taken is this one.</summary>
            long _placesTaken;

            readonly Dictionary<HandlerExecutionTask, Waiting> _waiting = [];
            readonly SortedSet<Waiting> _keepingNoPlace = new(Waiting.InTheOrderOfTheirPlaces);
            readonly SortedSet<Waiting> _inTheEndpointsOrder = new(Waiting.InTheOrderOfTheirPlaces);

            ///<summary>The tessages the endpoint sent itself that are not ready yet, in the order of their places.</summary>
            readonly List<Waiting> _ownTessagesWaitingApart = [];

            readonly PlacesInTheHandlingOrder _placesOfTheExecutingTessages = new();

            internal int Count => _waiting.Count;

            internal bool Holds(TessageId tessageId) => _waiting.Keys.Any(it => it.TessageId == tessageId);

            ///<summary>Takes <paramref name="tessage"/> into the line, at its end, ready to be dispatched in its turn.</summary>
            internal void TakeAPlace(HandlerExecutionTask tessage) => Ready(Enter(tessage, awaitsItsSendersCommit: false));

            ///<summary>Takes <paramref name="tessage"/>, which the endpoint sent itself, into the line, at its end, apart until its sender<br/>
            /// commits (<see cref="ItsSenderCommitted"/>), or it leaves the line (<see cref="Leave"/>) as its sender doesn't.</summary>
            internal void TakeAPlaceAwaitingItsSendersCommit(HandlerExecutionTask tessage) => _ownTessagesWaitingApart.Add(Enter(tessage, awaitsItsSendersCommit: true));

            ///<summary>The sender of <paramref name="tessage"/>, which the endpoint sent itself, committed: it is ready once no own tessage<br/>
            /// ahead of it that it must stay in order with waits apart.</summary>
            internal void ItsSenderCommitted(HandlerExecutionTask tessage)
            {
               _waiting[tessage].ItsSenderCommitted();
               ReadyTheOwnTessagesWhoseTurnHasCome();
            }

            ///<summary>Takes <paramref name="tessage"/> out of the line, undispatched: its sender didn't commit, or it waits for its time.</summary>
            internal void Leave(HandlerExecutionTask tessage) => TakeOut(tessage);

            ///<summary>The first tessage in the line that may be dispatched now: one that <paramref name="mayBeTriedNow"/>, and that no<br/>
            /// tessage it must stay in order with holds up, executing or ahead of it in the line.</summary>
            internal HandlerExecutionTask? FirstDispatchable(Func<HandlerExecutionTask, bool> mayBeTriedNow)
            {
               var keepingNoPlace = _keepingNoPlace.FirstOrDefault(it => mayBeTriedNow(it.Tessage));
               var keepingItsPlace = _inTheEndpointsOrder.Min is {} head && ItsTurnHasCome(head) && mayBeTriedNow(head.Tessage) ? head : null;
               return TheFirstInTheLine(keepingNoPlace, keepingItsPlace)?.Tessage;

               static Waiting? TheFirstInTheLine(Waiting? one, Waiting? other) =>
                  one == null ? other : other == null || one.PlaceInTheLine < other.PlaceInTheLine ? one : other;
            }

            ///<summary>Whether no waiting tessage can be dispatched until an executing one is done: none that <paramref name="hasRoom"/> is<br/>
            /// ready to be, nor waits apart without being held up by an executing tessage. One that waits for its sender's commit counts<br/>
            /// as one that can be dispatched: its sender's end makes it ready, or takes it out of the line.</summary>
            internal bool NothingCanBeDispatchedUntilAnExecutingTessageIsDone(Func<HandlerExecutionTask, bool> hasRoom) =>
               FirstDispatchable(hasRoom) == null
            && _ownTessagesWaitingApart.All(it => !hasRoom(it.Tessage) || _placesOfTheExecutingTessages.HoldUp(it.Tessage.Place));

            ///<summary><paramref name="dispatchable"/>, which <see cref="FirstDispatchable"/> answered, leaves the line, and executes.</summary>
            internal void Dispatching(HandlerExecutionTask dispatchable)
            {
               State.Assert(!_placesOfTheExecutingTessages.HoldUp(dispatchable.Place), $"Tessage {dispatchable.TessageId} was dispatched while a tessage it must stay in order with executed.");
               TakeOut(dispatchable);
               _placesOfTheExecutingTessages.Include(dispatchable.Place);
            }

            ///<summary><paramref name="executing"/>, which was dispatched, executes no longer.</summary>
            internal void StoppedExecuting(HandlerExecutionTask executing) => _placesOfTheExecutingTessages.TakeOut(executing.Place);

            Waiting Enter(HandlerExecutionTask tessage, bool awaitsItsSendersCommit)
            {
               var waiting = new Waiting(tessage, _placesTaken++, awaitsItsSendersCommit);
               _waiting.Add(tessage, waiting);
               return waiting;
            }

            void TakeOut(HandlerExecutionTask tessage)
            {
               State.Assert(_waiting.Remove(tessage, out var waiting), $"Tessage {tessage.TessageId} left a line that didn't hold it.");
               if(_keepingNoPlace.Remove(waiting) || _inTheEndpointsOrder.Remove(waiting)) return;

               State.Assert(_ownTessagesWaitingApart.Remove(waiting));
               ReadyTheOwnTessagesWhoseTurnHasCome();
            }

            void Ready(Waiting waiting) => State.Assert((waiting.Tessage.Place.KeepsAPlace ? _inTheEndpointsOrder : _keepingNoPlace).Add(waiting));

            bool ItsTurnHasCome(Waiting keepingItsPlace) => !_placesOfTheExecutingTessages.HoldUp(keepingItsPlace.Tessage.Place);

            ///<summary>Readies, in the order of their places, each own tessage waiting apart whose sender has committed, and which no own<br/>
            /// tessage still waiting apart ahead of it must stay in order with.</summary>
            void ReadyTheOwnTessagesWhoseTurnHasCome()
            {
               var placesStillApartAhead = new PlacesInTheHandlingOrder();
               foreach(var waiting in _ownTessagesWaitingApart.ToList())
               {
                  if(!waiting.AwaitsItsSendersCommit && !placesStillApartAhead.HoldUp(waiting.Tessage.Place))
                  {
                     _ownTessagesWaitingApart.Remove(waiting);
                     Ready(waiting);
                  }
                  else placesStillApartAhead.Include(waiting.Tessage.Place);
               }
            }

            ///<summary>A tessage waiting in the line, with its place in it: how many tessages took their places in the line before it.</summary>
            sealed class Waiting(HandlerExecutionTask tessage, long placeInTheLine, bool awaitsItsSendersCommit)
            {
               internal static readonly IComparer<Waiting> InTheOrderOfTheirPlaces = Comparer<Waiting>.Create((left, right) => left.PlaceInTheLine.CompareTo(right.PlaceInTheLine));

               internal HandlerExecutionTask Tessage { get; } = tessage;
               internal long PlaceInTheLine { get; } = placeInTheLine;

               ///<summary>True while the sender of this tessage, which the endpoint sent itself, hasn't committed.</summary>
               internal bool AwaitsItsSendersCommit { get; private set; } = awaitsItsSendersCommit;

               internal void ItsSenderCommitted()
               {
                  State.Assert(AwaitsItsSendersCommit);
                  AwaitsItsSendersCommit = false;
               }
            }
         }
      }
   }
}
