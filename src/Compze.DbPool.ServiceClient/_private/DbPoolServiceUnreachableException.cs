namespace Compze.DbPool.ServiceClient._private;

///<summary>A pool could not reach the DbPool service it was configured to reserve its databases from, for as long as it waits for it.</summary>
sealed class DbPoolServiceUnreachableException : Exception
{
   internal DbPoolServiceUnreachableException(string message, Exception? cause = null) : base(message, cause) {}
}
