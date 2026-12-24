using Compze.Internals.Contracts;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Selects the earliest dispatchable tessage in the ready queue. Unordered tessages have no ordering dependencies.<br/>
         /// Endpoint-wide ordering serializes a tessage with all other ordered tessages. Partitioned tessages also wait for<br/>
         /// earlier tessages in their own partition. See <see cref="HandlingOrderScope.RequiresOrderingWith"/>.<br/>
         /// Each partition contributes its head. Ordered executions block conflicting entries, even if shutdown<br/>
         /// leaves them unhandled. Self-sent tessages wait separately for commit and for earlier conflicting self-sends.<br/>
         /// Other streams can proceed. Offline partitions hold their tessages until <see cref="BringOnline"/> requeues them.</summary>
         sealed class ReadyQueue
         {
            ///<param name="onHeldOffline">Called when a tessage moves to an offline partition.</param>
            /// <param name="onRequeued">Called when the partition comes online and the tessage reenters the ready queue.</param>
            internal ReadyQueue(Action<HandlerExecutionTask> onHeldOffline, Action<HandlerExecutionTask> onRequeued)
            {
               _onHeldOffline = onHeldOffline;
               _onRequeued = onRequeued;
            }

            readonly Action<HandlerExecutionTask> _onHeldOffline;
            readonly Action<HandlerExecutionTask> _onRequeued;

            ///<summary>Position to assign to the next entry.</summary>
            long _nextPosition;

            readonly Dictionary<HandlerExecutionTask, QueueEntry> _waiting = [];
            readonly SortedSet<QueueEntry> _unordered = new(QueueEntry.ByPosition);
            readonly SortedSet<QueueEntry> _endpointWide = new(QueueEntry.ByPosition);
            readonly Dictionary<OrderingPartitionId, SortedSet<QueueEntry>> _partitionQueues = [];

            ///<summary>The earliest queued entry in each partition, sorted by position for comparison with the endpoint-wide head.</summary>
            readonly SortedSet<QueueEntry> _partitionHeads = new(QueueEntry.ByPosition);

            ///<summary>Heads of partitions with no execution blocking the next tessage in that partition.</summary>
            readonly UnblockedPartitionHeads _unblockedPartitionHeads = new();

            ///<summary>Partitions with a dispatched tessage that still blocks subsequent handling.</summary>
            readonly HashSet<OrderingPartitionId> _blockedPartitions = [];

            ///<summary>Self-sent tessages awaiting sender commit or an earlier conflicting self-send, in queue order.</summary>
            readonly List<QueueEntry> _pendingSelfSends = [];

            ///<summary>Ordering dependencies of dispatched tessages, including those left unhandled at shutdown.</summary>
            readonly HandlingOrderBlockers _handlingOrderBlockers = new();

            ///<summary>Offline partitions and the tessages held for each.</summary>
            readonly Dictionary<OrderingPartitionId, OfflinePartitionQueue> _offlineOrderingPartitions = [];

            internal int Count => _waiting.Count;

            ///<summary>Whether <paramref name="tessageId"/> is queued or held offline.</summary>
            internal bool Contains(TessageId tessageId) => _waiting.Keys.Any(it => it.TessageId == tessageId) || _offlineOrderingPartitions.Values.Any(it => it.Contains(tessageId));

            internal bool IsPartitionOffline(HandlerExecutionTask tessage) =>
               tessage.OrderScope.OrderingPartition is {} partition && _offlineOrderingPartitions.ContainsKey(partition);

            ///<summary>Suspends dispatch for <paramref name="partition"/> and moves its queued tessages to the offline queue in order.<br/>
            /// Repeated calls have no effect until <see cref="BringOnline"/>.</summary>
            internal void TakeOffline(OrderingPartitionId partition)
            {
               if(!_offlineOrderingPartitions.TryAdd(partition, new OfflinePartitionQueue())) return;
               if(!_partitionQueues.TryGetValue(partition, out var waiting)) return;

               var queuedEntries = waiting.ToList();
               UpdatePartition(partition, waiting.Clear);
               queuedEntries.ForEach(HoldOffline);
            }

            ///<summary>Appends held tessages to the ready queue in order. Has no effect if <paramref name="partition"/> is online.</summary>
            internal void BringOnline(OrderingPartitionId partition)
            {
               if(!_offlineOrderingPartitions.Remove(partition, out var offlineQueue)) return;

               foreach(var tessage in offlineQueue.TessagesInOrder)
               {
                  Enqueue(tessage);
                  _onRequeued(tessage);
               }
            }

            ///<summary>Holds <paramref name="executing"/> ahead of later admissions after its partition goes offline during<br/>
            /// an unsuccessful handling attempt or retry delay. Releases its ordering dependencies.</summary>
            internal void HoldInterruptedTessageOffline(HandlerExecutionTask executing)
            {
               EndExecution(executing);
               _offlineOrderingPartitions[executing.OrderScope.OrderingPartition!.Value].SetInterruptedTessage(executing);
               _onHeldOffline(executing);
            }

            ///<summary>Appends <paramref name="tessage"/> for dispatch, subject to ordering and capacity.</summary>
            internal void Enqueue(HandlerExecutionTask tessage) => MarkReady(AddEntry(tessage, isPendingSenderCommit: false));

            ///<summary>Reserves a position for a self-sent tessage pending <see cref="OnSenderCommitted"/> or <see cref="Withdraw"/>.</summary>
            internal void EnqueuePendingSenderCommit(HandlerExecutionTask tessage) => _pendingSelfSends.Add(AddEntry(tessage, isPendingSenderCommit: true));

            ///<summary>Releases committed self-sends in order, subject to earlier pending self-sends.</summary>
            internal void OnSenderCommitted(HandlerExecutionTask tessage)
            {
               _waiting[tessage].OnSenderCommitted();
               ReleaseUnblockedSelfSends();
            }

            ///<summary>Removes <paramref name="tessage"/> without dispatch after rollback or postponement.</summary>
            internal void Withdraw(HandlerExecutionTask tessage) => RemoveEntry(tessage);

            ///<summary>Finds the earliest entry that has capacity and satisfies its ordering dependencies.<br/>
            /// <paramref name="canStartHandling"/> is constant across transactional entries and within each nontransactional registration.</summary>
            internal HandlerExecutionTask? FindFirstDispatchable(Func<HandlerExecutionTask, bool> canStartHandling)
            {
               var first = _unordered.FirstOrDefault(it => canStartHandling(it.Tessage));
               return FindEarlierEntry(first, FindFirstDispatchableOrderedEntry(canStartHandling))?.Tessage;

               static QueueEntry? FindEarlierEntry(QueueEntry? one, QueueEntry? other) =>
                  one == null ? other : other == null || one.Position < other.Position ? one : other;
            }

            ///<summary>Whether dispatch requires an existing execution to make progress. A pending self-send with capacity<br/>
            /// and no ordering blocker can still become dispatchable when its sender commits.</summary>
            internal bool IsDispatchBlockedUntilExecutionEnds(Func<HandlerExecutionTask, bool> hasCapacity) =>
               FindFirstDispatchable(hasCapacity) == null
            && _pendingSelfSends.All(it => !hasCapacity(it.Tessage) || _handlingOrderBlockers.Blocks(it.Tessage.OrderScope));

            ///<summary>Removes <paramref name="dispatchable"/> from the queue and registers its ordering dependencies.</summary>
            internal void StartExecution(HandlerExecutionTask dispatchable)
            {
               State.Assert(!_handlingOrderBlockers.Blocks(dispatchable.OrderScope), $"Tessage {dispatchable.TessageId} was dispatched while an earlier ordered tessage blocked it.");
               RemoveEntry(dispatchable);
               _handlingOrderBlockers.Add(dispatchable.OrderScope);
               if(dispatchable.OrderScope.OrderingPartition is {} partition) UpdatePartition(partition, () => State.Assert(_blockedPartitions.Add(partition)));
            }

            ///<summary>Releases the ordering dependencies of <paramref name="executing"/>.</summary>
            internal void EndExecution(HandlerExecutionTask executing)
            {
               _handlingOrderBlockers.Remove(executing.OrderScope);
               if(executing.OrderScope.OrderingPartition is {} partition) UpdatePartition(partition, () => State.Assert(_blockedPartitions.Remove(partition)));
            }

            ///<summary>Checks that an ordered tessage left unhandled during shutdown still blocks conflicting tessages.<br/>
            /// This preserves handling order when recovery resumes after restart.</summary>
            internal void AssertBlockedOnStop(HandlerExecutionTask executing) =>
               State.Assert(!executing.OrderScope.IsOrdered || _handlingOrderBlockers.Blocks(executing.OrderScope), $"Tessage {executing.TessageId}, left unhandled at shutdown, no longer blocks later ordered tessages.");

            QueueEntry AddEntry(HandlerExecutionTask tessage, bool isPendingSenderCommit)
            {
               var waiting = new QueueEntry(tessage, _nextPosition++, isPendingSenderCommit);
               _waiting.Add(tessage, waiting);
               return waiting;
            }

            void RemoveEntry(HandlerExecutionTask tessage)
            {
               State.Assert(_waiting.Remove(tessage, out var waiting), $"Tessage {tessage.TessageId} was removed from a ready queue that did not contain it.");
               if(_pendingSelfSends.Remove(waiting))
               {
                  ReleaseUnblockedSelfSends();
                  return;
               }

               var scope = waiting.Tessage.OrderScope;
               if(scope.OrderingPartition is {} partition) UpdatePartition(partition, () => State.Assert(_partitionQueues[partition].Remove(waiting)));
               else State.Assert((scope.IsOrdered ? _endpointWide : _unordered).Remove(waiting));
            }

            void MarkReady(QueueEntry waiting)
            {
               var scope = waiting.Tessage.OrderScope;
               if(IsPartitionOffline(waiting.Tessage)) HoldOffline(waiting);
               else if(scope.OrderingPartition is {} partition) UpdatePartition(partition, () => State.Assert(GetOrCreatePartitionQueue(partition).Add(waiting)));
               else State.Assert((scope.IsOrdered ? _endpointWide : _unordered).Add(waiting));
            }

            ///<summary>Moves <paramref name="waiting"/> from the ready queue into its offline partition in position order.</summary>
            void HoldOffline(QueueEntry waiting)
            {
               State.Assert(_waiting.Remove(waiting.Tessage), $"Tessage {waiting.Tessage.TessageId} cannot move offline because it is missing from the ready queue.");
               _offlineOrderingPartitions[waiting.Tessage.OrderScope.OrderingPartition!.Value].Add(waiting);
               _onHeldOffline(waiting.Tessage);
            }

            SortedSet<QueueEntry> GetOrCreatePartitionQueue(OrderingPartitionId partition)
            {
               if(!_partitionQueues.TryGetValue(partition, out var waiting)) _partitionQueues.Add(partition, waiting = new SortedSet<QueueEntry>(QueueEntry.ByPosition));
               return waiting;
            }

            ///<summary>Updates the partition head indexes around <paramref name="change"/>.</summary>
            void UpdatePartition(OrderingPartitionId partition, Action change)
            {
               if(_partitionQueues.TryGetValue(partition, out var before) && before.Min is {} headBefore)
               {
                  _partitionHeads.Remove(headBefore);
                  _unblockedPartitionHeads.Remove(headBefore);
               }

               change();

               if(!_partitionQueues.TryGetValue(partition, out var after)) return;
               if(after.Min is not {} headAfter)
               {
                  _partitionQueues.Remove(partition);
                  return;
               }

               _partitionHeads.Add(headAfter);
               if(!_blockedPartitions.Contains(partition)) _unblockedPartitionHeads.Add(headAfter);
            }

            ///<summary>Finds the earliest ordered entry with capacity and no ordering blocker. An endpoint-wide entry and<br/>
            /// a partition head cannot overtake each other. Independent partitions can proceed concurrently.</summary>
            QueueEntry? FindFirstDispatchableOrderedEntry(Func<HandlerExecutionTask, bool> canStartHandling)
            {
               var endpointHead = _endpointWide.Min;
               if(endpointHead != null && IsUnblocked(endpointHead) && !IsAhead(_partitionHeads.Min, endpointHead))
                  return canStartHandling(endpointHead.Tessage) ? endpointHead : null;

               return _unblockedPartitionHeads.FindFirstDispatchable(canStartHandling) is {} partitionHead && IsUnblocked(partitionHead) && !IsAhead(endpointHead, partitionHead)
                         ? partitionHead
                         : null;

               static bool IsAhead(QueueEntry? candidate, QueueEntry other) => candidate != null && candidate.Position < other.Position;
            }

            bool IsUnblocked(QueueEntry orderedEntry) => !_handlingOrderBlockers.Blocks(orderedEntry.Tessage.OrderScope);

            ///<summary>Releases committed self-sends in queue order unless an earlier pending self-send blocks them.</summary>
            void ReleaseUnblockedSelfSends()
            {
               var pendingBlockers = new HandlingOrderBlockers();
               foreach(var waiting in _pendingSelfSends.ToList())
               {
                  if(!waiting.IsPendingSenderCommit && !pendingBlockers.Blocks(waiting.Tessage.OrderScope))
                  {
                     _pendingSelfSends.Remove(waiting);
                     MarkReady(waiting);
                  }
                  else pendingBlockers.Add(waiting.Tessage.OrderScope);
               }
            }

            ///<summary>Holds tessages while a partition is offline. An interrupted execution precedes all queued entries<br/>
            /// when the partition comes online.</summary>
            sealed class OfflinePartitionQueue
            {
               HandlerExecutionTask? _interruptedTessage;
               readonly SortedSet<QueueEntry> _queuedEntries = new(QueueEntry.ByPosition);

               internal IReadOnlyList<HandlerExecutionTask> TessagesInOrder =>
                  [.. _interruptedTessage is {} first ? [first] : Array.Empty<HandlerExecutionTask>(), .. _queuedEntries.Select(it => it.Tessage)];

               internal bool Contains(TessageId tessageId) => _interruptedTessage?.TessageId == tessageId || _queuedEntries.Any(it => it.Tessage.TessageId == tessageId);

               internal void Add(QueueEntry waiting) => State.Assert(_queuedEntries.Add(waiting));

               ///<summary>Records the only execution that could have been interrupted when the partition went offline.</summary>
               internal void SetInterruptedTessage(HandlerExecutionTask tessage)
               {
                  State.Assert(_interruptedTessage == null, $"Tessage {tessage.TessageId} cannot be held as the interrupted execution. Tessage {_interruptedTessage?.TessageId} already occupies that position.");
                  _interruptedTessage = tessage;
               }
            }

            ///<summary>Indexes unblocked partition heads by handling attempt capacity. All transactional heads share a limit.<br/>
            /// Each nontransactional registration has its own limit. Only the earliest head in each group needs a capacity check.</summary>
            sealed class UnblockedPartitionHeads
            {
               readonly SortedSet<QueueEntry> _transactional = new(QueueEntry.ByPosition);
               readonly Dictionary<NonTransactionalTommandRegistration, SortedSet<QueueEntry>> _byNonTransactionalRegistration = [];

               internal void Add(QueueEntry head) => State.Assert(GetOrCreateGroup(head).Add(head));

               ///<summary>Removes the head if present.</summary>
               internal void Remove(QueueEntry head) => GetOrCreateGroup(head).Remove(head);

               ///<summary>Finds the earliest head for which <paramref name="canStartHandling"/> returns true.</summary>
               internal QueueEntry? FindFirstDispatchable(Func<HandlerExecutionTask, bool> canStartHandling)
               {
                  var first = FindEligibleHead(_transactional);
                  foreach(var group in _byNonTransactionalRegistration.Values)
                     if(FindEligibleHead(group) is {} head && (first == null || head.Position < first.Position)) first = head;
                  return first;

                  QueueEntry? FindEligibleHead(SortedSet<QueueEntry> group) => group.Min is {} head && canStartHandling(head.Tessage) ? head : null;
               }

               SortedSet<QueueEntry> GetOrCreateGroup(QueueEntry head)
               {
                  if(head.Tessage.NonTransactionalHandler is not {} registration) return _transactional;
                  if(!_byNonTransactionalRegistration.TryGetValue(registration, out var group))
                     _byNonTransactionalRegistration.Add(registration, group = new SortedSet<QueueEntry>(QueueEntry.ByPosition));
                  return group;
               }
            }

            ///<summary>A queued tessage with its position in admission order.</summary>
            sealed class QueueEntry(HandlerExecutionTask tessage, long position, bool isPendingSenderCommit)
            {
               internal static readonly IComparer<QueueEntry> ByPosition = Comparer<QueueEntry>.Create((left, right) => left.Position.CompareTo(right.Position));

               internal HandlerExecutionTask Tessage { get; } = tessage;
               internal long Position { get; } = position;

               ///<summary>True until the sender of this self-sent tessage commits.</summary>
               internal bool IsPendingSenderCommit { get; private set; } = isPendingSenderCommit;

               internal void OnSenderCommitted()
               {
                  State.Assert(IsPendingSenderCommit);
                  IsPendingSenderCommit = false;
               }
            }
         }
      }
   }
}
