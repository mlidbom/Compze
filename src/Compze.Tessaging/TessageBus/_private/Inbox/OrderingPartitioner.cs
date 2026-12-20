using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>An exactly-once endpoint's ordering partitioner, as its inbox asks it: which ordering partition a tessage keeps its place<br/>
/// in the handling order in. See <see cref="ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy"/>.</summary>
sealed class OrderingPartitioner
{
   readonly Func<IAtLeastOnceTessage, OrderingPartitionId?>? _orderingPartitionOf;
   readonly EndpointConfiguration _configuration;
   readonly FatalFailures _fatalFailures;

   ///<param name="orderingPartitionOf">The function the endpoint declared, or null when it declared none.</param>
   ///<param name="configuration">The endpoint's.</param>
   ///<param name="fatalFailures">The endpoint's, which a partitioner that throws is reported to.</param>
   internal OrderingPartitioner(Func<IAtLeastOnceTessage, OrderingPartitionId?>? orderingPartitionOf, EndpointConfiguration configuration, FatalFailures fatalFailures)
   {
      _orderingPartitionOf = orderingPartitionOf;
      _configuration = configuration;
      _fatalFailures = fatalFailures;
   }

   ///<summary>Where <paramref name="tessage"/> keeps its place in the handling order: in the ordering partition the endpoint's<br/>
   /// partitioner names for it, or else <paramref name="inNoOrderingPartition"/>: in the endpoint's order for a tessage of<br/>
   /// transactional handlers, and nowhere for an at-least-once tommand.</summary>
   ///<remarks>The partitioner is asked about the tessage read from its body, which isn't kept: the tessage may wait long in the line,<br/>
   /// and is read again when it is handled. A tessage whose body can't be read isn't asked about: it keeps the place it would<br/>
   /// keep if declined, and its handling marks it failed, as in an endpoint that doesn't partition. For a tessage of transactional<br/>
   /// handlers that is the endpoint's order, the most careful place. A partitioner that throws is broken, and stops the endpoint:<br/>
   /// see <see cref="TheOrderingPartitionOf"/>.</remarks>
   internal PlaceInTheHandlingOrder PlaceOf(TransportTessage.InComing tessage, PlaceInTheHandlingOrder inNoOrderingPartition)
   {
      if(_orderingPartitionOf == null || !tessage.TryReadApplicationTessageWithoutKeepingIt(out var applicationTessage)) return inNoOrderingPartition;

      return TheOrderingPartitionOf((IAtLeastOnceTessage)applicationTessage, tessage) is {} partition
                ? PlaceInTheHandlingOrder.InTheOrderingPartition(partition)
                : inNoOrderingPartition;
   }

   ///<summary>What the endpoint's partitioner answers about <paramref name="applicationTessage"/>. The partitioner decides the handling<br/>
   /// order of every tessage that keeps its place, so one that throws is broken: what it threw is reported as a fatal failure, which<br/>
   /// stops the endpoint, and thrown.</summary>
   OrderingPartitionId? TheOrderingPartitionOf(IAtLeastOnceTessage applicationTessage, TransportTessage.InComing tessage)
   {
      try
      {
         return _orderingPartitionOf!(applicationTessage);
      }
      catch(Exception partitionersFailure)
      {
         var failure = new InvalidOperationException(
            $"The ordering partitioner of the endpoint {_configuration.Name} threw about the tessage {tessage.TessageId} of the type {tessage.TessageTypeId.Type.FullName}, so the endpoint stops. "
          + "The partitioner decides the order the endpoint handles its tessages in, and must return a result for every tessage it is called for: fix it, and start the endpoint again. "
          + "A tessage that arrived waits in the inbox until then. One the endpoint sent itself was not sent: the unit of work that sent it rolled back.",
            partitionersFailure);
         _fatalFailures.Report(failure);
         throw failure;
      }
   }
}
