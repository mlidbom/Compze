using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The engine's synchronous calls, local typermedia navigation and tevent publishing, each run while every thread-pool thread is<br/>
/// held (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread. One that waits for one stalls whenever<br/>
/// the pool is busy, as it is under load.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   int _participations;

   string GreetingASynchronousTueryThroughTheNavigatorSessionReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }).Message));

   int GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }).Value));

   string GreetingASynchronousTueryThroughTheIndependentNavigatorReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }).Message);

   int GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }).Value);

   int ParticipationsAfterASynchronousPublishThroughTheUnitOfWorkTeventPublisher() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));
         return _participations;
      });

   int ParticipationsAfterASynchronousPublishThroughTheIndependentTeventPublisher() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         Container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent());
         return _participations;
      });

   public class with_synchronous_strictly_local_handlers_and_a_synchronous_participation_handler : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _registeredGreeters = [];

      public with_synchronous_strictly_local_handlers_and_a_synchronous_participation_handler() =>
         ComposeContainerWithEngine(engine => engine
                                             .RegisterTypermediaHandlers(handle =>
                                              {
                                                 handle.Tueries.ForTuery((MyStrictlyLocalGreetingTuery tuery) => new MyGreeting { Message = $"Hello {tuery.Name}!" });
                                                 handle.Tommands.ForTommand((MyStrictlyLocalRegisterGreeterReturningTotalCountTommand tommand) =>
                                                 {
                                                    _registeredGreeters.Add(tommand.Name);
                                                    return new RegisteredGreeterCount(_registeredGreeters.Count);
                                                 });
                                              })
                                             .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IMyGreetingRequestedTevent _) => _participations++)));

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : with_synchronous_strictly_local_handlers_and_a_synchronous_participation_handler
      {
         [PCT] public void a_synchronous_tuery_through_the_navigator_session_returns_the_handlers_result() =>
            GreetingASynchronousTueryThroughTheNavigatorSessionReturns().Must().Be("Hello World!");

         [PCT] public void a_synchronous_tommand_through_the_navigator_session_returns_the_handlers_result() =>
            GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns().Must().Be(1);

         [PCT] public void a_synchronous_tuery_through_the_independent_navigator_returns_the_handlers_result() =>
            GreetingASynchronousTueryThroughTheIndependentNavigatorReturns().Must().Be("Hello World!");

         [PCT] public void a_synchronous_tommand_through_the_independent_navigator_returns_the_handlers_result() =>
            GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns().Must().Be(1);

         [PCT] public void a_synchronous_publish_through_the_unit_of_work_tevent_publisher_runs_the_participation_handler() =>
            ParticipationsAfterASynchronousPublishThroughTheUnitOfWorkTeventPublisher().Must().Be(1);

         [PCT] public void a_synchronous_publish_through_the_independent_tevent_publisher_runs_the_participation_handler() =>
            ParticipationsAfterASynchronousPublishThroughTheIndependentTeventPublisher().Must().Be(1);
      }
   }

   ///<summary>Each handler awaits before it returns, as one that does asynchronous I/O does: <see cref="Task.Yield"/> stands for any<br/>
   /// await of work that hasn't completed yet. The code after it runs on the thread pool.</summary>
   public class with_strictly_local_handlers_and_a_participation_handler_that_await_before_they_return : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _registeredGreeters = [];

      public with_strictly_local_handlers_and_a_participation_handler_that_await_before_they_return() =>
         ComposeContainerWithEngine(engine => engine
                                             .RegisterTypermediaHandlers(handle =>
                                              {
                                                 handle.Tueries.ForTuery(async (MyStrictlyLocalGreetingTuery tuery) =>
                                                 {
                                                    await Task.Yield();
                                                    return new MyGreeting { Message = $"Hello {tuery.Name}!" };
                                                 });
                                                 handle.Tommands.ForTommand(async (MyStrictlyLocalRegisterGreeterReturningTotalCountTommand tommand) =>
                                                 {
                                                    await Task.Yield();
                                                    _registeredGreeters.Add(tommand.Name);
                                                    return new RegisteredGreeterCount(_registeredGreeters.Count);
                                                 });
                                              })
                                             .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent(async (IMyGreetingRequestedTevent _) =>
                                              {
                                                 await Task.Yield();
                                                 _participations++;
                                              })));

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : with_strictly_local_handlers_and_a_participation_handler_that_await_before_they_return
      {
         ///<summary>Each of these calls blocks on the handler's task, which finishes only once a pool thread runs the code after its<br/>
         /// await: in LocalTypermediaNavigatorSession.Execute, which the independent navigator calls too, and in<br/>
         /// UnitOfWorkTeventPublisher.Publish, which the independent tevent publisher calls too. Found 2026-12-03.</summary>
         const string StallsWaitingForTheHandlerToFinishOnAPoolThread =
            "Stalls: the synchronous call waits for its awaiting handler to finish on a pool thread. Topic 475f0f43cf5e4d8a8340058093a45a76 makes such a call refuse an asynchronous handler.";

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_tuery_through_the_navigator_session_returns_the_handlers_result() =>
            GreetingASynchronousTueryThroughTheNavigatorSessionReturns().Must().Be("Hello World!");

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_tommand_through_the_navigator_session_returns_the_handlers_result() =>
            GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns().Must().Be(1);

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_tuery_through_the_independent_navigator_returns_the_handlers_result() =>
            GreetingASynchronousTueryThroughTheIndependentNavigatorReturns().Must().Be("Hello World!");

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_tommand_through_the_independent_navigator_returns_the_handlers_result() =>
            GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns().Must().Be(1);

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_publish_through_the_unit_of_work_tevent_publisher_runs_the_participation_handler() =>
            ParticipationsAfterASynchronousPublishThroughTheUnitOfWorkTeventPublisher().Must().Be(1);

         [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_publish_through_the_independent_tevent_publisher_runs_the_participation_handler() =>
            ParticipationsAfterASynchronousPublishThroughTheIndependentTeventPublisher().Must().Be(1);
      }
   }
}
