- **Breaking: disposing a plain container no longer stops its local Tessaging engine.** The application stops it, with
  `ILocalTessagingEngine.StopAsync`, before it disposes the container. Once the container has created the engine,
  disposing the container before the stop has finished throws `System.InvalidOperationException`, whether the disposal
  is synchronous or asynchronous, and drops what the observers had yet to observe, saying how much. The container still
  disposes its other components. In a generic host, stop the engine in a hosted service of your own, whose `StopAsync`
  awaits `ILocalTessagingEngine.StopAsync`: the host stops its hosted services before it disposes the container.
