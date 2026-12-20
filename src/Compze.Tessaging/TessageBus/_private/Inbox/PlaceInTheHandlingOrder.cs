namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The place a tessage has in the order an exactly-once endpoint's inbox handles tessages in: none, for one whose handlers<br/>
/// gave it up (<see cref="HandlingOrder.Unordered"/>); or its place in one ordering partition, among the tessages of that partition; or<br/>
/// its place in the endpoint's order, among every tessage that keeps a place.</summary>
///<remarks>Two tessages must stay in order with each other when each keeps a place and they are in the same ordering partition,<br/>
/// or either is in the endpoint's order (<see cref="MustStayInOrderWith"/>). The inbox handles such tessages one at a time, in the<br/>
/// order they took their places in its line, and all others at the same time.</remarks>
sealed class PlaceInTheHandlingOrder
{
   internal static readonly PlaceInTheHandlingOrder None = new(keepsAPlace: false, orderingPartition: null);
   internal static readonly PlaceInTheHandlingOrder InTheEndpointsOrder = new(keepsAPlace: true, orderingPartition: null);

   internal static PlaceInTheHandlingOrder InTheOrderingPartition(OrderingPartitionId partition) => new(keepsAPlace: true, partition);

   PlaceInTheHandlingOrder(bool keepsAPlace, OrderingPartitionId? orderingPartition)
   {
      KeepsAPlace = keepsAPlace;
      OrderingPartition = orderingPartition;
   }

   internal bool KeepsAPlace { get; }

   ///<summary>The ordering partition the tessage keeps its place in: null for one that keeps none, and for one that keeps its place<br/>
   /// in the endpoint's order.</summary>
   internal OrderingPartitionId? OrderingPartition { get; }

   internal bool IsInTheEndpointsOrder => KeepsAPlace && OrderingPartition == null;

   internal bool MustStayInOrderWith(PlaceInTheHandlingOrder other) =>
      KeepsAPlace && other.KeepsAPlace && (IsInTheEndpointsOrder || other.IsInTheEndpointsOrder || OrderingPartition.Equals(other.OrderingPartition));
}
