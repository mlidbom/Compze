using System.ComponentModel;

namespace Compze.DbPool._internal.Tasks;

///<summary>Runs blocking work on a thread of its own, not a thread-pool thread: for blocking work an async caller must await, such as a<br/>
/// blocking connect. The code after an await of the task runs on the thread pool, never on that thread, however it is awaited.</summary>
///<remarks>The thread pool keeps only about as many threads as the machine has processors and adds more slowly, about one or two a second,<br/>
/// so every pool thread parked in a blocking wait leaves one fewer to run every async continuation in the process. This costs a thread<br/>
/// instead. An await resumes on the thread that completed the task it awaits, unless the task runs its continuations asynchronously, as<br/>
/// this one does: the thread ends once its work is done, and Windows cancels the I/O a thread began when it ends.</remarks>
static class DedicatedThread
{
   //todo:compze: DbPool's copy of Compze.Internals.SystemCE's TaskCE.RunOnDedicatedThreadAsync, since DbPool depends on no Compze package
   //   but the Threading ones: a fix here is a fix there. Once Compze.Threading offers it publicly, this copy goes.

   ///<summary>Runs <paramref name="action"/> on a thread of its own: see <see cref="DedicatedThread"/>.</summary>
   internal static Task RunAsync(Action action) => RunAsync(() =>
   {
      action();
      return true;
   });

   ///<summary>Runs <paramref name="func"/> on a thread of its own, for blocking work with a result: see <see cref="DedicatedThread"/>.</summary>
   internal static Task<T> RunAsync<T>(Func<T> func) =>
      Task.Factory.StartNew(func,
                            CancellationToken.None,
                            TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach | TaskCreationOptions.RunContinuationsAsynchronously,
                            TaskScheduler.Default);

   ///<summary>Refuses async work at compile time: only the part of an async lambda before its first await would run on the dedicated thread,<br/>
   /// the rest on the thread pool, and the task returned would complete when that first part did.</summary>
   [Obsolete(AsyncWorkNeedsNoDedicatedThread, error: true)]
   [EditorBrowsable(EditorBrowsableState.Never)]
   internal static Task RunAsync(Func<Task> asyncWork) => throw new NotSupportedException(AsyncWorkNeedsNoDedicatedThread);

   ///<summary>Refuses async work with a result at compile time: see <see cref="RunAsync(Func{Task})"/>.</summary>
   [Obsolete(AsyncWorkNeedsNoDedicatedThread, error: true)]
   [EditorBrowsable(EditorBrowsableState.Never)]
   internal static Task<T> RunAsync<T>(Func<Task<T>> asyncWork) => throw new NotSupportedException(AsyncWorkNeedsNoDedicatedThread);

   const string AsyncWorkNeedsNoDedicatedThread = "Async work holds no thread while it waits: await it, rather than running it on a dedicated thread.";
}
