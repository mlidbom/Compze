using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.SameMachine;

public partial class Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
{
   ///<summary>A synchronous remote call needs no thread-pool thread: with every thread of this process's pool held, it is sent,<br/>
   /// answered and finished on the calling thread. The endpoint host process, in a process of its own, serves it on its own pool.</summary>
   ///<remarks>The first call, made before the pool is held, waits out the discovery of the endpoint host process, which is the<br/>
   /// router's background work, on the pool. Over HTTP it also opens the connection the synchronous calls use, which .NET opens<br/>
   /// on the pool too: see <c>dev_docs/WIP/synchronous-remote-calls-without-the-thread-pool.md</c> in Compze.Tessaging.</remarks>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class after_a_first_synchronous_tuery_while_every_thread_pool_thread_of_this_process_is_held : Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
   {
      ///<summary>Far longer than a call that needs no pool thread takes, which is milliseconds.</summary>
      static readonly TimeSpan PatienceForACallThatNeedsNoPoolThread = TimeSpan.FromSeconds(10);

      readonly CancellationTokenSource _callersCancellation = new();
      IRemotableTypermediaNavigator _navigator = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _navigator = _specificationEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>());
         MakeTheFirstSynchronousCall();
      }

      ///<summary>Synchronous, not its asynchronous form, since over HTTP synchronous calls have connections of their own, which<br/>
      /// this call opens while the pool is still free.</summary>
      void MakeTheFirstSynchronousCall() => _navigator.Get(new TueryAskedByTheSpecificationProcess());

      protected override void DisposeInternal()
      {
         _callersCancellation.Dispose();
         base.DisposeInternal();
      }

      [PCT] public void a_synchronous_Get_is_answered_there() =>
         EveryThreadPoolThreadHeld.Run(() => _navigator.Get(new TueryAskedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread)
                                  .AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

      [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_returns_the_result_of_its_execution_there() =>
         EveryThreadPoolThreadHeld.Run(() => _navigator.Post(new TommandWithAResultPostedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread)
                                  .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

      [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_returns_once_it_has_executed_there() =>
         EveryThreadPoolThreadHeld.Run(() => _navigator.Post(new VoidTommandPostedByTheSpecificationProcess()), PatienceForACallThatNeedsNoPoolThread);

      [PCT] public void a_synchronous_navigation_that_gets_a_tuery_then_posts_a_tommand_returns_the_tommands_result() =>
         EveryThreadPoolThreadHeld.Run(() => NavigationSpecification.Get(new TueryAskedByTheSpecificationProcess())
                                                                    .Post(_ => new TommandWithAResultPostedByTheSpecificationProcess())
                                                                    .NavigateOn(_navigator),
                                       PatienceForACallThatNeedsNoPoolThread)
                                  .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

      [PCT] public void a_synchronous_Get_whose_deadline_passes_while_its_handler_runs_throws_TessageOutcomeUnknownException() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() => _navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), deadline: RemoteCallDeadline.Seconds(1)),
                                                      PatienceForACallThatNeedsNoPoolThread))
           .Must().Throw<TessageOutcomeUnknownException>();

      [PCT] public void a_synchronous_Get_its_caller_cancels_while_its_handler_runs_throws_RemoteCallCanceledException_saying_it_may_have_executed() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() =>
                                                      {
                                                         CancelTheCallersTokenFromAnotherThreadAfter(TimeSpan.FromSeconds(1));
                                                         return _navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), _callersCancellation.Token);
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
}
