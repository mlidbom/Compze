namespace Compze.DbPool.ServiceClient._private;

///<summary>The DbPool service refused what a pool asked of it, and said why: such as when it owns no instance of the engine asked for, or<br/>
/// no database was free for a reservation for as long as the service waits for one.</summary>
sealed class DbPoolServiceRefusedException : Exception
{
   internal DbPoolServiceRefusedException(string whyRefused) : base($"The DbPool service refused: {whyRefused}") {}
}
