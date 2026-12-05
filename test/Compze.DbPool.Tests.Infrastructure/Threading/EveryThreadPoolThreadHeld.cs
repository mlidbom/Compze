using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Compze.DbPool.Tests.Infrastructure.Diagnostics;
using Compze.DbPool.Tests.Infrastructure.Matrix;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.DbPool.Tests.Infrastructure.Threading;

///<summary>Runs a call while every worker thread of this process's thread pool is held, so that nothing at all can run on the<br/>
/// pool meanwhile. A call that finishes needs no thread-pool thread: this is what proves a synchronous path free of the pool.<br/>
/// A merely busy pool proves nothing of the kind, it only makes a hidden wait for a pool thread slower.</summary>
///<remarks>How it holds the pool: it lowers the pool's maximum number of worker threads to the number the pool has, so that<br/>
/// the pool may add none, and blocks every one of them with a work item that waits until the call has finished. The call runs<br/>
/// meanwhile on a thread of its own.</remarks>
///<remarks>Holding the pool stalls everything else in the process that needs it, other tests included: a test class that uses<br/>
/// it belongs to a collection whose parallelization is disabled. A <see cref="PCTAttribute"/> specification alone may use it: on Linux it<br/>
/// requires inline socket completions of a specification on a server's SQL layer.</remarks>
public static class EveryThreadPoolThreadHeld
{
   ///<summary>How long <see cref="Run{TResult}(Func{TResult})"/> gives its call: far longer than a call that needs no thread-pool<br/>
   /// thread takes, which is milliseconds.</summary>
   public static readonly TimeSpan PatienceForACallThatNeedsNoPoolThread = TimeSpan.FromSeconds(10);

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, within<br/>
   /// <see cref="PatienceForACallThatNeedsNoPoolThread"/>.</summary>
   public static TResult Run<TResult>(Func<TResult> call) => Run(call, PatienceForACallThatNeedsNoPoolThread);

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, for a call that returns<br/>
   /// nothing, within <see cref="PatienceForACallThatNeedsNoPoolThread"/>.</summary>
   public static void Run(Action call) => Run(call, PatienceForACallThatNeedsNoPoolThread);

   ///<summary>Hands the hold to a worker so the caller can release its thread while <paramref name="call"/> runs on a thread of its own.<br/>
   /// Use this after asynchronous socket setup: the test may resume on the event thread that must receive the call's reply.</summary>
   public static Task<TResult> RunAsync<TResult>(Func<TResult> call, CancellationToken cancellationToken) => Task.Run(() => Run(call), cancellationToken);

