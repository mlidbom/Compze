namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A signal that a task on another thread sets, such as a unit of work saying it holds a taggregate, waited for by a specification.</summary>
static class CrossThreadSignal
{
   extension(ManualResetEventSlim @this)
   {
      ///<summary>Waits until <paramref name="setter"/>, the task that sets the signal, has set it, unless the task fails first: then it throws<br/>
      /// what the task threw, rather than leaving the specification waiting for good.</summary>
      internal async Task AwaitSignalOrPropagateFailureAsync(Task setter)
      {
         while(!@this.Wait(TimeSpan.FromMilliseconds(10)))
            if(setter.IsCompleted) await setter;
      }
   }
}
