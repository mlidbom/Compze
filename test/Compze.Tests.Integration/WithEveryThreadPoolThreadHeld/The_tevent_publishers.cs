using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Engine;
using Compze.Tests.Integration.InProcess;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The tevent publishers, <see cref="IUnitOfWorkTeventPublisher"/> and <see cref="IIndependentTeventPublisher"/>, of a container<br/>
/// composing a LocalTessagingEngine, publishing to a participation handler: each synchronous publish runs while every thread-pool<br/>
/// thread is held (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls<br/>
/// whenever the pool is busy, as it is under load.</summary>
public class The_tevent_publishers : Given_a_container_composing_a_LocalTessagingEngine
{
   int _participations;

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

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_a_synchronous_participation_handler : The_tevent_publishers
   {
      public with_a_synchronous_participation_handler() =>
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IMyGreetingRequestedTevent _) => _participations++)));

      [PCT] public void a_synchronous_publish_through_the_unit_of_work_tevent_publisher_runs_the_participation_handler() =>
         ParticipationsAfterASynchronousPublishThroughTheUnitOfWorkTeventPublisher().Must().Be(1);

      [PCT] public void a_synchronous_publish_through_the_independent_tevent_publisher_runs_the_participation_handler() =>
         ParticipationsAfterASynchronousPublishThroughTheIndependentTeventPublisher().Must().Be(1);
   }

   ///<summary>The handler awaits before it returns, as one that does asynchronous I/O does: <see cref="Task.Yield"/> stands for any<br/>
   /// await of work that hasn't completed yet. The code after it runs on the thread pool.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_a_participation_handler_that_awaits_before_it_returns : The_tevent_publishers
   {
      ///<summary>Each of these calls blocks on the handlers' task in UnitOfWorkTeventPublisher.Publish, which the independent tevent<br/>
      /// publisher calls too: the task finishes only once a pool thread runs the code after the handler's await. Found 2026-12-03.</summary>
      const string StallsWaitingForTheHandlerToFinishOnAPoolThread =
         "Stalls: the synchronous publish waits for its awaiting handler to finish on a pool thread. Topic 475f0f43cf5e4d8a8340058093a45a76 makes such a call refuse an asynchronous handler.";

      public with_a_participation_handler_that_awaits_before_it_returns() =>
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent(async (IMyGreetingRequestedTevent _) =>
         {
            await Task.Yield();
            _participations++;
         })));

      [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_publish_through_the_unit_of_work_tevent_publisher_runs_the_participation_handler() =>
         ParticipationsAfterASynchronousPublishThroughTheUnitOfWorkTeventPublisher().Must().Be(1);

      [PCT(Skip = StallsWaitingForTheHandlerToFinishOnAPoolThread)] public void a_synchronous_publish_through_the_independent_tevent_publisher_runs_the_participation_handler() =>
         ParticipationsAfterASynchronousPublishThroughTheIndependentTeventPublisher().Must().Be(1);
   }
}
