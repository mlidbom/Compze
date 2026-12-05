using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool._private.Tasks;

///<summary>Wraps an await's continuation so that it runs on the thread pool: inline when the thread that completes the awaited<br/>
/// task is a thread-pool thread, queued to the thread pool when it isn't. The awaitables that <see cref="ConfigureAwaitCE"/>'s<br/>
/// <c>caf()</c> returns, such as <see cref="TaskAwaitableResumingOnTheThreadPool"/>, register their continuations through it.</summary>
static class ContinuationOnTheThreadPool
{
   //todo:compze: a copy of Compze.Threading's ContinuationOnTheThreadPool: see ConfigureAwaitCE beside it.

   static readonly Action<Action> Run = continuation => continuation();

   ///<summary>For <see cref="System.Runtime.CompilerServices.ICriticalNotifyCompletion.UnsafeOnCompleted"/>: the async method<br/>
   /// builder and the runtime restore the <see cref="ExecutionContext"/> inside <paramref name="continuation"/> themselves.</summary>
   internal static Action NotFlowingTheExecutionContext(Action continuation) => () =>
   {
      if(Thread.CurrentThread.IsThreadPoolThread) continuation();
      else ThreadPool.UnsafeQueueUserWorkItem(Run, continuation, preferLocal: false);
   };

   ///<summary>For <see cref="System.Runtime.CompilerServices.INotifyCompletion.OnCompleted"/>: the awaiter it is registered with<br/>
   /// runs it in the <see cref="ExecutionContext"/> of the registration, and the queued work item captures that context too.</summary>
   internal static Action FlowingTheExecutionContext(Action continuation) => () =>
   {
      if(Thread.CurrentThread.IsThreadPoolThread) continuation();
      else ThreadPool.QueueUserWorkItem(Run, continuation, preferLocal: false);
   };
}
