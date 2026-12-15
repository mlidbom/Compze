using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.TessageBus;

///<summary>Takes the ordering partitions of an exactly-once endpoint offline, and brings them back online. The endpoint's inbox<br/>
/// keeps an offline partition's tessages, untried, and handles them in order once the partition is back online, while it<br/>
/// handles the other partitions' tessages meanwhile. Resolved from the endpoint's container once the endpoint declares an<br/>
/// ordering partitioner (<see cref="ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy"/>).</summary>
///<remarks>For a partition whose tessages can't be handled for a while, for a reason the application knows, and that retrying<br/>
/// soon won't mend: such as the tessages for a recipient that is away. Nothing but the application brings a partition back.</remarks>
///<remarks>The application holds which partitions are offline: Compze stores none of it. In each process of the endpoint, every<br/>
/// partition is online until taken offline, so the application takes offline what it holds offline as the endpoint starts, in<br/>
/// its <see cref="ExactlyOnceEndpointBuilder.WhenClaimed"/> work, which runs before the endpoint handles anything.</remarks>
///<remarks>A tessage that brings a partition back online must not be in it, or it is never handled.</remarks>
public interface IOrderingPartitions
{
   //wip: A design for review, for the design study src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md, under "Offline
   //   ordering partitions": not implemented, and not for main without Magnus's go on the design.
   //review-naming: IOrderingPartitions, TakeOffline and BringOnline, after Magnus's word "offline" on topic 22e016eb8fc74777a2a08731cc9d460d.

   ///<summary>From now on, the inbox tries none of <paramref name="partition"/>'s tessages until it is brought back online. It<br/>
   /// still admits and stores them, and keeps them in their order. A try under way runs to its end: if it fails, the tessage is<br/>
   /// kept, ahead of the others. The time a tessage is kept doesn't count toward its failing time.</summary>
   ///<remarks>Takes effect at once, also when called in a unit of work: an application that takes a partition offline in a unit<br/>
   /// of work calls it once the unit of work has committed. Taking an offline partition offline changes nothing.</remarks>
   void TakeOffline(OrderingPartitionId partition);

   ///<summary>The inbox handles <paramref name="partition"/>'s tessages again: oldest first, behind the tessages it is about to<br/>
   /// handle now. So a tessage with no ordering partition that it admitted while the partition was offline is handled before<br/>
   /// them.</summary>
   ///<remarks>Takes effect at once, also when called in a unit of work. Bringing an online partition online changes nothing.</remarks>
   void BringOnline(OrderingPartitionId partition);
}
