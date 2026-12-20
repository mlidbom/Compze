- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TestingEndpointHost.AwaitFatalStopOfAsync` → `AwaitFatalStopAsync`
  - `TestingEndpointHost.AwaitHandlingFailureOfAsync` → `AwaitHandlingFailureAsync`
  - `HandlingFailure`, the type of this package → `EndpointHandlingFailure`
  - `TestingEndpointHost.DatabaseByEndpointId` → `UseDatabasePerEndpointId`
  - `IEndpointThatFailsItsConnections` → `IConnectionFailingEndpoint`, its `ListeningOnANamedPipe` →
    `StartListeningOnNamedPipe`, and its `ListeningOverTcp` → `StartListeningOnTcp`
  - The parameter `asEachClientConnects` of both → `onClientConnected`, and the parameter `listenOn` of
    `StartListeningOnTcp` → `listenAddress`
  - `ConnectionFailure.BreakEachConnection` → `ImmediateDisconnect`
