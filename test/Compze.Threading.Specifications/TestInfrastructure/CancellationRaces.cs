using System.Diagnostics;
using Compze.Must;
using Xunit;

namespace Compze.Threading.Specifications.TestInfrastructure;

///<summary>Races cancellations against the start of a blocking call: for <see cref="Duration"/>, starts the call on a thread of its own<br/>
/// again and again, and cancels each at another moment of its first <see cref="LatestCancellation"/>. Those moments include the ones in<br/>
/// which the call releases what it holds and begins to wait.</summary>
///<remarks>A call that misses its cancellation waits on, for its timeout or for good. The race finds such a call only when the<br/>
/// cancellation comes in the instant it misses, so it runs as many calls as it can: a call that would miss one cancellation in tens of<br/>
/// thousands fails it now and then, not every time.</remarks>
static class CancellationRaces
{
   static readonly TimeSpan Duration = TimeSpan.FromSeconds(1);
   static readonly TimeSpan LatestCancellation = TimeSpan.FromMicroseconds(100);
   static readonly TimeSpan Promptly = TimeSpan.FromSeconds(2);

   ///<summary>Fails unless every <paramref name="blockingCall"/>, started with the token of a new <see cref="CancellationTrigger"/> from<br/>
   /// <paramref name="newCancellationTrigger"/>, ends within <see cref="Promptly"/> of being cancelled, throwing<br/>
   /// <paramref name="expectedExceptionType"/>. The call must block until it is cancelled.</summary>
   internal static void EveryCallLeavesPromptlyWhenCancelledAsItBegins(Func<CancellationTrigger> newCancellationTrigger, Type expectedExceptionType, Action<CancellationToken> blockingCall)
   {
      var racing = Stopwatch.StartNew();
      var racesRun = 0;
      string? callThatMissedItsCancellation = null;
      while(racing.Elapsed < Duration && callThatMissedItsCancellation == null)
      {
         racesRun++;
         var cancellationDelay = LatestCancellation * SpreadEvenly(racesRun);
         if(!LeftPromptlyWhenCancelledAfter(cancellationDelay))
            callThatMissedItsCancellation = $"Race {racesRun}: cancelled {cancellationDelay.TotalMicroseconds:F0} µs after the call began";
      }

      new { racesRun, callThatMissedItsCancellation }.Must().Satisfy(it => it.callThatMissedItsCancellation == null);

      bool LeftPromptlyWhenCancelledAfter(TimeSpan cancellationDelay)
      {
         using var cancellation = newCancellationTrigger();
         Exception? failure = null;
         long callBegan = 0;
         var caller = new Thread(() =>
         {
            Volatile.Write(ref callBegan, Stopwatch.GetTimestamp());
            failure = Record.Exception(() => blockingCall(cancellation.Token));
         }) { IsBackground = true };
         caller.Start();
         while(Volatile.Read(ref callBegan) == 0) Thread.SpinWait(1);
         while(Stopwatch.GetElapsedTime(Volatile.Read(ref callBegan)) < cancellationDelay) Thread.SpinWait(1);
         cancellation.Cancel(caller);
         if(!caller.Join(Promptly)) return false;
         Assert.IsType(expectedExceptionType, failure);
         return true;
      }
   }

   ///<summary>The <paramref name="race"/>th of a sequence of fractions between 0 and 1 that spreads evenly over them however many there<br/>
   /// are: each falls in the largest gap the ones before it left, by the golden ratio.</summary>
   static double SpreadEvenly(int race) => race * GoldenRatioConjugate % 1;

   const double GoldenRatioConjugate = 0.6180339887498949;
}
