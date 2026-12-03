namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The inbox refused an arriving exactly-once tessage without registering it. Travels back over the transport as the<br/>
/// delivery's failure, a refusal before execution, and the sender keeps the tessage and delivers it again.</summary>
abstract class TessageRefusedByTheInboxException : Exception
{
   private protected TessageRefusedByTheInboxException(string message) : base(message) {}

   private protected TessageRefusedByTheInboxException(string message, Exception innerException) : base(message, innerException) {}
}
