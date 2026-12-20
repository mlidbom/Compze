using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.SameMachine;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The remotable typermedia navigator of an endpoint in this process, calling an endpoint that a process of its own hosts, after<br/>
/// a first synchronous tuery (<see cref="Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry.after_a_first_synchronous_tuery"/>):<br/>
/// each synchronous call runs while every thread-pool thread of this process is held (<see cref="EveryThreadPoolThreadHeld"/>). It is<br/>
/// sent and completed on the calling thread. The endpoint host process serves it on its own pool.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_remotable_typermedia_navigator_calling_another_process : Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry.after_a_first_synchronous_tuery
{
   readonly CancellationTokenSource _callerCancellation = new();

   protected override void DisposeInternal()
   {
      _callerCancellation.Dispose();
      base.DisposeInternal();
   }

   [PCT] public void a_synchronous_Get_receives_a_response_from_the_other_process() =>
      EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryAskedByTheSpecificationProcess()))
                               .AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

   [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_returns_the_result_of_its_execution_there() =>
      EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new TommandWithAResultPostedByTheSpecificationProcess()))
                               .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

   [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_returns_once_it_has_executed_there() =>
      EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new VoidTommandPostedByTheSpecificationProcess()));

   [PCT] public void a_synchronous_navigation_that_gets_a_tuery_then_posts_a_tommand_returns_the_tommands_result() =>
      EveryThreadPoolThreadHeld.Run(() => NavigationSpecification.Get(new TueryAskedByTheSpecificationProcess())
                                                                 .Post(_ => new TommandWithAResultPostedByTheSpecificationProcess())
                                                                 .NavigateOn(Navigator))
                               .ExecutedBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);

   [PCT] public void a_synchronous_Get_whose_deadline_passes_while_its_handler_runs_throws_TessageOutcomeUnknownException() =>
      Invoking(() => EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), deadline: RemoteCallDeadline.Seconds(1))))
        .Must().Throw<TessageOutcomeUnknownException>();

   [PCT] public void a_synchronous_Get_its_caller_cancels_while_its_handler_runs_throws_RemoteCallCanceledException_saying_it_may_have_executed() =>
      Invoking(() => EveryThreadPoolThreadHeld.Run(() =>
                                                   {
                                                      ScheduleCallerCancellationOnDedicatedThread(TimeSpan.FromSeconds(1));
                                                      return Navigator.Get(new TueryTheEndpointHostProcessNeverAnswers(), _callerCancellation.Token);
                                                   }))
        .Must().Throw<RemoteCallCanceledException>()
        .Which.MayHaveExecuted.Must().BeTrue();

   ///<summary>A dedicated thread cancels the caller's token: a timer, such as <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>'s,<br/>
   /// would run on the held pool, and never.</summary>
   void ScheduleCallerCancellationOnDedicatedThread(TimeSpan delay) =>
      new Thread(() =>
      {
         Thread.Sleep(delay);
         _callerCancellation.Cancel();
      }) { IsBackground = true, Name = "The caller's cancel" }.Start();
}
