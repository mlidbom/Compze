using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Internals.SystemCE.Tests.ThreadingCE;

///<summary><see cref="TaskCE.RunOnDedicatedThreadAsync(Action)"/> runs blocking, synchronous work on a thread of its own, and<br/>
/// refuses async work at compile time: only the part of an async lambda before its first await would run on that thread.</summary>
public class When_RunOnDedicatedThreadAsync_is_given_work
{
   const string AsyncWorkNeedsNoDedicatedThread = "pass the blocking, synchronous part; async work needs no dedicated thread";

   [XF] public async Task blocking_work_without_a_result_runs_on_a_thread_outside_the_thread_pool()
   {
      var ranOnAThreadPoolThread = true;
      await TaskCE.RunOnDedicatedThreadAsync(() => ranOnAThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread);
      ranOnAThreadPoolThread.Must().BeFalse();
   }

   [XF] public async Task blocking_work_with_a_result_runs_on_a_thread_outside_the_thread_pool_and_returns_its_result() =>
      (await TaskCE.RunOnDedicatedThreadAsync(() => Thread.CurrentThread.IsThreadPoolThread ? "on the thread pool" : "on a thread of its own"))
        .Must().Be("on a thread of its own");

   [XF] public void async_work_without_a_result_does_not_compile_and_the_error_says_why() =>
      CodeCompiledAgainstSystemCE.Compiling("await TaskCE.RunOnDedicatedThreadAsync(async () => await Task.Delay(1));")
                                 .Errors.Must().Satisfy(errors => errors.Count == 1 && errors[0].Contains(AsyncWorkNeedsNoDedicatedThread, StringComparison.Ordinal));

   [XF] public void async_work_with_a_result_does_not_compile_and_the_error_says_why() =>
      CodeCompiledAgainstSystemCE.Compiling("var result = await TaskCE.RunOnDedicatedThreadAsync(async () => { await Task.Delay(1); return 1; });")
                                 .Errors.Must().Satisfy(errors => errors.Count == 1 && errors[0].Contains(AsyncWorkNeedsNoDedicatedThread, StringComparison.Ordinal));

   [XF] public void blocking_work_compiles() =>
      CodeCompiledAgainstSystemCE.Compiling("""
                                            await TaskCE.RunOnDedicatedThreadAsync(() => Thread.Sleep(1));
                                            var result = await TaskCE.RunOnDedicatedThreadAsync(() => 1);
                                            """)
                                 .Errors.Must().BeEmpty();
}
