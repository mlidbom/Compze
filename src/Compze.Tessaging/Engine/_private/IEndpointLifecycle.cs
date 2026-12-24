using Compze.Tessaging.Engine.HandlerRegistration._private;

namespace Compze.Tessaging.Engine._private;

///<summary>Integrates an endpoint's shutdown and dynamic observer subscriptions with its engine.<br/>
/// <see cref="LocalTessagingEngine.AttachEndpointLifecycle"/> connects the two when the endpoint is created.<br/>
/// A plain container runs the engine alone.</summary>
interface IEndpointLifecycle
{
   ///<summary>Identifies the endpoint in logs, failures and rejection messages.</summary>
   string StopTargetDescription { get; }

   ///<summary>Describes the shutdown after a fatal failure for <see cref="LocalTessagingEngine.Stopped"/>.</summary>
   string FatalStopSummary { get; }

   ///<summary>As soon as shutdown is requested, rejects new remote calls, and has the endpoint's own calls no longer wait for the next<br/>
   /// process of an endpoint that rejected them.</summary>
   void OnStopRequested();

   ///<summary>Runs the endpoint's stop phases around <paramref name="runEngineStopPhasesAsync"/>.<br/>
   /// Each phase runs through <see cref="LocalTessagingEngine.StopOperation.RunPhaseAsync"/>.</summary>
   Task RunStopPhasesAsync(LocalTessagingEngine.StopOperation stop, Func<Action<IReadOnlyList<string>>, Task> runEngineStopPhasesAsync);

   ///<summary>Hands the endpoint over to the requesting process after the stop phases complete.<br/>
   /// Reports each step to <paramref name="reportStopPhase"/>. Disposes the container before releasing the process lock.<br/>
   /// Skips handover if the stop phases require the lock to remain held, for example when writers are still running.<br/>
   /// A forced stop limits the handover to the final join.</summary>
   Task HandOverAsync(Action<string> reportStopPhase);

   ///<summary>Rejects new loopback calls if the final join times out during a forced stop.</summary>
   void OnFinalJoinTimeout();

   ///<summary>Reports resources the endpoint still holds after <paramref name="fatalFailures"/>, such as its process lock.</summary>
   string DescribeRetainedResources(IReadOnlyList<Exception> fatalFailures);

   ///<summary>Asserts that <paramref name="observer"/>, a dynamic observer about to be created, would observe the tevents it subscribes<br/>
   /// to that other endpoints publish, not only those published in its own process.</summary>
   void AssertDynamicObserverSubscriptionCovered(TeventObserverRegistration observer);
}
