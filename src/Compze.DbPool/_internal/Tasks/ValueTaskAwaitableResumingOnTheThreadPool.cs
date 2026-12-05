using System.Runtime.CompilerServices;
using Compze.DbPool._private.Tasks;

namespace Compze.DbPool._internal.Tasks;

///<summary>What <c>await valueTask.caf()</c> awaits for a <see cref="ValueTask"/>, in place of the BCL's<br/>
/// <see cref="ConfiguredValueTaskAwaitable"/>: the await resumes on the thread pool, as <see cref="ConfigureAwaitCE"/> describes. It is its own<br/>
/// awaiter: the code the compiler generates for the await calls its members, and no other code needs to.</summary>
#pragma warning disable CA1815 // An awaitable, used only by the code the compiler generates for an await, is never compared: the BCL's configured awaitables have no equality either.
readonly struct ValueTaskAwaitableResumingOnTheThreadPool : ICriticalNotifyCompletion
#pragma warning restore CA1815
{
   //todo:compze: a copy of Compze.Threading's ValueTaskAwaitableResumingOnTheThreadPool: see ConfigureAwaitCE beside it.

   readonly ConfiguredValueTaskAwaitable.ConfiguredValueTaskAwaiter _awaiter;

   internal ValueTaskAwaitableResumingOnTheThreadPool(ValueTask valueTask) => _awaiter = valueTask.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter();

   ///<summary>This awaitable, which is its own awaiter.</summary>
   public ValueTaskAwaitableResumingOnTheThreadPool GetAwaiter() => this;

   ///<summary>Whether the value task has completed, so that the await goes on synchronously, on the thread it is on.</summary>
   public bool IsCompleted => _awaiter.IsCompleted;

   ///<summary>Ends the await: throws the value task's exception if it failed, or an <see cref="OperationCanceledException"/> if it<br/>
   /// was canceled.</summary>
#pragma warning disable VSTHRD002 // An awaiter's GetResult: the await calls it once the task has completed, so it never waits.
   public void GetResult() => _awaiter.GetResult();
#pragma warning restore VSTHRD002

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the value task has completed, in the current<br/>
   /// <see cref="ExecutionContext"/>.</summary>
   public void OnCompleted(Action continuation) => _awaiter.OnCompleted(ContinuationOnTheThreadPool.FlowingTheExecutionContext(continuation));

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the value task has completed, without flowing the<br/>
   /// <see cref="ExecutionContext"/>: the async method builder and the runtime, which call this, restore it themselves.</summary>
   public void UnsafeOnCompleted(Action continuation) => _awaiter.UnsafeOnCompleted(ContinuationOnTheThreadPool.NotFlowingTheExecutionContext(continuation));
}

///<summary>What <c>await valueTask.caf()</c> awaits for a <see cref="ValueTask{TResult}"/>, in place of the BCL's<br/>
/// <see cref="ConfiguredValueTaskAwaitable{TResult}"/>: the await resumes on the thread pool, as <see cref="ConfigureAwaitCE"/> describes. It is<br/>
/// its own awaiter: the code the compiler generates for the await calls its members, and no other code needs to.</summary>
#pragma warning disable CA1815 // An awaitable, used only by the code the compiler generates for an await, is never compared: the BCL's configured awaitables have no equality either.
readonly struct ValueTaskAwaitableResumingOnTheThreadPool<TResult> : ICriticalNotifyCompletion
#pragma warning restore CA1815
{
   //todo:compze: a copy of Compze.Threading's ValueTaskAwaitableResumingOnTheThreadPool<TResult>: see ConfigureAwaitCE beside it.

   readonly ConfiguredValueTaskAwaitable<TResult>.ConfiguredValueTaskAwaiter _awaiter;

   internal ValueTaskAwaitableResumingOnTheThreadPool(ValueTask<TResult> valueTask) => _awaiter = valueTask.ConfigureAwait(continueOnCapturedContext: false).GetAwaiter();

   ///<summary>This awaitable, which is its own awaiter.</summary>
   public ValueTaskAwaitableResumingOnTheThreadPool<TResult> GetAwaiter() => this;

   ///<summary>Whether the value task has completed, so that the await goes on synchronously, on the thread it is on.</summary>
   public bool IsCompleted => _awaiter.IsCompleted;

   ///<summary>Ends the await with the value task's result: throws the value task's exception if it failed, or an<br/>
   /// <see cref="OperationCanceledException"/> if it was canceled.</summary>
#pragma warning disable VSTHRD002 // An awaiter's GetResult: the await calls it once the task has completed, so it never waits.
   public TResult GetResult() => _awaiter.GetResult();
#pragma warning restore VSTHRD002

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the value task has completed, in the current<br/>
   /// <see cref="ExecutionContext"/>.</summary>
   public void OnCompleted(Action continuation) => _awaiter.OnCompleted(ContinuationOnTheThreadPool.FlowingTheExecutionContext(continuation));

   ///<summary>Runs <paramref name="continuation"/> on the thread pool once the value task has completed, without flowing the<br/>
   /// <see cref="ExecutionContext"/>: the async method builder and the runtime, which call this, restore it themselves.</summary>
   public void UnsafeOnCompleted(Action continuation) => _awaiter.UnsafeOnCompleted(ContinuationOnTheThreadPool.NotFlowingTheExecutionContext(continuation));
}
