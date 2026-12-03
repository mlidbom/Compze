namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="OpenPool"/>: the identity the service issued the pool, or why it opened none.</summary>
sealed class PoolOpened : AnswerOfTheDbPoolService
{
   internal PoolOpened(Guid poolId) => PoolId = poolId;

   ///<summary>Why the service opened no pool: the instance asked for isn't configured or isn't owned at the moment.</summary>
   internal static PoolOpened Refused(string whyRefused) => new() { WhyRefused = whyRefused };

   public Guid PoolId { get; private set; }

   PoolOpened() {}
}
