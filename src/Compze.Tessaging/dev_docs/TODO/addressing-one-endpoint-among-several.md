# Addressing one endpoint among several: todo (done for typermedia; the TessageBus's tommands remain)

## Status

**Done for typermedia, 2026-12-21.** A tuery or typermedia tommand carries the endpoint it goes to, by implementing
`IEndpointAddressedTypermediaTessage`, and the navigators send it there. The published page
[An API that several endpoints serve](https://compze.net/docs/typermedia/endpoint-addressed-tessages.html) describes it.

**Not designed: the same for tommands sent on the TessageBus.** Build it when a consumer needs it.

## Decided by Magnus, 2026-12-21

- **The tessage carries its endpoint. The caller never names one.** Typermedia is hypermedia: a caller follows the links
  and forms a resource holds, and a link says where it leads. An earlier idea here, a navigator for one endpoint,
  `navigator.At(endpointId)`, made every caller know where to send each call, and one navigation could not lead from one
  endpoint to another: "Absolutely 100% wrong."
- **The value is read-only and never changes for an existing tessage.** The code that creates the tessage sets it. Nothing
  in Compze fills it in or alters it, such as from the endpoint that responded: "Absolutely not."

## What remains

- **A tommand sent on the TessageBus binds to one receiver,** the live handler or the sole known one
  (`IHandlerAvailability.AwaitBindableReceiverAsync`). With several known handlers and none live, it throws
  `MultipleHandlersForTessageTypeException`. A sender can't choose one of several endpoints that handle the type.
  `IEndpointAddressedTypermediaTessage` can't be used for it: a tommand sent on the bus must be sent within a transaction,
  and a typermedia tessage never is, so the design rules reject the combination.
- **Discovery says only who an endpoint is and what it serves.** `EndpointInformation` holds its name, its id and the types
  it handles, and nothing the application chooses, such as the workspace an instance has open. For typermedia this is no
  gap: an endpoint that knows the instances returns resources that lead to them.
- **Known peers accumulate.** An instance that creates a new `EndpointId` at each start leaves another known peer behind in
  every exactly-once endpoint that discovers it: see [Peers](../peers.md).
