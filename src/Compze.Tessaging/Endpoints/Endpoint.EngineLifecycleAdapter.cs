using Compze.DependencyInjection;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Internals.Contracts;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Endpoints;

public abstract partial class Endpoint
{
   ///<summary>Adapts the endpoint's startup, shutdown and process ownership to its engine's lifecycle.</summary>
   sealed class EngineLifecycleAdapter : IEndpointLifecycle
   {
      readonly Endpoint _endpoint;
      readonly IReadOnlyList<Type> _dynamicObserverSubscriptionTypes;

      internal EngineLifecycleAdapter(Endpoint endpoint)
      {
         _endpoint = endpoint;
         _dynamicObserverSubscriptionTypes = endpoint.ServiceLocator.Resolve<TessageHandlerMap>().DynamicObserverSubscriptionTypes;
      }

      public string StopTargetDescription => $"Endpoint '{_endpoint._configuration.Name}' ({_endpoint.Id})";

      public string FatalStopSummary => "it retracted its address, and stopped sending, listening and handling. What it had received and not handled waits for its next start.";

      public void OnStopRequested()
      {
         _endpoint._requestHandlers.CloseRemoteAdmission();
         _endpoint._router.OnStopRequested();
      }

      public void OnFinalJoinTimeout()
      {
         _endpoint._requestHandlers.CloseLoopbackAdmission();
         _endpoint._router.CloseTypermediaRoutes();
      }

      public string DescribeRetainedResources(IReadOnlyList<Exception> fatalFailures) => _endpoint.DescribeProcessLock(fatalFailures);

      ///<summary>Asserts that <paramref name="observer"/>, a dynamic observer, observes only tevents the endpoint subscribed to for its<br/>
      /// dynamic observers with <see cref="EndpointBuilder.SubscribeForDynamicObservers{TTevent}"/>: of what no handler or composed<br/>
      /// observer subscribes to, its peers send it only those.</summary>
      public void AssertDynamicObserverSubscriptionCovered(TeventObserverRegistration observer) =>
         State.Assert(_dynamicObserverSubscriptionTypes.Any(observer.IsSubscriptionCoveredBy),
                      $"{observer.SubscribedTeventType.FullName} isn't subscribed to for dynamic observers in this endpoint, so a dynamic observer of it is rejected, even if only this endpoint's own process publishes it. An endpoint requests the tevent types it subscribes to from its peers only when it starts, and the endpoint cannot determine whether any peer publishes this one: the observer would observe the tevents published in its own process and, silently, none of those other endpoints publish. Subscribe to it, or to a tevent type it is compatible with, where the endpoint is composed: endpoint.{nameof(EndpointBuilder.SubscribeForDynamicObservers)}<{observer.SubscribedTeventType.Name}>().");

