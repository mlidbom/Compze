using System.Text.Json.Serialization;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The DbPool service's answer to a request it could not read, such as one of another version of the protocol: a refusal that says<br/>
/// why, which the client reads as whatever answer it expects.</summary>
sealed class UnreadableRequestRefused : AnswerOfTheDbPoolService
{
   [JsonConstructor]
   internal UnreadableRequestRefused(string whyRefused) : base(whyRefused) {}
}
