using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>An exactly-once endpoint's ordering partitioner, as its inbox asks it: which ordering partition a tessage that keeps its<br/>
/// place in the handling order keeps it in. See <see cref="ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy"/>.</summary>
sealed class OrderingPartitioner
{
   readonly Func<IExactlyOnceTessage, OrderingPartitionId?>? _orderingPartitionOf;

   ///<param name="orderingPartitionOf">The function the endpoint declared, or null when it declared none.</param>
   internal OrderingPartitioner(Func<IExactlyOnceTessage, OrderingPartitionId?>? orderingPartitionOf) => _orderingPartitionOf = orderingPartitionOf;

   ///<summary>Where <paramref name="tessage"/>, which keeps its place in the handling order, keeps it: in the ordering partition the<br/>
   /// endpoint's partitioner names for it, or else in the endpoint's order.</summary>
   ///<remarks>The partitioner is asked about the tessage read from its body, which isn't kept: the tessage may wait long in the line,<br/>
   /// and is read again when it is handled. A tessage whose body can't be read, or about which the partitioner throws, keeps its<br/>
   /// place in the endpoint's order, the most careful place, and each try of its handling fails with what was thrown: see<br/>
   /// <see cref="PlaceInTheHandlingOrder.FailureToFindItsOrderingPartition"/>.</remarks>
   internal PlaceInTheHandlingOrder PlaceOf(TransportTessage.InComing tessage)
   {
      if(_orderingPartitionOf == null) return PlaceInTheHandlingOrder.InTheEndpointsOrder;

      try
      {
         return _orderingPartitionOf((IExactlyOnceTessage)tessage.ReadApplicationTessageWithoutKeepingIt()) is {} partition
                   ? PlaceInTheHandlingOrder.InTheOrderingPartition(partition)
                   : PlaceInTheHandlingOrder.InTheEndpointsOrder;
      }
#pragma warning disable CA1031 //Whatever kept the partition from being found fails each try of the tessage's handling: see PlaceInTheHandlingOrder.FailureToFindItsOrderingPartition.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         return PlaceInTheHandlingOrder.InTheEndpointsOrderHavingFailedToFindItsOrderingPartition(failure);
      }
   }
}
