using Compze.Must;
using Compze.DependencyInjection;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

///<summary>When a peer drops a handler or subscription, the outbox retains the affected tessages but excludes<br/>
/// them from recovery until explicitly resolved. The peer returns with the same identity and a smaller advertisement.<br/>
/// Tessages for retained handlers and subscriptions must still be delivered.</summary>
[LongRunning]
public class Advertisement_shrink_tests : EndpointHostTestBase
{
   [PCT] public async Task A_tevent_published_while_its_subscriber_is_down_is_not_delivered_when_the_subscriber_returns_having_renounced_its_subscription_while_the_retained_tommand_is()
   {
      //The Backend discovered the Remote endpoint when the host started; rebuild the host without it: the subscriber is now down.
      await Host.DisposeAsync();
      await StartHostWithOnlyTheBackendEndpointAsync();

      //Published while Remote is down: its known taggregate subscription makes the outbox owe it the tevent.
      await Navigator.PostAsync(MyCreateTaggregateTommand.Create());
      //Bound at send to the known Remote endpoint - the control proving recovery delivery runs when it returns.
      await BackendEndPoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommandHandledByTheRemoteEndpoint());

      await Host.DisposeWithoutAwaitingTessagesInFlightAsync(); //Both tessages are undelivered: waiting for no tessages in flight would wait for Remote's return.
      await StartHostWithTheRemoteEndpointReturningHavingRenouncedItsTeventSubscriptionsAsync();

      //The retained tommand delivers...
      await MyExactlyOnceTommandHandledByTheRemoteEndpointHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      //...while the tevent, whose subscription the returned advertisement renounced, is not delivered to an endpoint that no
      //longer subscribes.
      (await MyRemoteTaggregateTeventHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(2))).Must().BeFalse();
   }

   [PCT] public async Task A_tommand_bound_to_a_down_handler_that_returns_no_longer_handling_its_type_is_not_delivered_to_it_while_its_retained_tevent_subscriptions_are()
   {
      //The Backend discovered the Remote endpoint - the handler of the tommand's type - when the host started; rebuild the host without it: the handler is now down.
      await Host.DisposeAsync();
      await StartHostWithOnlyTheBackendEndpointAsync();

      //Bound at send to the known Remote endpoint - the sole known handler of the type.
      await BackendEndPoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommandHandledByTheRemoteEndpoint());
      //Published while Remote is down: its retained taggregate subscription must still deliver on its return - the control proving recovery delivery runs.
      await Navigator.PostAsync(MyCreateTaggregateTommand.Create());

      await Host.DisposeWithoutAwaitingTessagesInFlightAsync(); //Both tessages are undelivered: waiting for no tessages in flight would wait for Remote's return.
      await StartHostWithTheRemoteEndpointReturningNoLongerHandlingItsTommandAsync();

      //The retained subscription's tevent delivers...
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      //...while the tommand, whose type the returned advertisement no longer handles, is stranded rather than delivered to an
      //endpoint that would fail it - were it delivered, the failed handling would surface when the host disposes.
      (await MyExactlyOnceTommandHandledByTheRemoteEndpointHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(2))).Must().BeFalse();
   }
}
