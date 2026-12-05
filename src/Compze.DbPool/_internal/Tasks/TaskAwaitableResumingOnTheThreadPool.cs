using System.Runtime.CompilerServices;
using Compze.DbPool._private.Tasks;

namespace Compze.DbPool._internal.Tasks;

///<summary>What <c>await task.caf()</c> awaits for a <see cref="Task"/>, in place of the BCL's <see cref="ConfiguredTaskAwaitable"/>: the<br/>
/// await doesn't capture the <see cref="SynchronizationContext"/>, and the code after it resumes on the thread pool, as<br/>
/// <see cref="ConfigureAwaitCE"/> describes. It is its own awaiter: the code the compiler generates for the await calls its members, and no<br/>
/// other code needs to.</summary>
#pragma warning disable CA1815 // An awaitable, used only by the code the compiler generates for an await, is never compared: the BCL's configured awaitables have no equality either.
readonly struct TaskAwaitableResumingOnTheThreadPool : ICriticalNotifyCompletion
#pragma warning restore CA1815
{
   //todo:compze: a copy of Compze.Threading's TaskAwaitableResumingOnTheThreadPool: see ConfigureAwaitCE beside it.

   readonly ConfiguredTaskAwaitable.ConfiguredTaskAwaiter _awaiter;

   internal TaskAwaitableResumingOnTheThreadPool(Task task) => _awaiter = task.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter();

   ///<summary>Configured as the BCL's <see cref="Task.ConfigureAwait(ConfigureAwaitOptions)"/> configures an await, by any options but<br/>
   /// <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/>, which would contradict resuming on the thread pool.</summary>
   internal TaskAwaitableResumingOnTheThreadPool(Task task, ConfigureAwaitOptions options)
   {
      if(options.HasFlag(ConfigureAwaitOptions.ContinueOnCapturedContext))
         throw new ArgumentException("An await that resumes on the thread pool can't continue on the captured context.", nameof(options));
      _awaiter = task.ConfigureAwait(options).GetAwaiter();
   }

   ///<summary>This awaitable, which is its own awaiter.</summary>
   public TaskAwaitableResumingOnTheThreadPool GetAwaiter() => this;

   ///<summary>Whether the task has completed, so that the await goes on synchronously, on the thread it is on.</summary>
   public bool IsCompleted => _awaiter.IsCompleted;

   ///<summary>Ends the await: throws the task's exception if it failed, or an <see cref="OperationCanceledException"/> if it was canceled,<br/>
   /// unless the await was configured with <see cref="ConfigureAwaitOptions.SuppressThrowing"/>.</summary>
#pragma warning disable VSTHRD002 // An awaiter's GetResult: the await calls it once the task has completed, so it never waits.
   public void GetResult() => _awaiter.GetResult();
#pragma warning restore VSTHRD002

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the task has completed, in the current<br/>
   /// <see cref="ExecutionContext"/>.</summary>
   public void OnCompleted(Action continuation) => _awaiter.OnCompleted(ContinuationOnTheThreadPool.FlowingTheExecutionContext(continuation));

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the task has completed, without flowing the<br/>
   /// <see cref="ExecutionContext"/>: the async method builder and the runtime, which call this, restore it themselves.</summary>
   public void UnsafeOnCompleted(Action continuation) => _awaiter.UnsafeOnCompleted(ContinuationOnTheThreadPool.NotFlowingTheExecutionContext(continuation));
}

///<summary>What <c>await task.caf()</c> awaits for a <see cref="Task{TResult}"/>, in place of the BCL's<br/>
/// <see cref="ConfiguredTaskAwaitable{TResult}"/>: the await resumes on the thread pool, as <see cref="ConfigureAwaitCE"/> describes. It is its<br/>
/// own awaiter: the code the compiler generates for the await calls its members, and no other code needs to.</summary>
#pragma warning disable CA1815 // An awaitable, used only by the code the compiler generates for an await, is never compared: the BCL's configured awaitables have no equality either.
readonly struct TaskAwaitableResumingOnTheThreadPool<TResult> : ICriticalNotifyCompletion
#pragma warning restore CA1815
{
   //todo:compze: a copy of Compze.Threading's TaskAwaitableResumingOnTheThreadPool<TResult>: see ConfigureAwaitCE beside it.

   readonly ConfiguredTaskAwaitable<TResult>.ConfiguredTaskAwaiter _awaiter;

   internal TaskAwaitableResumingOnTheThreadPool(Task<TResult> task) => _awaiter = task.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter();

   ///<summary>This awaitable, which is its own awaiter.</summary>
   public TaskAwaitableResumingOnTheThreadPool<TResult> GetAwaiter() => this;

   ///<summary>Whether the task has completed, so that the await goes on synchronously, on the thread it is on.</summary>
   public bool IsCompleted => _awaiter.IsCompleted;

   ///<summary>Ends the await with the task's result: throws the task's exception if it failed, or an<br/>
   /// <see cref="OperationCanceledException"/> if it was canceled.</summary>
#pragma warning disable VSTHRD002 // An awaiter's GetResult: the await calls it once the task has completed, so it never waits.
   public TResult GetResult() => _awaiter.GetResult();
#pragma warning restore VSTHRD002

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the task has completed, in the current<br/>
   /// <see cref="ExecutionContext"/>.</summary>
   public void OnCompleted(Action continuation) => _awaiter.OnCompleted(ContinuationOnTheThreadPool.FlowingTheExecutionContext(continuation));

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the task has completed, without flowing the<br/>
   /// <see cref="ExecutionContext"/>: the async method builder and the runtime, which call this, restore it themselves.</summary>
   public void UnsafeOnCompleted(Action continuation) => _awaiter.UnsafeOnCompleted(ContinuationOnTheThreadPool.NotFlowingTheExecutionContext(continuation));
}
