using System.Text.Json.Serialization;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The answer to <see cref="OpenPool"/>: that the pool is open, or why the service opened none.</summary>
sealed class PoolOpened : AnswerOfTheDbPoolService
{
   [JsonConstructor]
   PoolOpened(string? whyRefused) : base(whyRefused) {}

   internal static PoolOpened Opened() => new(whyRefused: null);

   ///<summary>Why the service opened no pool: the instance asked for isn't configured or isn't owned at the moment.</summary>
   internal static PoolOpened Refused(string whyRefused) => new(whyRefused);
}
