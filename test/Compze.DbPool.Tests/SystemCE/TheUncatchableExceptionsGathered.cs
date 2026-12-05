using Compze.Internals.SystemCE;
using Compze.Must;

namespace Compze.DbPool.Tests.SystemCE;

///<summary>Counts the uncatchable exceptions that one action leads the process to gather, such as the finalization of a resource it left<br/>
/// undisposed. <see cref="UncatchableExceptionsGatherer"/> gathers for the whole process, so what other specifications left undisposed<br/>
/// would count as the action's: it fails first, naming those as leaked by other specifications, which is a bug of theirs to fix.</summary>
static class TheUncatchableExceptionsGathered
{
   ///<summary>The exceptions gathered while <paramref name="action"/> ran and a full collection, with its finalizers, ran after it.</summary>
   internal static IReadOnlyList<Exception> By(Action action)
   {
      var leakedByOtherSpecificationsInThisProcess = TakeThoseGathered();
      leakedByOtherSpecificationsInThisProcess.Must().BeEmpty();
      action();
      return TakeThoseGathered();
   }

   static IReadOnlyList<Exception> TakeThoseGathered()
   {
      try
      {
         UncatchableExceptionsGatherer.ForceFullGcAllGenerationsAndWaitForFinalizersConsumeAndThrowAnyGatheredExceptions();
         return [];
      }
      catch(AggregateException gathered)
      {
         return gathered.InnerExceptions;
      }
   }
}
