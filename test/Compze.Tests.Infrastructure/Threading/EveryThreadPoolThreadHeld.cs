using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Compze.Internals.Contracts;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Internals.Contracts.Contract;
using static Compze.UnitStatics;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>Runs a call while every worker thread of this process's thread pool is held, so that nothing at all can run on the<br/>
/// pool meanwhile. A call that finishes needs no thread-pool thread: this is what proves a synchronous path free of the pool.<br/>
/// A merely busy pool proves nothing of the kind, it only makes a hidden wait for a pool thread slower.</summary>
///<remarks>How it holds the pool: it lowers the pool's maximum number of worker threads to the number the pool has, so that<br/>
/// the pool may add none, and blocks every one of them with a work item that waits until the call has finished. The call runs<br/>
/// meanwhile on a thread of its own.</remarks>
///<remarks>Holding the pool stalls everything else in the process that needs it, other tests included: a test class that uses<br/>
/// it belongs to a collection whose parallelization is disabled.</remarks>
public static class EveryThreadPoolThreadHeld
{
   ///<summary>How long <see cref="Run{TResult}(Func{TResult})"/> gives its call: far longer than a call that needs no thread-pool<br/>
   /// thread takes, which is milliseconds.</summary>
   public static readonly TimeSpan CallCompletionTimeout = TimeSpan.FromSeconds(10);

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, within<br/>
   /// <see cref="CallCompletionTimeout"/>.</summary>
   public static TResult Run<TResult>(Func<TResult> call) => Run(call, CallCompletionTimeout);

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, for a call that returns<br/>
   /// nothing, within <see cref="CallCompletionTimeout"/>.</summary>
   public static void Run(Action call) => Run(call, CallCompletionTimeout);

   ///<summary>Blocks the pool from a worker so the caller can release its thread while <paramref name="call"/> runs on a thread of its own.<br/>
   /// Use this after asynchronous socket setup: the test may resume on the event thread that must receive the call's reply.</summary>
   public static Task<TResult> RunAsync<TResult>(Func<TResult> call, CancellationToken cancellationToken) => Task.Run(() => Run(call), cancellationToken);

   ///<summary>Runs <paramref name="call"/> on a thread of its own while every thread-pool thread is held, and returns what it<br/>
   /// returned, or throws what it threw. Throws a <see cref="TimeoutException"/> when it hasn't finished within<br/>
   /// <paramref name="timeout"/>, saying where the call's thread waited then, what the pool looked like, and when the call<br/>
   /// finished: with the pool still held, so it was slow but needed no thread-pool thread, or only once the pool was released,<br/>
   /// so it was most likely waiting for a thread-pool thread.</summary>
   ///<remarks>Where the call's thread waited is read from a <see cref="TestProcessDump"/> written while the call was late and the<br/>
   /// pool still held. The dump is deleted once read: at about a hundred megabytes for each late call, the dumps of a run with many<br/>
   /// would swamp the folder CI uploads.</remarks>
   ///<remarks>Writing the dump freezes the process for seconds, and a wait that ended meanwhile, such as a slow file open, lets its<br/>
   /// thread go on only once the dump is written. So the pool stays held for <paramref name="timeout"/> more after the dump: a call<br/>
   /// that finishes then needed no thread-pool thread, where releasing the pool at once would make it look as if it had.</remarks>
   public static TResult Run<TResult>(Func<TResult> call, TimeSpan timeout)
   {
      RequireInlineSocketCompletionsForLinuxDatabaseServers();
      DedicatedThreadCall<TResult> running;
      string poolStateAtTimeout;
      FileInfo timeoutDump;
      string? completionBeforeRelease;
      using(new PoolHold())
      {
         running = new DedicatedThreadCall<TResult>(call);
         if(running.TryAwaitCompletion(timeout)) return running.GetResult();
         poolStateAtTimeout = ThreadPool.DescribeState();
         var dumping = Stopwatch.StartNew();
         timeoutDump = TestProcessDump.Write("a call late with every thread-pool thread held");
         var dumpDuration = dumping.Elapsed;
         var dumpWritten = Stopwatch.StartNew();
         completionBeforeRelease = running.TryAwaitCompletion(timeout)
                                                ? $"It finished {dumpWritten.ElapsedMilliseconds} ms after the dump was written, which froze the process for "
                                                + $"{dumpDuration.TotalMilliseconds:F0} ms, with every thread-pool thread still held: it needed no thread-pool thread, but was that slow."
                                                : null;
      }

      var released = Stopwatch.StartNew();
      var completionDescription = completionBeforeRelease
                       ?? (running.TryAwaitCompletion(timeout)
                              ? $"It hadn't finished {timeout} after the dump was written, with the pool still held. It finished {released.ElapsedMilliseconds} ms after the pool was released, "
                              + "so it was most likely waiting for a thread-pool thread: only a call slower still would finish so without needing one."
                              : $"It hadn't finished {timeout} after the dump was written, with the pool still held, nor {timeout} after the pool was released.");
      var blockedThreadStack = TestProcessDump.GetManagedThreadStack(timeoutDump, running.ManagedThreadId);
      timeoutDump.Delete();
      throw new TimeoutException($"""
                                  The call did not finish within {timeout} while every thread-pool thread was held.
                                  {completionDescription}
                                  Where the call's thread waited, while it was late:
                                  {blockedThreadStack}
                                  The thread pool when the call was late: {poolStateAtTimeout}
                                  """);
   }

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, for a call that returns nothing.</summary>
   public static void Run(Action call, TimeSpan timeout) => Run(() =>
   {
      call();
      return unit;
   }, timeout);

