using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>An exactly-once endpoint's ordering partitioner, as its inbox asks it: which ordering partition a tessage that keeps<br/>
/// its place in the handling order keeps it in. See <see cref="ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy"/>.</summary>
sealed class OrderingPartitioner
{
   //wip: A prototype, for the design study src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md: not for main without Magnus's go on the design.
   readonly Func<IExactlyOnceTessage, OrderingPartitionId?>? _orderingPartitionOf;

   ///<param name="orderingPartitionOf">The function the endpoint declared, or null when it declared none.</param>
   internal OrderingPartitioner(Func<IExactlyOnceTessage, OrderingPartitionId?>? orderingPartitionOf) => _orderingPartitionOf = orderingPartitionOf;

   ///<summary>Where <paramref name="tessage"/>, which keeps its place in the handling order, keeps it: in the ordering partition<br/>
   /// the endpoint's partitioner names for it, or else in the endpoint's order.</summary>
   ///<remarks>The partitioner is asked about the tessage read from its body, which an endpoint that declared none never reads this<br/>
   /// early. A tessage whose body can't be read, or about which the partitioner throws, keeps its place in the endpoint's order,<br/>
   /// the most careful place, and each try of its handling fails with what was thrown: see<br/>
   /// <see cref="PlaceInTheHandlingOrder.FailureToFindItsOrderingPartition"/>.</remarks>
   internal PlaceInTheHandlingOrder PlaceOf(TransportTessage.InComing tessage)
   {
      if(_orderingPartitionOf == null) return PlaceInTheHandlingOrder.InTheEndpointsOrder;

      try
      {
         tessage.DeserializeTessageAndCacheForNextCall();
         return _orderingPartitionOf((IExactlyOnceTessage)tessage.DeserializedApplicationTessage!) is {} partition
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
