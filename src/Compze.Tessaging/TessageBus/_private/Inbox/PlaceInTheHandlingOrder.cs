namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The place a tessage has in the order an exactly-once endpoint's inbox handles tessages in: none, for one whose handlers<br/>
/// gave it up (<see cref="HandlingOrder.None"/>); or its place in one ordering partition, among the tessages of that partition;<br/>
/// or its place in the endpoint's order, among every tessage that keeps a place.</summary>
///<remarks>Two tessages must stay in order with each other when each keeps a place and they are in the same ordering partition,<br/>
/// or either is in the endpoint's order (<see cref="MustStayInOrderWith"/>). The inbox handles such tessages one at a time, in<br/>
/// the order it admitted them, and all others at the same time.</remarks>
sealed class PlaceInTheHandlingOrder
{
   //wip: A prototype, for the design study src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md: not for main without Magnus's go on the design.
   internal static readonly PlaceInTheHandlingOrder None = new(keepsAPlace: false, orderingPartition: null, failureToFindItsOrderingPartition: null);
   internal static readonly PlaceInTheHandlingOrder InTheEndpointsOrder = new(keepsAPlace: true, orderingPartition: null, failureToFindItsOrderingPartition: null);

   internal static PlaceInTheHandlingOrder InTheOrderingPartition(OrderingPartitionId partition) => new(keepsAPlace: true, partition, failureToFindItsOrderingPartition: null);

   internal static PlaceInTheHandlingOrder InTheEndpointsOrderHavingFailedToFindItsOrderingPartition(Exception failure) => new(keepsAPlace: true, orderingPartition: null, failure);

   PlaceInTheHandlingOrder(bool keepsAPlace, OrderingPartitionId? orderingPartition, Exception? failureToFindItsOrderingPartition)
   {
      KeepsAPlace = keepsAPlace;
      OrderingPartition = orderingPartition;
      FailureToFindItsOrderingPartition = failureToFindItsOrderingPartition;
   }

   internal bool KeepsAPlace { get; }

   ///<summary>The ordering partition the tessage keeps its place in: null for one that keeps none, and for one that keeps its place<br/>
   /// in the endpoint's order.</summary>
   internal OrderingPartitionId? OrderingPartition { get; }

   internal bool IsInTheEndpointsOrder => KeepsAPlace && OrderingPartition == null;

   ///<summary>What kept the endpoint's ordering partitioner from naming the tessage's ordering partition: its body couldn't be read,<br/>
   /// or the partitioner threw. Such a tessage keeps its place in the endpoint's order, and each try of its handling fails with<br/>
   /// this, as with what a handler throws, until the tessage is marked failed.</summary>
   internal Exception? FailureToFindItsOrderingPartition { get; }

   internal bool MustStayInOrderWith(PlaceInTheHandlingOrder other) =>
      KeepsAPlace && other.KeepsAPlace && (IsInTheEndpointsOrder || other.IsInTheEndpointsOrder || OrderingPartition.Equals(other.OrderingPartition));
}
