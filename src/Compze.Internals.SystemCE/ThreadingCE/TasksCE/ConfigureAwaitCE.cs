using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE.ThreadingCE.TasksCE;

///<summary>
/// <c>caf()</c>, which Compze's library code applies to every await: the await doesn't capture the <see cref="SynchronizationContext"/>,<br/>
/// as with <c>ConfigureAwait(false)</c>, and the code after it resumes on the thread pool, unless the awaited task was completed on a<br/>
/// thread-pool thread, where it goes on as with <c>ConfigureAwait(false)</c>.
///</summary>
///<remarks>
/// <para>
/// Why: an await resumes on the thread that completed the task it awaits. <c>ConfigureAwait(false)</c> only declines to post to a<br/>
/// captured <see cref="SynchronizationContext"/>. A task completed on a thread outside the pool, such as the thread that<br/>
/// <see cref="TaskCE.RunOnDedicatedThreadAsync(Action)"/> starts, or one that a handler runs blocking work on, would have the code after<br/>
/// the await run on that thread. Such a thread may end meanwhile, and Windows cancels the I/O a thread began when it ends: a database<br/>
/// read fails with a <c>SocketException</c> 995. And the thread's owner never expected to run that code at all.
/// <c>ConfigureAwaitOptions.ForceYielding</c> doesn't help: it acts only on a task already completed when it is awaited.
/// </para>
/// <para>
/// How: caf returns one of Compze.Threading's awaitables, such as <see cref="TaskAwaitableResumingOnTheThreadPool"/>. A task already<br/>
/// completed goes on synchronously, on the thread the await is on. Otherwise the continuation is registered through<br/>
/// <c>ConfigureAwait(false)</c>, wrapped: when the task completes, the continuation runs inline if the completing thread is a thread-pool<br/>
/// thread, and is queued to the thread pool if it isn't. Under runtime async the runtime awaits caf's awaitable as any custom awaiter,<br/>
/// through <c>AsyncHelpers.UnsafeAwaitAwaiter</c>.
/// </para>
/// <para>
/// What it costs an await, compared with caf as it was until 2026-11-28, the BCL's <c>ConfigureAwait(false)</c> through an extension<br/>
/// method. Measured that day with BenchmarkDotNet, under runtime async on .NET 11.0.0, on an AMD Ryzen 9 9950X3D: <c>CafBenchmarks</c> in<br/>
/// test/Compze.Tests.Benchmarks measures again. Where the task completes after the await suspended, the times include creating a<br/>
/// <see cref="TaskCompletionSource"/>, calling the async method that awaits its task, and completing it: what differs is caf's cost.<br/>
/// - A task already completed: 0.38 ns instead of 0.21 ns. Nothing allocated, either way.<br/>
/// - A task that a thread-pool thread completes: 103 to 110 ns instead of 92 ns, and 368 bytes allocated instead of 264: the wrapped<br/>
///   continuation, and caf's awaiter, which the runtime boxes.<br/>
/// - An async method that suspends: 158 ns instead of 154 ns, and 544 bytes instead of 512.<br/>
/// - A task that a thread outside the pool completes: 494 ns instead of 78 ns until the code after the await has run, and 400 bytes<br/>
///   instead of 264: the hop to a thread-pool thread, which is what caf is for.<br/>
/// Either caf costs an await of an async method that suspends about 50 ns and 200 bytes more than <c>ConfigureAwait(false)</c> written<br/>
/// at the await, which measured 102 ns and 312 bytes: under runtime async, an await of a call through <c>ConfigureAwait(false)</c> calls<br/>
/// the async method directly, with no task between them, and a method between the call and the await prevents that.
/// </para>
/// <para>
/// Named caf, for ConfigureAwait(false), to signal that it patches a missing language feature rather than extends a type, and because<br/>
/// code reads easier and faster with it.
/// </para>
///</remarks>
public static class ConfigureAwaitCE
{
   //refactor: Compze.DbPool keeps a copy of caf and of Compze.Threading's awaitables, in Compze.DbPool._internal.Tasks, since it doesn't
   //   depend on Compze.Internals.SystemCE, and Compze.Threading's caf is internal: a fix here is a fix there. Once Compze.Threading offers caf
   //   publicly, DbPool's copy goes.

   extension(Task @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      public TaskAwaitableResumingOnTheThreadPool caf() => new(@this);

      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>, the await configured by<br/>
      /// <paramref name="options"/> as the BCL's <see cref="Task.ConfigureAwait(ConfigureAwaitOptions)"/> configures one: such as by<br/>
      /// <see cref="ConfigureAwaitOptions.SuppressThrowing"/>, by which a failed or canceled task ends the await without throwing. Any<br/>
      /// option but <see cref="ConfigureAwaitOptions.ContinueOnCapturedContext"/>, which would contradict resuming on the thread pool,<br/>
      /// and throws an <see cref="ArgumentException"/>. See <see cref="ConfigureAwaitCE"/>.</summary>
      public TaskAwaitableResumingOnTheThreadPool caf(ConfigureAwaitOptions options) => new(@this, options);
   }

   extension<TResult>(Task<TResult> @this)
   {
      ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      public TaskAwaitableResumingOnTheThreadPool<TResult> caf() => new(@this);
   }

   ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
   public static ValueTaskAwaitableResumingOnTheThreadPool caf(this ValueTask @this)
   {
      //rationale:violation-approved:Magnus-2026-11-28: the old extension method syntax, not an extension block as Compze's C# conventions
      //   ask: CA2012, which checks that a ValueTask is consumed, doesn't count a ValueTask as passed on when it is the receiver of an
      //   extension block's method. As an extension block, this and the overload below drew 136 CA2012 warnings, one for each await such
      //   as await connection.DisposeAsync().caf() (.NET SDK 11.0.100, 2026-11-28).
      return new ValueTaskAwaitableResumingOnTheThreadPool(@this);
   }

   ///<summary>Awaited, resumes on the thread pool without capturing the <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
   public static ValueTaskAwaitableResumingOnTheThreadPool<TResult> caf<TResult>(this ValueTask<TResult> @this)
   {
      //rationale:violation-approved:Magnus-2026-11-28: the old extension method syntax: see the overload for ValueTask above.
      return new ValueTaskAwaitableResumingOnTheThreadPool<TResult>(@this);
   }

   extension(IAsyncDisposable @this)
   {
      ///<summary>For <c>await using</c>: the await of the disposal resumes on the thread pool without capturing the<br/>
      /// <see cref="SynchronizationContext"/>: see <see cref="ConfigureAwaitCE"/>.</summary>
      public AsyncDisposableResumingOnTheThreadPool caf() => new(@this);
   }
}
