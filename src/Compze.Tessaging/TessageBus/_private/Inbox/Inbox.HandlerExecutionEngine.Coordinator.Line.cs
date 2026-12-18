using Compze.Contracts;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>The inbox's line: the tessages waiting to be handled, in the order they took their places in it, and the rule for<br/>
         /// which of them may be dispatched next. A tessage that keeps its place in the handling order waits for every tessage it must<br/>
         /// stay in order with (<see cref="PlaceInTheHandlingOrder.MustStayInOrderWith"/>) that is ahead of it in the line, or holds its<br/>
         /// place out of the line: that executes, or was left unhandled as the endpoint stopped. One that keeps no place waits for nothing.</summary>
         ///<remarks>Each waiting tessage is in a queue for its place: one for the tessages that keep no place, one for the endpoint's<br/>
         /// order, and one for each ordering partition. So the next one is found among the queues' heads rather than by walking the<br/>
         /// line. The tessages the endpoint sends itself wait apart until they are ready: while their sender hasn't<br/>
         /// committed, and while an own tessage ahead of them that they must stay in order with waits apart, since the endpoint's stream<br/>
         /// to itself is handled in the order its senders committed. Other streams don't wait for them.</remarks>
         sealed class Line
         {
            ///<summary>How many places in the line have been taken: the next one taken is this one.</summary>
            long _placesTaken;

            readonly Dictionary<HandlerExecutionTask, Waiting> _waiting = [];
            readonly SortedSet<Waiting> _keepingNoPlace = new(Waiting.InTheOrderOfTheirPlaces);
            readonly SortedSet<Waiting> _inTheEndpointsOrder = new(Waiting.InTheOrderOfTheirPlaces);
            readonly Dictionary<OrderingPartitionId, SortedSet<Waiting>> _inOrderingPartitions = [];

            ///<summary>The first waiting tessage of each ordering partition: in the order of their places, so the first tells whether any<br/>
            /// tessage of an ordering partition is ahead of the endpoint's order.</summary>
            readonly SortedSet<Waiting> _headsOfTheOrderingPartitions = new(Waiting.InTheOrderOfTheirPlaces);

            ///<summary>The heads of the ordering partitions none of whose tessages holds its place out of the line: the candidates of the<br/>
            /// ordering partitions to be dispatched next.</summary>
            readonly HeadsOfTheOrderingPartitionsAtRest _headsOfTheOrderingPartitionsAtRest = new();

            ///<summary>The ordering partitions one of whose tessages holds its place out of the line.</summary>
            readonly HashSet<OrderingPartitionId> _orderingPartitionsHeld = [];

            ///<summary>The tessages the endpoint sent itself that are not ready yet, in the order of their places.</summary>
            readonly List<Waiting> _ownTessagesWaitingApart = [];

            ///<summary>The places held out of the line: by the executing tessages, and by those left unhandled as the endpoint stopped.</summary>
            readonly PlacesInTheHandlingOrder _placesHeld = new();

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

            ///<summary>The first tessage in the line that may be dispatched now: the first that <paramref name="mayBeTriedNow"/> which,<br/>
            /// if it keeps its place, no tessage it must stay in order with holds up, ahead of it in the line or holding its place out of it.</summary>
            ///<remarks><paramref name="mayBeTriedNow"/> answers the same for all the tessages of a kind of tries: the transactional, or those<br/>
            /// of one non-transactional registration (<see cref="TriesOfAKind"/>).</remarks>
            internal HandlerExecutionTask? FirstDispatchable(Func<HandlerExecutionTask, bool> mayBeTriedNow)
            {
               var first = _keepingNoPlace.FirstOrDefault(it => mayBeTriedNow(it.Tessage));
               return TheFirstInTheLine(first, TheFirstWhoseTurnHasComeOfThoseKeepingTheirPlace(mayBeTriedNow))?.Tessage;

               static Waiting? TheFirstInTheLine(Waiting? one, Waiting? other) =>
                  one == null ? other : other == null || one.PlaceInTheLine < other.PlaceInTheLine ? one : other;
            }

            ///<summary>Whether no waiting tessage can be dispatched until an executing one is done: none that <paramref name="hasRoom"/> is<br/>
            /// ready to be, nor waits apart without being held up by a tessage holding its place. One that waits for its sender's commit<br/>
            /// counts as one that can be dispatched: its sender's end makes it ready, or takes it out of the line.</summary>
            internal bool NothingCanBeDispatchedUntilAnExecutingTessageIsDone(Func<HandlerExecutionTask, bool> hasRoom) =>
               FirstDispatchable(hasRoom) == null
            && _ownTessagesWaitingApart.All(it => !hasRoom(it.Tessage) || _placesHeld.HoldUp(it.Tessage.Place));

            ///<summary><paramref name="dispatchable"/>, which <see cref="FirstDispatchable"/> answered, leaves the line, and executes, holding<br/>
            /// its place.</summary>
            internal void Dispatching(HandlerExecutionTask dispatchable)
            {
               State.Assert(!_placesHeld.HoldUp(dispatchable.Place), $"Tessage {dispatchable.TessageId} was dispatched while a tessage it must stay in order with held its place.");
               TakeOut(dispatchable);
               _placesHeld.Include(dispatchable.Place);
               if(dispatchable.Place.OrderingPartition is {} partition) ChangingTheOrderingPartition(partition, () => State.Assert(_orderingPartitionsHeld.Add(partition)));
            }

            ///<summary><paramref name="executing"/>, which was dispatched, executes no longer, and gives back its place.</summary>
            internal void StoppedExecuting(HandlerExecutionTask executing)
            {
               _placesHeld.TakeOut(executing.Place);
               if(executing.Place.OrderingPartition is {} partition) ChangingTheOrderingPartition(partition, () => State.Assert(_orderingPartitionsHeld.Remove(partition)));
            }

            ///<summary><paramref name="executing"/>, which was dispatched, executes no longer, and was left unhandled as the endpoint<br/>
            /// stopped: it holds its place for as long as the line is, so that the tessages it must stay in order with wait for it. The<br/>
            /// endpoint's next start handles them after it. A non-transactional try is cancelled as the stop begins, while the inbox<br/>
            /// still dispatches the tessages it can handle before stopping.</summary>
            internal void LeftUnhandledAtStop(HandlerExecutionTask executing) =>
               State.Assert(!executing.Place.KeepsAPlace || _placesHeld.HoldUp(executing.Place), $"Tessage {executing.TessageId}, left unhandled at the stop, didn't hold its place.");

            Waiting Enter(HandlerExecutionTask tessage, bool awaitsItsSendersCommit)
            {
               var waiting = new Waiting(tessage, _placesTaken++, awaitsItsSendersCommit);
               _waiting.Add(tessage, waiting);
               return waiting;
            }

            void TakeOut(HandlerExecutionTask tessage)
            {
               State.Assert(_waiting.Remove(tessage, out var waiting), $"Tessage {tessage.TessageId} left a line that didn't hold it.");
               if(_ownTessagesWaitingApart.Remove(waiting))
               {
                  ReadyTheOwnTessagesWhoseTurnHasCome();
                  return;
               }

               var place = waiting.Tessage.Place;
               if(place.OrderingPartition is {} partition) ChangingTheOrderingPartition(partition, () => State.Assert(_inOrderingPartitions[partition].Remove(waiting)));
               else State.Assert((place.KeepsAPlace ? _inTheEndpointsOrder : _keepingNoPlace).Remove(waiting));
            }

            void Ready(Waiting waiting)
            {
               var place = waiting.Tessage.Place;
               if(place.OrderingPartition is {} partition) ChangingTheOrderingPartition(partition, () => State.Assert(TheWaitingTessagesOf(partition).Add(waiting)));
               else State.Assert((place.KeepsAPlace ? _inTheEndpointsOrder : _keepingNoPlace).Add(waiting));
            }

            SortedSet<Waiting> TheWaitingTessagesOf(OrderingPartitionId partition)
            {
               if(!_inOrderingPartitions.TryGetValue(partition, out var waiting)) _inOrderingPartitions.Add(partition, waiting = new SortedSet<Waiting>(Waiting.InTheOrderOfTheirPlaces));
               return waiting;
            }

            ///<summary>Makes <paramref name="change"/> to <paramref name="partition"/>'s waiting tessages, or to whether any of them holds its<br/>
            /// place out of the line, and keeps its head among the heads of the ordering partitions as the change leaves it.</summary>
            void ChangingTheOrderingPartition(OrderingPartitionId partition, Action change)
            {
               if(_inOrderingPartitions.TryGetValue(partition, out var before) && before.Min is {} headBefore)
               {
                  _headsOfTheOrderingPartitions.Remove(headBefore);
                  _headsOfTheOrderingPartitionsAtRest.Remove(headBefore);
               }

               change();

               if(!_inOrderingPartitions.TryGetValue(partition, out var after)) return;
               if(after.Min is not {} headAfter)
               {
                  _inOrderingPartitions.Remove(partition);
                  return;
               }

               _headsOfTheOrderingPartitions.Add(headAfter);
               if(!_orderingPartitionsHeld.Contains(partition)) _headsOfTheOrderingPartitionsAtRest.Add(headAfter);
            }

            ///<summary>Of the tessages that keep their place, the first that <paramref name="mayBeTriedNow"/> and that no tessage it must stay<br/>
            /// in order with holds up: the head of the endpoint's order once nothing that keeps a place is held out of the line and no tessage<br/>
            /// of an ordering partition is ahead of it, or else the first head of an ordering partition at rest that may be tried now, once<br/>
            /// nothing of the endpoint's order is held out of the line or ahead of it.</summary>
            Waiting? TheFirstWhoseTurnHasComeOfThoseKeepingTheirPlace(Func<HandlerExecutionTask, bool> mayBeTriedNow)
            {
               var headOfTheEndpointsOrder = _inTheEndpointsOrder.Min;
               if(headOfTheEndpointsOrder != null && ItsTurnHasCome(headOfTheEndpointsOrder) && !IsAhead(_headsOfTheOrderingPartitions.Min, headOfTheEndpointsOrder))
                  return mayBeTriedNow(headOfTheEndpointsOrder.Tessage) ? headOfTheEndpointsOrder : null;

               return _headsOfTheOrderingPartitionsAtRest.TheFirstThat(mayBeTriedNow) is {} headOfAPartition && ItsTurnHasCome(headOfAPartition) && !IsAhead(headOfTheEndpointsOrder, headOfAPartition)
                         ? headOfAPartition
                         : null;

               static bool IsAhead(Waiting? one, Waiting of) => one != null && one.PlaceInTheLine < of.PlaceInTheLine;
            }

            bool ItsTurnHasCome(Waiting keepingItsPlace) => !_placesHeld.HoldUp(keepingItsPlace.Tessage.Place);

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

            ///<summary>The heads of the ordering partitions at rest, grouped by the kind of tries they are tried as, each group in the<br/>
            /// order of their places. Whether a tessage may be tried now is the same for all of a group, so the first that may be is among<br/>
            /// the groups' firsts, however many partitions wait for room.</summary>
            sealed class HeadsOfTheOrderingPartitionsAtRest
            {
               readonly SortedSet<Waiting> _triedTransactionally = new(Waiting.InTheOrderOfTheirPlaces);
               readonly Dictionary<NonTransactionalTommandRegistration, SortedSet<Waiting>> _triedByEachNonTransactionalRegistration = [];

               internal void Add(Waiting head) => State.Assert(TheGroupOf(head).Add(head));

               ///<summary>Takes out <paramref name="head"/>, if it is among them.</summary>
               internal void Remove(Waiting head) => TheGroupOf(head).Remove(head);

               ///<summary>The first of them, in the order of their places, that <paramref name="mayBeTriedNow"/>.</summary>
               internal Waiting? TheFirstThat(Func<HandlerExecutionTask, bool> mayBeTriedNow)
               {
                  var first = TheFirstOf(_triedTransactionally);
                  foreach(var group in _triedByEachNonTransactionalRegistration.Values)
                     if(TheFirstOf(group) is {} head && (first == null || head.PlaceInTheLine < first.PlaceInTheLine)) first = head;
                  return first;

                  Waiting? TheFirstOf(SortedSet<Waiting> group) => group.Min is {} head && mayBeTriedNow(head.Tessage) ? head : null;
               }

               SortedSet<Waiting> TheGroupOf(Waiting head)
               {
                  if(head.Tessage.NonTransactionalHandler is not {} registration) return _triedTransactionally;
                  if(!_triedByEachNonTransactionalRegistration.TryGetValue(registration, out var group))
                     _triedByEachNonTransactionalRegistration.Add(registration, group = new SortedSet<Waiting>(Waiting.InTheOrderOfTheirPlaces));
                  return group;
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