      ///<summary>Retracts the address, stops sending and listening, and drains what the endpoint accepted, then runs the engine's own<br/>
      /// phases, then drains its loopback executions and settles process ownership: an exactly-once endpoint joins the writers that<br/>
      /// remain, and leaves its process lock to be released once its container is disposed, so that the process that claims it next<br/>
      /// finds free all the container held. A stop that hands the endpoint over to another process disposes it then<br/>
      /// (<see cref="HandOverAsync"/>); after any other, the endpoint's disposal does.</summary>
      public async Task RunStopPhasesAsync(LocalTessagingEngine.StopOperation stop, Func<Action<IReadOnlyList<string>>, Task> runEngineStopPhasesAsync)
      {
         var endpoint = _endpoint;
         stop.ReportPhase("registering cancellation for admitted calls and inbox handlers");
         var handlers = endpoint._requestHandlers;
         Task signallingCalls = Task.CompletedTask;
         var calls = stop.ForcedStopToken.Register(() => signallingCalls = handlers.CancelAdmittedCallsAsync());
         var inbox = endpoint.RegisterInboxStopOnCancellation(stop.ForcedStopToken);
         await stop.RunPhaseAsync("interrupting startup", endpoint._stopStarting.CancelAsync).caf();
         //An earlier start still owns every resource it acquired. Even if the bounded attempt times out,
         //only that start leaving the gate permits teardown to touch those resources.
         stop.ReportPhase("waiting for startup");
         await endpoint._lifecycleGate.WaitAsync().caf();
         endpoint._lifecycleGate.Release();
         await stop.RunPhaseAsync("stopping its watch for another process requesting it, and waiting for any work it runs when requested to hand over to end", () => endpoint.StopHandoverMonitoringAsync(stop)).caf();
         await stop.RunPhaseAsync("retracting its address", () => endpoint.RetractAddressAsync(stop.ReportPhase)).caf();
         //An announcement failure is reported but says nothing about the lifetime of a writer.
         var failuresBeforeJoining = stop.FailureCount;
         try
         {
            await stop.RunPhaseAsync("dropping the best-effort tevents waiting for a publisher's handover", () =>
            {
               endpoint.ServiceLocator.Resolve<DeliveringPublisherInstances>().Stop();
               return Task.CompletedTask;
            }).caf();
            await stop.RunPhaseAsync("stopping subscription notification handlers", () => endpoint.ServiceLocator.Resolve<SubscriptionNotificationHandlers>().StopAsync()).caf();
            await stop.RunPhaseAsync("draining admitted remote executions", handlers.AwaitRemoteExecutionsAsync).caf();
            await stop.RunPhaseAsync("stopping outgoing delivery streams", () => endpoint.StopSendingAsync(stop.ReportPhase)).caf();
            await stop.RunPhaseAsync("stopping its outbox", endpoint.StopOutboxAsync).caf();
            await stop.RunPhaseAsync("stopping its transport", endpoint.StopListeningAsync).caf();
            await stop.RunPhaseAsync("draining its inbox", () => endpoint.DrainInboxAsync(stop.ForcedStopToken)).caf();
            //After the inbox, which publishes them, and before the engine's tevent observation, since an observer of administration
            //tevents may publish application tevents. What a handling attempt that outlived the inbox's drain publishes after this is dropped.
            await stop.RunPhaseAsync("draining administration tevents", () => endpoint.ServiceLocator.Resolve<AdministrationTeventDispatcher>().StopAsync()).caf();
            await runEngineStopPhasesAsync(unitsOfWork => stop.ReportPhase(DescribePendingUnitsOfWork(unitsOfWork))).caf();
         }
         finally
         {
            await stop.RunPhaseAsync("draining admitted loopback executions", handlers.CloseLoopbackAndDrainAsync).caf();
            //Last of the work that can call other endpoints. Such calls went through until here.
            endpoint._router.CloseTypermediaRoutes();
            stop.ReportPhase("unregistering cancellation for admitted calls");
            await calls.DisposeAsync().caf();
            stop.ReportPhase("unregistering cancellation for inbox handlers");
            await inbox.DisposeAsync().caf();
            await stop.RunPhaseAsync("joining cancellation callbacks", () => signallingCalls).caf();
         }
         await stop.RunPhaseAsync("joining durable admissions and settling process ownership", () => endpoint.FinishProcessOwnershipAsync(stop.FailureCount == failuresBeforeJoining, stop.ReportPhase)).caf();
      }

      public Task HandOverAsync(Action<string> reportStopPhase) => _endpoint.HandOverAsync(reportStopPhase);

      static string DescribePendingUnitsOfWork(IReadOnlyList<string> unitsOfWork) =>
         $"waiting for units of work that began publishing or sending through it to end: {string.Join("; ", unitsOfWork)}. The stop rejects any "
       + "other that would begin, and waits for these, so that what they commit is observed, and written before it gives up its process lock, "
       + $"such as units of work that the application runs itself through {nameof(Typermedia.IIndependentLocalTypermediaNavigator)}. "
       + "Stop that work, or wait for it to end, before stopping the endpoint";
   }
}