   ///<summary>Runs <paramref name="call"/> on a thread of its own while every thread-pool thread is held, and returns what it<br/>
   /// returned, or throws what it threw. Throws a <see cref="TimeoutException"/> when it hasn't finished within<br/>
   /// <paramref name="within"/>, saying where the call's thread waited then, what the pool looked like, and whether the call<br/>
   /// finished once the pool was released: if it did, it was waiting for a thread-pool thread.</summary>
   ///<remarks>Where the call's thread waited is read from a <see cref="TestProcessDump"/> written while the call was late and the<br/>
   /// pool still held. The dump is deleted once read: at about a hundred megabytes for each late call, the dumps of a run with many<br/>
   /// would swamp the folder CI uploads.</remarks>
   public static TResult Run<TResult>(Func<TResult> call, TimeSpan within)
   {
      RequireInlineSocketCompletionsForLinuxDatabaseServers();
      CallOnAThreadOfItsOwn<TResult> running;
      string poolWhileTheCallWasLate;
      FileInfo dumpWhileTheCallWasLate;
      using(new PoolHold())
      {
         running = new CallOnAThreadOfItsOwn<TResult>(call);
         if(running.TryAwaitFinishing(within)) return running.Outcome();
         poolWhileTheCallWasLate = DescribeTheThreadPool();
         dumpWhileTheCallWasLate = TestProcessDump.Write("a call late with every thread-pool thread held");
      }

      var released = Stopwatch.StartNew();
      var whatHappenedOnceReleased = running.TryAwaitFinishing(within)
                                        ? $"It finished {released.ElapsedMilliseconds} ms after the pool was released, so it was waiting for a thread-pool thread."
                                        : $"It hadn't finished {within} after the pool was released either.";
      var whereTheCallWaited = TestProcessDump.ManagedStackOfTheThreadIn(dumpWhileTheCallWasLate, running.ManagedThreadId);
      dumpWhileTheCallWasLate.Delete();
      throw new TimeoutException($"""
                                  The call did not finish within {within} while every thread-pool thread was held.
                                  {whatHappenedOnceReleased}
                                  Where the call's thread waited, while it was late:
                                  {whereTheCallWaited}
                                  The thread pool when the call was late: {poolWhileTheCallWasLate}
                                  """);
   }

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}(Func{TResult}, TimeSpan)"/> does, for a call that returns nothing.</summary>
   public static void Run(Action call, TimeSpan within) => Run(() =>
   {
      call();
      return true;
   }, within);

   static void RequireInlineSocketCompletionsForLinuxDatabaseServers()
   {
      if(OperatingSystem.IsLinux() && RunsOnADatabaseServer && !SocketsCompleteInline)
         throw new InvalidOperationException("Run WithEveryThreadPoolThreadHeld server specifications in a separate test process started with DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1. " +
                                             "On Linux, synchronous database I/O can otherwise wait for one of the workers this fixture holds.");
   }

   static bool RunsOnADatabaseServer => TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.MySql or SqlLayer.PgSql;

   static bool SocketsCompleteInline => Environment.GetEnvironmentVariable("DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS") == "1";

   ///<summary>The thread pool's threads, work items and limits, for a failure's message.</summary>
   static string DescribeTheThreadPool()
   {
      ThreadPool.GetMinThreads(out var minimumWorkerThreads, out _);
      ThreadPool.GetAvailableThreads(out var freeWorkerThreads, out var freeIoThreads);
      ThreadPool.GetMaxThreads(out var maximumWorkerThreads, out var maximumIoThreads);
      return $"{ThreadPool.ThreadCount} threads, {ThreadPool.PendingWorkItemCount} pending work items, {ThreadPool.CompletedWorkItemCount} completed work items; "
           + $"worker threads: minimum {minimumWorkerThreads}, maximum {maximumWorkerThreads}, free {freeWorkerThreads}; "
           + $"IO threads: maximum {maximumIoThreads}, free {freeIoThreads}; processor count {Environment.ProcessorCount}";
   }

   ///<summary>Every worker thread of the pool, blocked from when it is created until it is disposed.</summary>
   sealed class PoolHold : IDisposable
   {
      static readonly WaitTimeout PatienceForBlockingEveryThread = WaitTimeout.Seconds(30);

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
         if(!ThreadPool.SetMaxThreads(held, _maximumIoThreads)) throw new InvalidOperationException($"The pool refused {held} as its maximum number of worker threads. {DescribeTheThreadPool()}");
         if(!ThreadPool.SetMinThreads(held, _minimumIoThreads)) throw new InvalidOperationException($"The pool refused {held} as its minimum number of worker threads. {DescribeTheThreadPool()}");

         var toBlock = ThreadsLeftToBlock(held);
         for(var index = 0; index < toBlock; index++) ThreadPool.UnsafeQueueUserWorkItem(_ => Block(), null);
         if(_monitor.TryAwait(() => _blocked == toBlock, waitTimeout: PatienceForBlockingEveryThread)) return;

         Dispose();
         throw new TimeoutException($"Only {_monitor.Read(() => _blocked)} of the pool's {toBlock} other worker threads were blocked within {PatienceForBlockingEveryThread}: something else keeps them busy. {DescribeTheThreadPool()}");
      }

      ///<summary>A thread-pool thread that creates the hold is one of the <paramref name="held"/> threads already: it waits here,<br/>
      /// and then for the call, and runs nothing else meanwhile.</summary>
      static int ThreadsLeftToBlock(int held) => Thread.CurrentThread.IsThreadPoolThread ? held - 1 : held;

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
   sealed class CallOnAThreadOfItsOwn<TResult>
   {
      readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
      readonly Thread _thread;
      bool _finished;
      TResult _result = default!;
      ExceptionDispatchInfo? _failure;

      internal CallOnAThreadOfItsOwn(Func<TResult> call)
      {
         _thread = new Thread(() => Run(call)) { IsBackground = true, Name = $"{nameof(EveryThreadPoolThreadHeld)} call" };
         _thread.Start();
      }

      internal int ManagedThreadId => _thread.ManagedThreadId;

#pragma warning disable CA1031 // A thread's entry point: the failure is handed to the test, which rethrows it.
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

      internal bool TryAwaitFinishing(TimeSpan patience) => _monitor.TryAwait(() => _finished, waitTimeout: new WaitTimeout(patience));

      ///<summary>What the call returned, or the exception it threw, rethrown with its original stack trace.</summary>
      internal TResult Outcome() => _monitor.Read(() =>
      {
         if(!_finished) throw new InvalidOperationException("The call hasn't finished.");
         _failure?.Throw();
         return _result;
      });
   }
}
