using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.TessageBus;

///<summary>Whether the tessages a handler handles are ordered: handled in the order its exactly-once endpoint's inbox<br/>
/// admitted them. Chosen where the handler is registered. It applies where the inbox handles the tessage: a tessage sent or<br/>
/// published by another endpoint, and a tommand whose handler is deferred. A handler that runs in its sender's or<br/>
/// publisher's unit of work is outside that order.</summary>
///<remarks>Admission is unchanged by it: the inbox still admits each tessage once, in the order its sender sent it. Only the<br/>
/// order of handling changes, and only for the tessages whose handlers are unordered: a sender's other tessages retain their<br/>
/// order among themselves.</remarks>
public enum HandlingOrder
{
   ///<summary>The default: handled one at a time, in the order the inbox admitted them, with every other ordered tessage of<br/>
   /// the endpoint. One that keeps failing blocks those behind it, until the endpoint's<br/>
   /// <see cref="RetryPolicy"/> gives up and it is marked failed.</summary>
   ///<remarks>An endpoint that declares an ordering partitioner (<see cref="ExactlyOnceEndpointBuilder.PartitionHandlingOrderBy"/>)<br/>
   /// preserves the order within each ordering partition instead: a tessage the partitioner puts in a partition is handled one at<br/>
   /// a time, in admission order, with the tessages of that partition, and at the same time as those of other partitions. One<br/>
   /// it returns null for is ordered among all the others. An application can take a partition offline<br/>
   /// (<see cref="IOrderingPartitions"/>): its tessages then wait out of the order, unhandled, until it is back online.</remarks>
   Ordered,

   ///<summary>Handled as soon as the inbox has capacity, up to 20 tessages at once, at the same time as any other tessage,<br/>
   /// whatever was admitted before it. One that keeps failing blocks nothing: while it waits to be retried, it is none of<br/>
   /// the 20. The handler then runs at the same time as the endpoint's other handlers, so what it shares with them in memory<br/>
   /// needs locking. A tevent is unordered only when every handler it runs is.</summary>
   Unordered
}
