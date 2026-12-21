- **`IRemotableTypermediaNavigator` sends an `IEndpointAddressedTypermediaTessage` to the endpoint it is addressed to,**
  however many endpoints serve its type, the navigating endpoint included. `TypermediaClient`'s navigator does too, so one
  client can be connected to several endpoints that serve the same API. Every other tuery and typermedia tommand is routed
  by its type, as before.
  - If the endpoint isn't connected, the call waits within the handler-availability timeout and then fails with a
    `NoHandlerForTypermediaTypeException` that names it. A `TypermediaClient` fails at once.
  - An endpoint rejects a tuery or tommand addressed to another endpoint before any handler runs.
  - `AwaitReadinessAsync` counts such a type as reachable when at least one connected endpoint serves it.
