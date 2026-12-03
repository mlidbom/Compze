using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>What the DbPool service answers a tommand with: what was asked for, or why the service refused it. A refusal is an answer,<br/>
/// not a failure of the handler, so that the endpoint doesn't run the handler again for it.</summary>
abstract class AnswerOfTheDbPoolService
{
   ///<summary>Why the service refused, or null when it did what was asked.</summary>
   public string? WhyRefused { get; protected set; }

   ///<summary>Throws <see cref="DbPoolServiceRefusedException"/> when the service refused.</summary>
   internal void AssertNotRefused()
   {
      if(WhyRefused != null) throw new DbPoolServiceRefusedException(WhyRefused);
   }
}
