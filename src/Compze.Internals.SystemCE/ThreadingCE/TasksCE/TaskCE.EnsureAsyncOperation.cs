using System.ComponentModel;
using Compze.SystemCE;
using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE.ThreadingCE.TasksCE;

public static partial class TaskCE
{
   ///<summary>
   /// Like Task.Run, but this one guarantees that the task runs on a different thread from the caller, eliminating subtle and hard to debug problems in the case where Task.Run occasionally does NOT run on a different thread
   /// Also guarantees that any continuations are executed asynchronously rather than inline, another thing that occasionally may not be the case otherwise, again causing hard to debug issues.
   /// </summary>
   public static Task RunAsync(Action action) => RunAsync(action.ToFunc());

   ///<summary>Like <see cref="RunAsync(Action)"/> for async work: starts <paramref name="asyncFunction"/> on a thread-pool thread —<br/>
   /// guaranteed not inline on the caller — and returns a task that completes when the whole async work does, not when its<br/>
   /// synchronous prefix returns.</summary>
   public static async Task RunAsync(Func<Task> asyncFunction) => await (await RunAsync<Task>(asyncFunction).caf()).caf();

   ///<summary>
   /// Like Task.Run, but this one guarantees that the task runs on a different thread from the caller, eliminating subtle and hard to debug problems in the case where Task.Run occasionally does NOT run on a different thread
   /// Also guarantees that any continuations are executed asynchronously rather than inline, another thing that occasionally may not be the case otherwise, again causing hard to debug issues.
   /// </summary>
   public static Task<TResult> RunAsync<TResult>(Func<TResult> function)
   {
      var taskCompletionSource = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);

      ThreadPool.QueueUserWorkItem(_ =>
                                   {
                                      try
                                      {
                                         var result = function();
                                         taskCompletionSource.SetResult(result);
                                      }
#pragma warning disable CA1031 // this is correct exception handling for tasks
                                      catch(Exception ex)
                                      {
#pragma warning restore CA1031
                                         taskCompletionSource.SetException(ex);
                                      }
                                   },
                                   null);

      return taskCompletionSource.Task;
   }

   ///<summary>Runs <paramref name="action"/> on a thread of its own, not a thread-pool thread: for blocking work an async caller<br/>
   /// must await, such as a wait on a synchronization primitive that has no async form. The code after an await of the task runs<br/>
   /// on the thread pool, never on that thread, however it is awaited.</summary>
   ///<remarks>The thread pool keeps only about as many threads as the machine has processors and adds more slowly, about one<br/>
   /// or two a second, so every pool thread parked in a blocking wait leaves one fewer to run every async continuation in the<br/>
   /// process. A few parked at once and continuations wait seconds for a thread; this costs a thread instead.<br/>
   /// An await resumes on the thread that completed the task it awaits, unless the task runs its continuations asynchronously, as<br/>
   /// this one does: the thread ends once its work is done, and Windows cancels the I/O a thread began when it ends.</remarks>
   public static Task RunOnDedicatedThreadAsync(Action action) => RunOnDedicatedThreadAsync(action.ToFunc());

   ///<summary>Like <see cref="RunOnDedicatedThreadAsync(Action)"/>, for blocking work with a result.</summary>
   public static Task<T> RunOnDedicatedThreadAsync<T>(Func<T> func)
   {
      //refactor: Compze.DbPool keeps a copy of this, DedicatedThread in Compze.DbPool._internal.Tasks, since it depends on no Compze package
      //   but the Threading ones: a fix here is a fix there. Once Compze.Threading offers it publicly, DbPool's copy goes.
      return Task.Factory.StartNew(func,
                                   CancellationToken.None,
                                   TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach | TaskCreationOptions.RunContinuationsAsynchronously,
                                   TaskScheduler.Default);
   }

   ///<summary>Refuses async work at compile time: only the part of an async lambda before its first await would run on the<br/>
   /// dedicated thread, the rest on the thread pool, and the task returned would complete when that first part did.</summary>
   ///<remarks>Without it, an async lambda binds to <see cref="RunOnDedicatedThreadAsync{T}(Func{T})"/> as a function returning a<br/>
   /// <see cref="Task"/>, and compiles without complaint.</remarks>
   [Obsolete(AsyncWorkNeedsNoDedicatedThread, error: true)]
   [EditorBrowsable(EditorBrowsableState.Never)]
   public static Task RunOnDedicatedThreadAsync(Func<Task> asyncWork) => throw new NotSupportedException(AsyncWorkNeedsNoDedicatedThread);

   ///<summary>Refuses async work with a result at compile time: see <see cref="RunOnDedicatedThreadAsync(Func{Task})"/>.</summary>
   [Obsolete(AsyncWorkNeedsNoDedicatedThread, error: true)]
   [EditorBrowsable(EditorBrowsableState.Never)]
   public static Task<T> RunOnDedicatedThreadAsync<T>(Func<Task<T>> asyncWork) => throw new NotSupportedException(AsyncWorkNeedsNoDedicatedThread);

   const string AsyncWorkNeedsNoDedicatedThread = "pass the blocking, synchronous part; async work needs no dedicated thread";

   ///<summary>Task.ContinueWith may run the continuation synchronously on the calling thread, causing all kinds of subtle and hard to debug problems. This simply guarantees that that does not happen.</summary>
   public static Task ContinueWithAsync(this Task @this, Action<Task> continuation)
   {
      //review-naming: ContinueWithAsync, was ContinueWithCE: VSTHRD200 asks a method that returns a task to end in Async, and
      //   "with, asynchronously" is what it guarantees of the continuation (state-store-in-tables, 2026-11-24).
      return @this.ContinueWith(continuation, CancellationToken.None, TaskContinuationOptions.RunContinuationsAsynchronously, TaskScheduler.Default);
   }
}
