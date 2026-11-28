using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Tests.Benchmarks.Threading;

///<summary>What an await through <see cref="ConfigureAwaitCE"/>'s caf costs, compared with the BCL's <c>ConfigureAwait(false)</c>,<br/>
/// called directly or through an extension method, as caf was until 2026-11-28. In four situations: a task already completed;<br/>
/// a task completed on a thread-pool thread after the await suspended; one completed on a thread outside the pool; and an async<br/>
/// method that suspends, awaited from another async method.</summary>
///<remarks>Each benchmark awaits <see cref="AwaitsPerInvocation"/> times, and reports the time and memory of one await. The project is<br/>
/// compiled with runtime async, as Compze is: an await of a task-returning call through <c>ConfigureAwait(false)</c> then calls the<br/>
/// async method directly, with no task between them, while caf's awaitable is awaited as any custom awaiter.<br/>
/// In the situations where the task completes after the await suspended, each await includes creating a<br/>
/// <see cref="TaskCompletionSource"/>, calling an async method that awaits its task, completing it, and waiting for the method's task.</remarks>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory), CategoriesColumn]
public class CafBenchmarks
{
   const int AwaitsPerInvocation = 1000;

   const string ACompletedTask = "A task already completed";
   const string ATaskCompletedOnAThreadPoolThread = "A task completed on a thread-pool thread";
   const string ATaskCompletedOnAThreadOutsideThePool = "A task completed on a thread outside the pool";
   const string AnAsyncMethodThatSuspends = "An async method that suspends";

   static readonly Func<Task, Task> AwaitWithConfigureAwaitFalse = AwaitWithConfigureAwaitFalseAsync;
   static readonly Func<Task, Task> AwaitWithConfigureAwaitFalseThroughAnExtensionMethod = AwaitWithConfigureAwaitFalseThroughAnExtensionMethodAsync;
   static readonly Func<Task, Task> AwaitWithCaf = AwaitWithCafAsync;
   static readonly Func<Task, Task> AwaitAMethodThatSuspendsWithConfigureAwaitFalse = AwaitAMethodThatSuspendsWithConfigureAwaitFalseAsync;
   static readonly Func<Task, Task> AwaitAMethodThatSuspendsWithConfigureAwaitFalseThroughAnExtensionMethod = AwaitAMethodThatSuspendsWithConfigureAwaitFalseThroughAnExtensionMethodAsync;
   static readonly Func<Task, Task> AwaitAMethodThatSuspendsWithCaf = AwaitAMethodThatSuspendsWithCafAsync;

