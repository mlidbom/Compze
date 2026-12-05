using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Threading.Testing;

public sealed partial class TestingTaskRunner
{
   ///<summary>Waits on each actor’s own completion handle. An aggregate task can need a pool worker to observe an actor’s completion,<br/>
   /// and an async timeout needs a worker to run its timer callback. Neither is available to a synchronous caller with every worker held.</summary>
   static class SynchronousActorWait
   {
      internal static void WaitForAll(Actor[] actors, TimeSpan timeout)
      {
         // Task.WaitAsync accepts integral milliseconds up to the timer’s maximum due time (and -1 for an infinite wait).
         var milliseconds = (long)timeout.TotalMilliseconds;
         ArgumentOutOfRangeException.ThrowIfLessThan(milliseconds, -1, nameof(timeout));
         ArgumentOutOfRangeException.ThrowIfGreaterThan(milliseconds, uint.MaxValue - 1L, nameof(timeout));
         var began = Stopwatch.GetTimestamp();
         foreach(var actor in actors)
         {
            while(!actor.Task.IsCompleted)
            {
               var remaining = milliseconds == Timeout.Infinite ? Timeout.Infinite : Math.Max(0, milliseconds - (long)Stopwatch.GetElapsedTime(began).TotalMilliseconds);
               // WaitOne accepts at most int.MaxValue milliseconds at a time. The task owns its handle.
               if(!((IAsyncResult)actor.Task).AsyncWaitHandle.WaitOne((int)Math.Min(int.MaxValue, remaining)) && remaining <= int.MaxValue)
               {
                  _ = ObserveActorsAfterTimeoutAsync(actors);
                  throw new TimeoutException();
               }
            }
         }
      }

      ///<summary>Disposal has already timed out. Observe the actors’ eventual exceptions even when the caller never disposes again.</summary>
      static async Task ObserveActorsAfterTimeoutAsync(Actor[] actors) =>
         await Task.WhenAll(actors.Select(it => it.Task)).caf(ConfigureAwaitOptions.SuppressThrowing);
   }
}
