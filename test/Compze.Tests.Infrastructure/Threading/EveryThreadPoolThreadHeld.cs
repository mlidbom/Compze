using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE;
using Compze.Threading;
using static Compze.Contracts.Contract;
using static Compze.SystemCE.UnitStatics;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>Runs a call while every worker thread of this process's thread pool is held, so that nothing at all can run on the<br/>
/// pool meanwhile. A call that finishes needs no thread-pool thread: this is what proves a synchronous path free of the pool.<br/>
/// A merely busy pool proves nothing of the kind, it only makes a hidden wait for a pool thread slower.</summary>
///<remarks>How it holds the pool: it lowers the pool's maximum number of worker threads to the number the pool has, so that<br/>
/// the pool may add none, and blocks every one of them with a work item that waits until the call has finished. The call runs<br/>
/// meanwhile on a thread of its own. The pool's I/O completions are handled on its worker threads, so they wait too.</remarks>
///<remarks>Holding the pool stalls everything else in the process that needs it, other tests included: a test class that uses<br/>
/// it belongs to a collection whose parallelization is disabled.</remarks>
public static class EveryThreadPoolThreadHeld
{
   ///<summary>Runs <paramref name="call"/> on a thread of its own while every thread-pool thread is held, and returns what it<br/>
   /// returned, or throws what it threw. Throws a <see cref="TimeoutException"/> when it hasn't finished within<br/>
   /// <paramref name="within"/>, saying what the pool looked like then, and whether the call finished once the pool was<br/>
   /// released: if it did, it was waiting for a thread-pool thread.</summary>
   public static TResult Run<TResult>(Func<TResult> call, TimeSpan within)
   {
      CallOnAThreadOfItsOwn<TResult> running;
      string poolWhileTheCallWasLate;
      using(new PoolHold())
      {
         running = new CallOnAThreadOfItsOwn<TResult>(call);
         if(running.TryAwaitFinishing(within)) return running.Outcome();
         poolWhileTheCallWasLate = ThreadPoolCE.DescribeState();
      }

      var released = Stopwatch.StartNew();
      var whatHappenedOnceReleased = running.TryAwaitFinishing(within)
                                        ? $"It finished {released.ElapsedMilliseconds} ms after the pool was released, so it was waiting for a thread-pool thread."
                                        : $"It hadn't finished {within} after the pool was released either.";
      throw new TimeoutException($"""
                                  The call did not finish within {within} while every thread-pool thread was held.
                                  {whatHappenedOnceReleased}
                                  The thread pool when the call was late: {poolWhileTheCallWasLate}
                                  """);
   }

   ///<summary>Runs <paramref name="call"/> as <see cref="Run{TResult}"/> does, for a call that returns nothing.</summary>
   public static void Run(Action call, TimeSpan within) => Run(() =>
   {
      call();
      return unit;
   }, within);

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
         State.Assert(ThreadPool.SetMaxThreads(held, _maximumIoThreads), () => $"The pool refused {held} as its maximum number of worker threads. {ThreadPoolCE.DescribeState()}");
         State.Assert(ThreadPool.SetMinThreads(held, _minimumIoThreads), () => $"The pool refused {held} as its minimum number of worker threads. {ThreadPoolCE.DescribeState()}");

         var toBlock = ThreadsLeftToBlock(held);
         for(var index = 0; index < toBlock; index++) ThreadPool.UnsafeQueueUserWorkItem(_ => Block(), null);
         if(_monitor.TryAwait(() => _blocked == toBlock, waitTimeout: PatienceForBlockingEveryThread)) return;

         Dispose();
         throw new TimeoutException($"Only {_monitor.Read(() => _blocked)} of the pool's {toBlock} other worker threads were blocked within {PatienceForBlockingEveryThread}: something else keeps them busy. {ThreadPoolCE.DescribeState()}");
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
      bool _finished;
      TResult _result = default!;
      ExceptionDispatchInfo? _failure;

      internal CallOnAThreadOfItsOwn(Func<TResult> call) =>
         new Thread(() => Run(call)) { IsBackground = true, Name = $"{nameof(EveryThreadPoolThreadHeld)} call" }.Start();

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
         State.Assert(_finished);
         _failure?.Throw();
         return _result;
      });
   }
}
