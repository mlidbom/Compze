using Compze.Threading.Tasks;

namespace Compze.Tests.Infrastructure;

///<summary>Observing, in an async specification, whether a task completes in time, without the observation itself failing the specification.</summary>
public static class SpecificationTaskBX
{
   extension(Task @this)
   {
      ///<summary>True if this task completes, however it completes, within <paramref name="timeout"/>. Never throws what the task completes with.</summary>
      public async Task<bool> CompletesWithinAsync(TimeSpan timeout)
      {
         await @this.WaitAsync(timeout).caf(ConfigureAwaitOptions.SuppressThrowing);
         return @this.IsCompleted;
      }

      ///<summary>Awaits this task's completion, however it completes, within <paramref name="timeout"/>: a failure or cancellation is an outcome the<br/>
      /// specification asserts on afterwards, not one this throws. Throws a <see cref="TimeoutException"/> if the task does not complete in time.</summary>
      public async Task AwaitCompletionWithinAsync(TimeSpan timeout)
      {
         if(!await @this.CompletesWithinAsync(timeout).caf()) throw new TimeoutException($"The task did not complete within {timeout}.");
      }
   }
}
