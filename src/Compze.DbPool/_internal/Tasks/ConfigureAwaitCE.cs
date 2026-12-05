using Compze.DbPool._private.Tasks;

namespace Compze.DbPool._internal.Tasks;

///<summary>
/// DbPool's own <c>caf()</c>, which its awaits apply in place of <c>ConfigureAwait(false)</c>: the await doesn't capture the<br/>
/// <see cref="SynchronizationContext"/>, and the code after it resumes on the thread pool, unless the awaited task was completed on a<br/>
/// thread-pool thread, where it goes on as with <c>ConfigureAwait(false)</c>.
///</summary>
///<remarks>
/// Why: an await resumes on the thread that completed the task it awaits. <c>ConfigureAwait(false)</c> only declines to post to a captured<br/>
/// <see cref="SynchronizationContext"/>. A task completed on a thread outside the pool, such as a dedicated thread, would have the code<br/>
/// after the await run on that thread. Such a thread may end meanwhile, and Windows cancels the I/O a thread began when it ends: a database<br/>
/// read fails with a <c>SocketException</c> 995. And the thread's owner never expected to run that code at all.
///</remarks>
///<remarks>
/// How: caf returns one of the awaitables beside it, such as <see cref="TaskAwaitableResumingOnTheThreadPool"/>. A task already completed<br/>
/// goes on synchronously, on the thread the await is on. Otherwise the continuation is registered through <c>ConfigureAwait(false)</c>,<br/>
/// wrapped by <see cref="ContinuationOnTheThreadPool"/>: when the task completes, the continuation runs inline if the completing thread is a<br/>
/// thread-pool thread, and is queued to the thread pool if it isn't.
///</remarks>
static class ConfigureAwaitCE
{
   //todo:compze: a copy of Compze.Internals.SystemCE's ConfigureAwaitCE and of Compze.Threading's awaitables, which DbPool can't use: SystemCE
   //   isn't among what DbPool depends on, and Compze.Threading's caf and its awaitables' constructors are internal. A fix to either copy is a
   //   fix to the other. Once Compze.Threading offers caf publicly, use it and delete this folder (Magnus, 2026-12-05, topic
   //   5b3e4b0e1b0141da9a334a585cad5dc8).

   extension(Task @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      internal TaskAwaitableResumingOnTheThreadPool caf() => new(@this);

      ///<summary><see cref="caf(Task)"/>, with the await configured by <paramref name="options"/> as the BCL's<br/>
      /// <see cref="Task.ConfigureAwait(ConfigureAwaitOptions)"/> configures one: such as by <see cref="ConfigureAwaitOptions.SuppressThrowing"/>,<br/>
      /// by which a failed or canceled task ends the await without throwing.</summary>
      internal TaskAwaitableResumingOnTheThreadPool caf(ConfigureAwaitOptions options) => new(@this, options);
   }

   extension<TResult>(Task<TResult> @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      internal TaskAwaitableResumingOnTheThreadPool<TResult> caf() => new(@this);
   }

   ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
   internal static ValueTaskAwaitableResumingOnTheThreadPool caf(this ValueTask @this)
   {
      //rationale:violation-approved:Magnus-2026-12-05: the old extension method syntax, not an extension block as Compze's C# conventions ask,
      //   as in Compze.Internals.SystemCE's ConfigureAwaitCE (approved 2026-11-28): CA2012, which checks that a ValueTask is consumed, doesn't
      //   count a ValueTask as passed on when it is the receiver of an extension block's method.
      return new ValueTaskAwaitableResumingOnTheThreadPool(@this);
   }

   ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
   internal static ValueTaskAwaitableResumingOnTheThreadPool<TResult> caf<TResult>(this ValueTask<TResult> @this)
   {
      //rationale:violation-approved:Magnus-2026-12-05: the old extension method syntax: see the overload for ValueTask above.
      return new ValueTaskAwaitableResumingOnTheThreadPool<TResult>(@this);
   }

   extension(IAsyncDisposable @this)
   {
      ///<summary>For <c>await using</c>: the await of the disposal resumes on the thread pool without capturing the<br/>
      /// <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      internal AsyncDisposableResumingOnTheThreadPool caf() => new(@this);
   }
}
