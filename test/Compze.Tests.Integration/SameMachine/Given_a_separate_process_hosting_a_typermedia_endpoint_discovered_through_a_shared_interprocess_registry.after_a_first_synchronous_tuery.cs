using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.SameMachine;

public partial class Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
{
   ///<summary>A synchronous remote call needs no thread-pool thread: it is sent, answered and finished on the calling thread. The<br/>
   /// endpoint host process, in a process of its own, serves it on its own pool.</summary>
   ///<remarks>The first call, made while the pool is free, waits out the discovery of the endpoint host process, which is the<br/>
   /// router's background work, on the pool. Over HTTP it also opens the connection the synchronous calls use, which .NET opens<br/>
   /// on the pool too: see <c>dev_docs/WIP/synchronous-remote-calls-without-the-thread-pool.md</c> in Compze.Tessaging.</remarks>
   public abstract class after_a_first_synchronous_tuery : Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
   {
      private protected IRemotableTypermediaNavigator Navigator { get; private set; } = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Navigator = _specificationEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>());
         MakeTheFirstSynchronousCall();
      }

      ///<summary>Synchronous, not its asynchronous form, since over HTTP synchronous calls have connections of their own, which<br/>
      /// this call opens while the pool is still free.</summary>
      void MakeTheFirstSynchronousCall() => Navigator.Get(new TueryAskedByTheSpecificationProcess());

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_of_this_process_is_held : after_a_first_synchronous_tuery
      {
         ///<summary>Far longer than a call that needs no pool thread takes, which is milliseconds.</summary>
         static readonly TimeSpan PatienceForACallThatNeedsNoPoolThread = TimeSpan.FromSeconds(10);

         readonly CancellationTokenSource _callersCancellation = new();

         protected override void DisposeInternal()
         {
            _callersCancellation.Dispose();
            base.DisposeInternal();
         }

         [PCT] public void a_synchronous_Get_is_answered_there() =>
            EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryAskedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread)
                                     .AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

         [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_returns_the_result_of_its_execution_there() =>
            EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new TommandWithAResultPostedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread)
                                     .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

         [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_returns_once_it_has_executed_there() =>
            EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new VoidTommandPostedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread);

         [PCT] public void a_synchronous_navigation_that_gets_a_tuery_then_posts_a_tommand_returns_the_tommands_result() =>
            EveryThreadPoolThreadHeld.Run(() => NavigationSpecification.Get(new TueryAskedByTheSpecificationProcess())
                                                                       .Post(_ => new TommandWithAResultPostedByTheSpecificationProcess())
                                                                       .NavigateOn(Navigator),
                                          PatienceForACallThatNeedsNoPoolThread)
                                     .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

         [PCT] public void a_synchronous_Get_whose_deadline_passes_while_its_handler_runs_throws_TessageOutcomeUnknownException() =>
            Invoking(() => EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), deadline: RemoteCallDeadline.Seconds(1)),
                                                         PatienceForACallThatNeedsNoPoolThread))
              .Must().Throw<TessageOutcomeUnknownException>();

         [PCT] public void a_synchronous_Get_its_caller_cancels_while_its_handler_runs_throws_RemoteCallCanceledException_saying_it_may_have_executed() =>
            Invoking(() => EveryThreadPoolThreadHeld.Run(() =>
                                                         {
                                                            CancelTheCallersTokenFromAnotherThreadAfter(TimeSpan.FromSeconds(1));
                                                            return Navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), _callersCancellation.Token);
                                                         },
                                                         PatienceForACallThatNeedsNoPoolThread))
              .Must().Throw<RemoteCallCanceledException>()
              .Which.MayHaveExecuted.Must().BeTrue();

         ///<summary>A caller's cancel comes from a thread of its own: a timer, such as <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>'s,<br/>
         /// would run on the held pool, and never.</summary>
         void CancelTheCallersTokenFromAnotherThreadAfter(TimeSpan delay) =>
            new Thread(() =>
            {
               Thread.Sleep(delay);
               _callersCancellation.Cancel();
            }) { IsBackground = true, Name = "The caller's cancel" }.Start();
      }

      ///<summary>What stalled the DbPool service's synchronous reservations in CI: more synchronous calls at once than the pool has<br/>
      /// threads, each made from a pool thread, which it blocks until it returns. While a reply needed a pool thread to be read,<br/>
      /// every reply waited for the pool to add threads for all the calls queued ahead of it, about one every second.</summary>
      ///<remarks>The pool's minimum is lowered to the processor count meanwhile, so that it adds no threads at once.</remarks>
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class when_four_times_as_many_synchronous_tueries_as_the_thread_pool_has_threads_are_made_from_it_at_once : after_a_first_synchronous_tuery
      {
         static readonly WaitTimeout PatienceForThemAll = WaitTimeout.Seconds(60);

         readonly ConcurrentBag<string> _answeredBy = [];
         readonly ConcurrentBag<Exception> _failures = [];
         readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
         int _tueries;
         int _finished;
         TimeSpan _timeTakenToAnswerThemAll;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            MakeTheTueriesFromThePoolAtOnce();
         }

         void MakeTheTueriesFromThePoolAtOnce()
         {
            ThreadPool.GetMinThreads(out var minimumWorkerThreads, out var minimumIoThreads);
            ThreadPool.SetMinThreads(Environment.ProcessorCount, minimumIoThreads);
            try
            {
               _tueries = 4 * Math.Max(ThreadPool.ThreadCount, Environment.ProcessorCount);
               var stopwatch = Stopwatch.StartNew();
               for(var index = 0; index < _tueries; index++)
                  ThreadPool.UnsafeQueueUserWorkItem(_ => MakeOneTuery(), null);
               _monitor.TryAwait(() => _finished == _tueries, waitTimeout: PatienceForThemAll);
               _timeTakenToAnswerThemAll = stopwatch.Elapsed;
            }
            finally { ThreadPool.SetMinThreads(minimumWorkerThreads, minimumIoThreads); }
         }

#pragma warning disable CA1031 // The failure is what the specification asserts on.
         void MakeOneTuery()
         {
            try { _answeredBy.Add(Navigator.Get(new TueryAskedByTheSpecificationProcess()).AnsweredBy); }
            catch(Exception failure) { _failures.Add(failure); }
            finally { _monitor.Update(() => { _finished++; }); }
         }
#pragma warning restore CA1031

         [PCT] public void none_fails() => _failures.Must().HaveCount(0);
         [PCT] public void every_one_is_answered_there() => _answeredBy.Must().Satisfy(answers => answers.Count == _tueries && answers.All(it => it == EndpointHostProcessEndpointIdentity.Name));
         [PCT] public void they_are_all_answered_within_ten_seconds() => _timeTakenToAnswerThemAll.Must().BeLessThan(TimeSpan.FromSeconds(10));
      }
   }
}
