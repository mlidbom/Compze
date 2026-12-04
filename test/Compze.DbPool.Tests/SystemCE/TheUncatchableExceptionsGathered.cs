using Compze.Internals.SystemCE;

namespace Compze.DbPool.Tests.SystemCE;

///<summary>Counts the uncatchable exceptions that one action leads the process to gather, such as the finalization of a resource it left<br/>
/// undisposed, apart from those the process had gathered already: <see cref="UncatchableExceptionsGatherer"/> gathers for the whole<br/>
/// process, and another specification's undisposed pool may be finalized in the same collection.</summary>
static class TheUncatchableExceptionsGathered
{
   ///<summary>The exceptions gathered while <paramref name="action"/> ran and a full collection, with its finalizers, ran after it. Those<br/>
   /// gathered before are registered again afterwards, so that the check at the process's exit still reports them.</summary>
   internal static IReadOnlyList<Exception> By(Action action)
   {
      var gatheredBefore = TakeThoseGathered();
      try
      {
         action();
         return TakeThoseGathered();
      }
      finally
      {
         foreach(var exception in gatheredBefore) UncatchableExceptionsGatherer.Register(exception);
      }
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
