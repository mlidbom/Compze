namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The inbox rejected a delivery before registration. The sender retains the tessage for redelivery.</summary>
abstract class TessageRejectedByInboxException : Exception
{
   private protected TessageRejectedByInboxException(string message) : base(message) {}

   private protected TessageRejectedByInboxException(string message, Exception innerException) : base(message, innerException) {}
}
