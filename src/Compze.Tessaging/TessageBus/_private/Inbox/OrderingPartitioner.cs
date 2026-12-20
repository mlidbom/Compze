using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>Determines the ordering partition for an incoming tessage using the endpoint's partitioner.</summary>
sealed class OrderingPartitioner
{
   readonly Func<IAtLeastOnceTessage, OrderingPartitionId?>? _partitioner;
   readonly EndpointConfiguration _configuration;
   readonly FatalFailures _fatalFailures;

   ///<param name="partitioner">The function the endpoint declared, or null when it declared none.</param>
   ///<param name="configuration">The endpoint's.</param>
   ///<param name="fatalFailures">The endpoint's, which a partitioner that throws is reported to.</param>
   internal OrderingPartitioner(Func<IAtLeastOnceTessage, OrderingPartitionId?>? partitioner, EndpointConfiguration configuration, FatalFailures fatalFailures)
   {
      _partitioner = partitioner;
      _configuration = configuration;
      _fatalFailures = fatalFailures;
   }

   ///<summary>Returns the partition's handling order scope or <paramref name="defaultScope"/> if the partitioner is absent,<br/>
   /// returns null or the tessage cannot be deserialized. The deserialized instance is discarded while the<br/>
   /// tessage waits in the ready queue. The handler reads a fresh instance.</summary>
   internal HandlingOrderScope GetHandlingOrderScope(TransportTessage.InComing tessage, HandlingOrderScope defaultScope)
   {
      if(_partitioner == null || !tessage.TryReadApplicationTessageWithoutKeepingIt(out var applicationTessage)) return defaultScope;

      return FindPartition((IAtLeastOnceTessage)applicationTessage, tessage) is {} partition
                ? HandlingOrderScope.ForPartition(partition)
                : defaultScope;
   }

   ///<summary>Invokes the partitioner for <paramref name="applicationTessage"/>. An exception stops the endpoint because<br/>
   /// it cannot determine the required handling order.</summary>
   OrderingPartitionId? FindPartition(IAtLeastOnceTessage applicationTessage, TransportTessage.InComing tessage)
   {
      try
      {
         return _partitioner!(applicationTessage);
      }
      catch(Exception partitionerException)
      {
         var failure = new InvalidOperationException(
            $"The ordering partitioner of the endpoint {_configuration.Name} threw about the tessage {tessage.TessageId} of the type {tessage.TessageTypeId.Type.FullName}, so the endpoint stops. "
          + "The partitioner decides the order the endpoint handles its tessages in, and must return a result for every tessage it is called for: fix it, and start the endpoint again. "
          + "A tessage that arrived waits in the inbox until then. One the endpoint sent itself was not sent: the unit of work that sent it rolled back.",
            partitionerException);
         _fatalFailures.Report(failure);
         throw failure;
      }
   }
}
