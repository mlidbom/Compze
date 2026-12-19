using System.Diagnostics;
using Compze.Contracts;
using Compze.Threading;
using static Compze.Contracts.Contract;

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>Runs a call while every worker thread of this process's thread pool is held, so that nothing at all can run on the<br/>
/// pool meanwhile. A call that finishes needs no thread-pool thread: this is what proves a synchronous path free of the pool.<br/>
/// A merely busy pool proves nothing of the kind, it only makes a hidden wait for a pool thread slower.</summary>
///<remarks>How it holds the pool: it lowers the pool's maximum number of worker threads to the number the pool has, so that<br/>
/// the pool may add none, and blocks every one of them with a work item that waits until the call has finished. The call runs<br/>
/// meanwhile on a thread of its own.</remarks>
///<remarks>Holding the pool stalls everything else in the process that needs it, other tests included: a test class that uses<br/>
/// it belongs to a collection whose parallelization is disabled.</remarks>
static class EveryThreadPoolThreadHeld
{
   //todo: Compze's Compze.Tests.Infrastructure has the original, which also dumps the process when a call is late and says where its
   //   thread waited. A copy here keeps Compze.Sql's specifications free of Compze's test infrastructure. Bring the dump over if a
   //   late call here ever needs it.

   ///<summary>How long <see cref="Run{TResult}"/> gives its call: far longer than a call that needs no thread-pool thread takes, which is<br/>
   /// milliseconds.</summary>
   static readonly TimeSpan PatienceForACallThatNeedsNoPoolThread = TimeSpan.FromSeconds(10);

   ///<summary>Runs <paramref name="call"/> on a thread of its own while every thread-pool thread is held, and returns what it returned,<br/>
   /// or throws what it threw. Throws a <see cref="TimeoutException"/> when it hasn't finished within<br/>
   /// <see cref="PatienceForACallThatNeedsNoPoolThread"/>, saying what the pool looked like then, and whether the call finished once the<br/>
   /// pool was released, in which case it was most likely waiting for a thread-pool thread.</summary>
   internal static TResult Run<TResult>(Func<TResult> call)
   {
      CallOnAThreadOfItsOwn<TResult> running;
      string poolWhileTheCallWasLate;
      using(new PoolHold())
      {
         running = new CallOnAThreadOfItsOwn<TResult>(call);
         if(running.TryAwaitFinishing(PatienceForACallThatNeedsNoPoolThread)) return running.Outcome();
         poolWhileTheCallWasLate = ThreadPool.DescribeState();
      }

      var released = Stopwatch.StartNew();
      var howItFinished = running.TryAwaitFinishing(PatienceForACallThatNeedsNoPoolThread)
                             ? $"It finished {released.ElapsedMilliseconds} ms after the pool was released, so it was most likely waiting for a thread-pool thread."
                             : $"It hadn't finished {PatienceForACallThatNeedsNoPoolThread} after the pool was released either.";
      throw new TimeoutException($"""
                                  The call did not finish within {PatienceForACallThatNeedsNoPoolThread} while every thread-pool thread was held.
                                  {howItFinished}
                                  The thread pool when the call was late: {poolWhileTheCallWasLate}
                                  """);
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
         State.Assert(ThreadPool.SetMaxThreads(held, _maximumIoThreads), () => $"The pool refused {held} as its maximum number of worker threads. {ThreadPool.DescribeState()}");
         State.Assert(ThreadPool.SetMinThreads(held, _minimumIoThreads), () => $"The pool refused {held} as its minimum number of worker threads. {ThreadPool.DescribeState()}");

         var toBlock = ThreadsLeftToBlock(held);
         for(var index = 0; index < toBlock; index++) ThreadPool.UnsafeQueueUserWorkItem(_ => Block(), null);
         if(_monitor.TryAwait(() => _blocked == toBlock, waitTimeout: PatienceForBlockingEveryThread)) return;

         Dispose();
         throw new TimeoutException($"Only {_monitor.Read(() => _blocked)} of the pool's {toBlock} other worker threads were blocked within {PatienceForBlockingEveryThread}: something else keeps them busy. {ThreadPool.DescribeState()}");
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
}
