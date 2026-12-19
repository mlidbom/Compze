using Compze.Must;
using Compze.Sql.InternalSpecifications.TestInfrastructure;

namespace Compze.Sql.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>For public operations with no contention counter, waits until the dedicated caller has actually blocked before releasing its holder.</summary>
static class ABlockedCaller
{
   internal static TResult CompletesAfter<TResult>(Func<TResult> operation, Action releaseHolder)
   {
      var caller = new CallOnAThreadOfItsOwn<TResult>(operation);
      try
      {
         SpinWait.SpinUntil(() => caller.IsBlocked, TimeSpan.FromSeconds(5)).Must().BeTrue();
      }
      finally { releaseHolder(); }
      return caller.AwaitOutcome();
   }
}
