namespace Compze.Threading.Tasks._private;

///<summary>A synchronous wait for a <see cref="Task"/> that a <see cref="CancellationToken"/> can end, which never misses the cancellation, as<br/>
/// <see cref="Task.Wait(TimeSpan, CancellationToken)"/> on .NET 11 now and then does.</summary>
static class SynchronousWaitCE
{
   extension(Task @this)
   {
      ///<summary>Blocks the calling thread until this task completes, <paramref name="timeout"/> expires or <paramref name="cancellationToken"/> is<br/>
      /// cancelled, as <see cref="Task.Wait(TimeSpan, CancellationToken)"/> does: returns whether the task completed, and throws an<br/>
      /// <see cref="OperationCanceledException"/> when the token was cancelled before the task completed. Unlike it, it doesn't throw the<br/>
      /// task's own exception.</summary>
      ///<remarks>The thread that completes the task, or cancels the token, wakes the waiter itself, so the waiter wakes even while every<br/>
      /// worker of the thread pool is held. <see cref="Thread.Interrupt"/> interrupts the wait.</remarks>
      ///<remarks>On .NET 11, <see cref="Task.Wait(TimeSpan, CancellationToken)"/> now and then misses a cancellation and waits on until its<br/>
      /// timeout: the <see cref="ManualResetEventSlim"/> it waits on checks the token before it takes the lock it waits under, so a cancellation<br/>
      /// that wakes its waiters in between wakes no one. Here the token completes a task of its own instead, and the wait for either task<br/>
      /// observes no token.</remarks>
      public bool WaitUntilCompletedOrCancelled(TimeSpan timeout, CancellationToken cancellationToken)
      {
         //todo: .NET 11's ManualResetEventSlim.Wait misses a cancellation that comes between its check of the token and its wait: dotnet/runtime#129083
         //   moved the check out of the lock. Once a .NET release fixes it, Task.Wait(timeout, cancellationToken) can replace this method, and
         //   SynchronousWaitsThatMissCancellationsPolicy in Compze.Tests.CodePolicies can go.
         cancellationToken.ThrowIfCancellationRequested();
         var cancelled = new TaskCompletionSource();
         using(cancellationToken.UnsafeRegister(static cancelled => ((TaskCompletionSource)cancelled!).SetResult(), cancelled))
#pragma warning disable VSTHRD002 //rationale:violation-approved:Magnus-2026-12-04: The updating thread completes the notification itself. The synchronous waiter stays interruptible on its original thread even with every pool worker held.
            Task.WaitAny([@this, cancelled.Task], timeout);
#pragma warning restore VSTHRD002
         if(!@this.IsCompleted) cancellationToken.ThrowIfCancellationRequested();
         return @this.IsCompleted;
      }
   }
}
