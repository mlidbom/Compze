namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>An exactly-once endpoint's ordering partitions, as its application takes them offline and brings them back: its inbox's<br/>
/// handling, which keeps an offline partition's tessages out of its line.</summary>
sealed class OrderingPartitions : IOrderingPartitions
{
   readonly Inbox.HandlerExecutionEngine _handling;

   internal OrderingPartitions(Inbox.HandlerExecutionEngine handling) => _handling = handling;

   public void TakeOffline(OrderingPartitionId partition) => _handling.TakeOffline(partition);

   public void BringOnline(OrderingPartitionId partition) => _handling.BringOnline(partition);
}
