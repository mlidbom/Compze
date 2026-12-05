using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>What the DbPool service answers a <see cref="DbPoolServiceRequest"/> with: what was asked for, or why the service refused it.</summary>
///<remarks>A refusal names nothing but why, so that the client reads it as whatever answer it expects: an answer's other members have<br/>
/// defaults, which a refusal leaves them at.</remarks>
abstract class AnswerOfTheDbPoolService
{
   protected AnswerOfTheDbPoolService(string? whyRefused) => WhyRefused = whyRefused;

   ///<summary>Why the service refused, or null when it did what was asked.</summary>
   public string? WhyRefused { get; }

   ///<summary>Throws <see cref="DbPoolServiceRefusedException"/> when the service refused.</summary>
   internal void AssertNotRefused()
   {
      if(WhyRefused != null) throw new DbPoolServiceRefusedException(WhyRefused);
   }
}
