namespace Compze.Threading.Tasks._private;

///<summary>Wraps an await's continuation so that it runs on the thread pool: inline when the thread that completes the awaited<br/>
/// task is a thread-pool thread, queued to the thread pool when it isn't. The awaitables that <c>caf()</c> returns, such as<br/>
/// <see cref="TaskAwaitableResumingOnTheThreadPool"/>, register their continuations through it.</summary>
static class ContinuationOnTheThreadPool
{
   //refactor: Compze.DbPool keeps a copy of this class, in Compze.DbPool._internal.Tasks, since Compze.Threading's caf and its awaitables'
   //   constructors are internal: a fix here is a fix there. Once Compze.Threading offers caf publicly, DbPool's copy goes.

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