   [Benchmark(Baseline = true, OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ACompletedTask)]
   public async Task ConfigureAwait_false_on_a_completed_task()
   {
      for(var repetition = 0; repetition < AwaitsPerInvocation; repetition++) await Task.CompletedTask.ConfigureAwait(false);
   }

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ACompletedTask)]
   public async Task ConfigureAwait_false_through_an_extension_method_on_a_completed_task()
   {
      for(var repetition = 0; repetition < AwaitsPerInvocation; repetition++) await Task.CompletedTask.ConfigureAwaitFalse();
   }

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ACompletedTask)]
   public async Task caf_on_a_completed_task()
   {
      for(var repetition = 0; repetition < AwaitsPerInvocation; repetition++) await Task.CompletedTask.caf();
   }

   [Benchmark(Baseline = true, OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadPoolThread)]
   public Task ConfigureAwait_false_on_a_task_completed_on_a_thread_pool_thread() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithConfigureAwaitFalse));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadPoolThread)]
   public Task ConfigureAwait_false_through_an_extension_method_on_a_task_completed_on_a_thread_pool_thread() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithConfigureAwaitFalseThroughAnExtensionMethod));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadPoolThread)]
   public Task caf_on_a_task_completed_on_a_thread_pool_thread() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithCaf));

   [Benchmark(Baseline = true, OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadOutsideThePool)]
   public void ConfigureAwait_false_on_a_task_completed_on_a_thread_outside_the_pool() =>
      OnThisThreadOutsideThePool(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithConfigureAwaitFalse));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadOutsideThePool)]
   public void ConfigureAwait_false_through_an_extension_method_on_a_task_completed_on_a_thread_outside_the_pool() =>
      OnThisThreadOutsideThePool(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithConfigureAwaitFalseThroughAnExtensionMethod));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(ATaskCompletedOnAThreadOutsideThePool)]
   public void caf_on_a_task_completed_on_a_thread_outside_the_pool() =>
      OnThisThreadOutsideThePool(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitWithCaf));

   [Benchmark(Baseline = true, OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(AnAsyncMethodThatSuspends)]
   public Task ConfigureAwait_false_on_an_async_method_that_suspends() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitAMethodThatSuspendsWithConfigureAwaitFalse));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(AnAsyncMethodThatSuspends)]
   public Task ConfigureAwait_false_through_an_extension_method_on_an_async_method_that_suspends() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitAMethodThatSuspendsWithConfigureAwaitFalseThroughAnExtensionMethod));

   [Benchmark(OperationsPerInvoke = AwaitsPerInvocation), BenchmarkCategory(AnAsyncMethodThatSuspends)]
   public Task caf_on_an_async_method_that_suspends() =>
      OnAThreadPoolThread(() => AwaitTasksCompletedAfterTheAwaitSuspended(AwaitAMethodThatSuspendsWithCaf));

   ///<summary>Calls <paramref name="awaitTheTask"/> with a task that isn't completed yet, so that its await suspends, then completes<br/>
   /// the task on this thread, and waits until the await has gone on and the call's task has completed.</summary>
   static void AwaitTasksCompletedAfterTheAwaitSuspended(Func<Task, Task> awaitTheTask)
   {
      for(var repetition = 0; repetition < AwaitsPerInvocation; repetition++)
      {
         var completion = new TaskCompletionSource();
         var awaiting = awaitTheTask(completion.Task);
         completion.SetResult();
#pragma warning disable VSTHRD002 // Waiting on this thread keeps every await of the loop starting, and its task completing, on this thread, which the situation measured needs.
         awaiting.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
      }
   }

   static Task OnAThreadPoolThread(Action action) => Task.Run(action);

   static void OnThisThreadOutsideThePool(Action action)
   {
      if(Thread.CurrentThread.IsThreadPoolThread) throw new InvalidOperationException("This benchmark must run on a thread outside the thread pool.");
      action();
   }

   static async Task AwaitWithConfigureAwaitFalseAsync(Task task) => await task.ConfigureAwait(false);
   static async Task AwaitWithConfigureAwaitFalseThroughAnExtensionMethodAsync(Task task) => await task.ConfigureAwaitFalse();
   static async Task AwaitWithCafAsync(Task task) => await task.caf();

   static async Task AwaitAMethodThatSuspendsWithConfigureAwaitFalseAsync(Task task) => await AwaitWithConfigureAwaitFalseAsync(task).ConfigureAwait(false);
   static async Task AwaitAMethodThatSuspendsWithConfigureAwaitFalseThroughAnExtensionMethodAsync(Task task) => await AwaitWithConfigureAwaitFalseAsync(task).ConfigureAwaitFalse();
   static async Task AwaitAMethodThatSuspendsWithCafAsync(Task task) => await AwaitWithConfigureAwaitFalseAsync(task).caf();
}

///<summary>The BCL's <c>ConfigureAwait(false)</c> through an extension method, as <see cref="ConfigureAwaitCE"/>'s caf was until 2026-11-28.</summary>
static class ConfigureAwaitFalseThroughAnExtensionMethod
{
   extension(Task @this)
   {
      internal ConfiguredTaskAwaitable ConfigureAwaitFalse() => @this.ConfigureAwait(continueOnCapturedContext: false);
   }
}
