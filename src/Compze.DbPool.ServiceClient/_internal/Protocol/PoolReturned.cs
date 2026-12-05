using System.Text.Json.Serialization;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="ReturnPool"/>: that the service took the pool's databases back, or why it didn't.</summary>
sealed class PoolReturned : AnswerOfTheDbPoolService
{
   [JsonConstructor]
   PoolReturned(string? whyRefused) : base(whyRefused) {}

   internal static PoolReturned Accepted() => new(whyRefused: null);

   internal static PoolReturned Refused(string whyRefused) => new(whyRefused);
}
