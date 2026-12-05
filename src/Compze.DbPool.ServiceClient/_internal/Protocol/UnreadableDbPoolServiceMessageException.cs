namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>What came over a connection of the DbPool service's protocol is no message the end that read it can read: no message of the<br/>
/// protocol at all, as when another program answers at the service's address, or one of another version of it.</summary>
sealed class UnreadableDbPoolServiceMessageException : Exception
{
   internal UnreadableDbPoolServiceMessageException(string message, Exception? cause = null) : base(message, cause) {}
}
