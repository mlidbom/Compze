using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Integration.InProcess;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The synchronous <c>Publish</c> of the tevent publishers, <see cref="IUnitOfWorkTeventPublisher"/> and<br/>
/// <see cref="IIndependentTeventPublisher"/>, runs only participation handlers registered in their synchronous form: waiting for an<br/>
/// asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. When any handler the tevent would run was<br/>
/// registered in its asynchronous form, it fails at once, before any handler runs, saying to call <c>PublishAsync</c>.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_a_synchronous_participation_handler_registered_before_an_asynchronous_one : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _participations = [];

      public with_a_synchronous_participation_handler_registered_before_an_asynchronous_one() =>
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
            .ForTevent((IMyGreetingTevent.Requested _) => _participations.Add("synchronous"))
            .ForTevent(async (IMyGreetingTevent.SpeciallyRequested _) =>
             {
                _participations.Add("asynchronous");
                await Task.Yield();
             })));

      void PublishThroughTheUnitOfWorkTeventPublisher() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));

      void PublishThroughTheIndependentTeventPublisher() =>
         Container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent());

      static string RefusalOf(Action synchronousPublish) => Invoking(synchronousPublish).Must().Throw<InvalidOperationException>().Which.Message;

      static bool NamesTheTeventAndTheAsynchronousHandlersSubscriptionAndSaysToCallPublishAsync(string refusal) =>
         refusal.Contains(nameof(MySpecialGreetingRequestedTevent), StringComparison.Ordinal)
      && refusal.Contains(nameof(IMyGreetingTevent.SpeciallyRequested), StringComparison.Ordinal)
      && refusal.Contains(nameof(IUnitOfWorkTeventPublisher.PublishAsync), StringComparison.Ordinal);

      [PCT] public void the_unit_of_work_tevent_publishers_synchronous_publish_fails_naming_the_asynchronous_handlers_subscription_and_saying_to_call_PublishAsync() =>
         RefusalOf(PublishThroughTheUnitOfWorkTeventPublisher).Must().Satisfy(NamesTheTeventAndTheAsynchronousHandlersSubscriptionAndSaysToCallPublishAsync);

      [PCT] public void the_independent_tevent_publishers_synchronous_publish_fails_naming_the_asynchronous_handlers_subscription_and_saying_to_call_PublishAsync() =>
         RefusalOf(PublishThroughTheIndependentTeventPublisher).Must().Satisfy(NamesTheTeventAndTheAsynchronousHandlersSubscriptionAndSaysToCallPublishAsync);

      public class after_a_synchronous_publish_through_each_publisher_is_refused : with_a_synchronous_participation_handler_registered_before_an_asynchronous_one
      {
         public after_a_synchronous_publish_through_each_publisher_is_refused()
         {
            Invoking(PublishThroughTheUnitOfWorkTeventPublisher).Must().Throw<InvalidOperationException>();
            Invoking(PublishThroughTheIndependentTeventPublisher).Must().Throw<InvalidOperationException>();
         }

         [PCT] public void not_even_the_synchronous_handler_has_run() => _participations.Must().BeEmpty();
      }

      public class after_an_asynchronous_publish_through_the_independent_tevent_publisher : with_a_synchronous_participation_handler_registered_before_an_asynchronous_one
      {
         protected override async Task InitializeAsyncInternal() =>
            await Container.RootResolver.Resolve<IIndependentTeventPublisher>().PublishAsync(new MySpecialGreetingRequestedTevent());

         [PCT] public void both_handlers_have_run_in_the_order_they_were_registered() => _participations.Must().SequenceEqual(["synchronous", "asynchronous"]);
      }
   }
}
