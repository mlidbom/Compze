namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="ReturnPool"/>: that the service took the pool's databases back, or why it didn't.</summary>
sealed class PoolReturned : AnswerOfTheDbPoolService
{
   internal static PoolReturned Accepted() => new();

   internal static PoolReturned Refused(string whyRefused) => new() { WhyRefused = whyRefused };

   PoolReturned() {}
}
