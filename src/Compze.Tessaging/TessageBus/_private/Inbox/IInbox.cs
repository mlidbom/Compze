using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The receiving half of the endpoint's exactly-once Tessaging pipeline: arriving tessages are registered here by the<br/>
/// endpoint's transport request handling, persisted and deduped, then handled transactionally — retried until handled.</summary>
interface IInbox
{
   Task StartAsync();

   Task ReceiveAsync(TransportTessage.InComing tessage);

   ///<summary>Waits (best-effort) for every already-received tessage to finish handling, so the endpoint tears down with empty<br/>
   /// queues, holding no thread while it waits. Called during shutdown after the transport has stopped, so nothing new arrives<br/>
   /// and the inbox drains to idle.</summary>
   Task AwaitAllReceivedTessagesProcessedAsync();

   ///<summary>Stops handling without draining, for an endpoint stopping on a fatal failure: no new handler execution starts,<br/>
   /// and those executing are waited for. What has been received and not handled stays in the inbox's storage, for the<br/>
   /// endpoint's next start.</summary>
   Task StopHandlingAsync();
}
