using Compze.Tessaging.Engine._private;

namespace Compze.Tessaging.TessageBus._private;

///<summary>The <see cref="IDynamicTeventObservers"/> of an engine: its dynamic observers are queued by the engine's<br/>
/// <see cref="TeventObservationDispatcher"/>, beside the composed observers.</summary>
sealed class DynamicTeventObservers : IDynamicTeventObservers
{
   readonly TeventObservationDispatcher _dispatcher;

   internal DynamicTeventObservers(TeventObservationDispatcher dispatcher) => _dispatcher = dispatcher;

   public IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe) => _dispatcher.ObserveTevents(observe);

   public IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe, Action<IBestEffortSubscriptionNotifications> notifications)
   {
      //wip: the design of best-effort subscriptions for the lifetime of a reader, under review: see
      //   src/Compze.Tessaging/dev_docs/WIP/best-effort-subscriptions-for-the-lifetime-of-a-reader.md.
      throw new NotImplementedException("Designed, not yet built: see src/Compze.Tessaging/dev_docs/WIP/best-effort-subscriptions-for-the-lifetime-of-a-reader.md.");
   }
}
