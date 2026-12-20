namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>Determines which tessages must be handled in order. An unordered tessage can run independently.<br/>
/// An endpoint-wide tessage requires ordering with every ordered tessage. Two partitioned tessages<br/>
/// require ordering with each other only if they share a partition.</summary>
sealed class HandlingOrderScope
{
   internal static readonly HandlingOrderScope Unordered = new(isOrdered: false, orderingPartition: null);
   internal static readonly HandlingOrderScope EndpointWide = new(isOrdered: true, orderingPartition: null);

   internal static HandlingOrderScope ForPartition(OrderingPartitionId partition) => new(isOrdered: true, partition);

   HandlingOrderScope(bool isOrdered, OrderingPartitionId? orderingPartition)
   {
      IsOrdered = isOrdered;
      OrderingPartition = orderingPartition;
   }

   internal bool IsOrdered { get; }

   ///<summary>Null for both unordered and endpoint-wide handling.</summary>
   internal OrderingPartitionId? OrderingPartition { get; }

   internal bool IsEndpointWide => IsOrdered && OrderingPartition == null;

   internal bool RequiresOrderingWith(HandlingOrderScope other) =>
      IsOrdered && other.IsOrdered && (IsEndpointWide || other.IsEndpointWide || OrderingPartition.Equals(other.OrderingPartition));
}
