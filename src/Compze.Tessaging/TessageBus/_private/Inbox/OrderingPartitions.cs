namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>Suspends and resumes dispatch for an ordering partition. Offline partitions hold their tessages outside the ready queue.</summary>
sealed class OrderingPartitions : IOrderingPartitions
{
   readonly Inbox.HandlerExecutionEngine _handling;

   internal OrderingPartitions(Inbox.HandlerExecutionEngine handling) => _handling = handling;

   public void TakeOffline(OrderingPartitionId partition) => _handling.TakeOffline(partition);

   public void BringOnline(OrderingPartitionId partition) => _handling.BringOnline(partition);
}
