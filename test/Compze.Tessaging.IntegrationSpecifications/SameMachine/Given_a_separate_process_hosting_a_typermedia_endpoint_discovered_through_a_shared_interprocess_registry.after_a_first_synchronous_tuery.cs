using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

public partial class Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
{
   ///<summary>The calling thread sends the request and reads the response without using a thread-pool thread.<br/>
   /// The endpoint host process serves the request on its own pool.</summary>
   ///<remarks>The first call, made while the pool is free, waits out the discovery of the endpoint host process, which is the<br/>
   /// router's background work, on the pool.</remarks>
   public abstract class after_a_first_synchronous_tuery : Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
   {
      private protected IRemotableTypermediaNavigator Navigator { get; private set; } = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Navigator = _specificationEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>());
         RunInitialSynchronousTuery();
      }

      void RunInitialSynchronousTuery() => Navigator.Get(new HostEndpointIdentityTuery());

      ///<summary>What stalled the DbPool service's synchronous reservations in CI: more synchronous calls at once than the pool has<br/>
      /// threads, each made from a pool thread, which it blocks until it returns. While a reply needed a pool thread to be read,<br/>
      /// every reply waited for the pool to add threads for all the calls queued ahead of it, about one every second.</summary>
      ///<remarks>The pool's minimum is lowered to the processor count meanwhile, so that it adds no threads at once.</remarks>
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class when_four_times_as_many_synchronous_tueries_as_the_thread_pool_has_threads_are_made_from_it_at_once : after_a_first_synchronous_tuery
      {
         static readonly WaitTimeout BatchTimeout = WaitTimeout.Seconds(60);

         readonly ConcurrentBag<string> _responders = [];
         readonly ConcurrentBag<Exception> _failures = [];
         readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
         int _tueries;
         int _finished;
         TimeSpan _totalResponseTime;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RunConcurrentTueriesOnThreadPool();
         }

         void RunConcurrentTueriesOnThreadPool()
         {
            ThreadPool.GetMinThreads(out var minimumWorkerThreads, out var minimumIoThreads);
            ThreadPool.SetMinThreads(Environment.ProcessorCount, minimumIoThreads);
            try
            {
               _tueries = 4 * Math.Max(ThreadPool.ThreadCount, Environment.ProcessorCount);
               var stopwatch = Stopwatch.StartNew();
               for(var index = 0; index < _tueries; index++)
                  ThreadPool.UnsafeQueueUserWorkItem(_ => RunTuery(), null);
               _monitor.TryAwait(() => _finished == _tueries, waitTimeout: BatchTimeout);
               _totalResponseTime = stopwatch.Elapsed;
            }
            finally { ThreadPool.SetMinThreads(minimumWorkerThreads, minimumIoThreads); }
         }

#pragma warning disable CA1031 // The failure is what the specification asserts on.
         void RunTuery()
         {
            try { _responders.Add(Navigator.Get(new HostEndpointIdentityTuery()).AnsweredBy); }
            catch(Exception failure) { _failures.Add(failure); }
            finally { _monitor.Update(() => { _finished++; }); }
         }
#pragma warning restore CA1031

         [PCT] public void none_fails() => _failures.Must().HaveCount(0);
         [PCT] public void every_response_comes_from_the_host_process() => _responders.Must().Satisfy(responders => responders.Count == _tueries && responders.All(it => it == EndpointHostProcessEndpointIdentity.Name));
         [PCT] public void all_responses_arrive_within_ten_seconds() => _totalResponseTime.Must().BeLessThan(TimeSpan.FromSeconds(10));
      }
   }
}