   static void RequireInlineSocketCompletionsForLinuxDatabaseServers()
   {
      if(OperatingSystem.IsLinux() && TestCasePluggableComponentsExtractor.TryExtractPluggableComponents()?.SqlLayer is SqlLayer.MsSql or SqlLayer.MySql or SqlLayer.PgSql)
         State.Assert(Environment.GetEnvironmentVariable("DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS") == "1",
                      () => "Run WithEveryThreadPoolThreadHeld server specifications in a separate test process started with DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1. " +
                            "On Linux, synchronous database I/O can otherwise wait for one of the workers this fixture holds.");
   }

   ///<summary>Every worker thread of the pool, blocked from when it is created until it is disposed.</summary>
   sealed class PoolHold : IDisposable
   {
      static readonly WaitTimeout PoolBlockTimeout = WaitTimeout.Seconds(30);

      readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
      readonly int _minimumWorkerThreads;
      readonly int _minimumIoThreads;
      readonly int _maximumWorkerThreads;
      readonly int _maximumIoThreads;
      int _blocked;
      bool _released;

      internal PoolHold()
      {
         ThreadPool.GetMinThreads(out _minimumWorkerThreads, out _minimumIoThreads);
         ThreadPool.GetMaxThreads(out _maximumWorkerThreads, out _maximumIoThreads);
         var held = Math.Max(Math.Max(Environment.ProcessorCount, _minimumWorkerThreads), ThreadPool.ThreadCount);
         State.Assert(ThreadPool.SetMaxThreads(held, _maximumIoThreads), () => $"The pool rejected {held} as its maximum number of worker threads. {ThreadPool.DescribeState()}");
         State.Assert(ThreadPool.SetMinThreads(held, _minimumIoThreads), () => $"The pool rejected {held} as its minimum number of worker threads. {ThreadPool.DescribeState()}");

         var toBlock = GetRemainingWorkerCount(held);
         for(var index = 0; index < toBlock; index++) ThreadPool.UnsafeQueueUserWorkItem(_ => Block(), null);
         if(_monitor.TryAwait(() => _blocked == toBlock, waitTimeout: PoolBlockTimeout)) return;

         Dispose();
         throw new TimeoutException($"Only {_monitor.Read(() => _blocked)} of the pool's {toBlock} other worker threads were blocked within {PoolBlockTimeout}: something else keeps them busy. {ThreadPool.DescribeState()}");
      }

      ///<summary>A thread-pool thread that creates the hold is one of the <paramref name="held"/> threads already: it waits here,<br/>
      /// and then for the call, and runs nothing else meanwhile.</summary>
      static int GetRemainingWorkerCount(int held) => Thread.CurrentThread.IsThreadPoolThread ? held - 1 : held;

      void Block()
      {
         _monitor.Update(() => { _blocked++; });
         _monitor.TryAwait(() => _released);
      }

      ///<summary>Releases the blocked threads, and gives the pool back the limits it had.</summary>
      public void Dispose()
      {
         _monitor.Update(() => { _released = true; });
         ThreadPool.SetMinThreads(_minimumWorkerThreads, _minimumIoThreads);
         ThreadPool.SetMaxThreads(_maximumWorkerThreads, _maximumIoThreads);
      }
   }

   ///<summary>A call running on a thread of its own, started when this is created, and what it returned or threw.</summary>
   sealed class DedicatedThreadCall<TResult>
   {
      readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
      readonly Thread _thread;
      bool _finished;
      TResult _result = default!;
      ExceptionDispatchInfo? _failure;

      internal DedicatedThreadCall(Func<TResult> call)
      {
         _thread = new Thread(() => Run(call)) { IsBackground = true, Name = $"{nameof(EveryThreadPoolThreadHeld)} call" };
         _thread.Start();
      }

      internal int ManagedThreadId => _thread.ManagedThreadId;

#pragma warning disable CA1031 // A thread's entry point: the failure is passed to the test, which rethrows it.
      void Run(Func<TResult> call)
      {
         try
         {
            var result = call();
            _monitor.Update(() =>
            {
               _result = result;
               _finished = true;
            });
         }
         catch(Exception failure)
         {
            _monitor.Update(() =>
            {
               _failure = ExceptionDispatchInfo.Capture(failure);
               _finished = true;
            });
         }
      }
#pragma warning restore CA1031

      internal bool TryAwaitCompletion(TimeSpan timeout) => _monitor.TryAwait(() => _finished, waitTimeout: new WaitTimeout(timeout));

      ///<summary>What the call returned, or the exception it threw, rethrown with its original stack trace.</summary>
      internal TResult GetResult() => _monitor.Read(() =>
      {
         State.Assert(_finished);
         _failure?.Throw();
         return _result;
      });
   }
}
