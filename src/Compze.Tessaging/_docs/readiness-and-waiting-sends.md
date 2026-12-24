# Readiness and waiting sends

Endpoints find each other after they start, and an endpoint that restarts is away for a moment. A tessage sent in
such a moment, to a handler not yet found or briefly gone, doesn't fail at once. What happens instead depends on its
kind:

- **A tevent** is held for the endpoints that will receive it: see [Delivery guarantees](delivery-guarantees.md).
- **An exactly-once tommand whose handler the endpoint knows** is stored in the outbox, bound to that handler's
  endpoint, and delivered when it is back. The send doesn't wait.
- **A tommand or tuery whose handler can't be reached** waits for it, and goes ahead the moment it can. This is a
  *waiting send*.

## Waiting sends

A send waits when no handler of its tessage's type is reachable: a tuery or a typermedia tommand when no endpoint that
handles it is connected, one [addressed to an endpoint](~/Compze/Tessaging/Typermedia/_docs/endpoint-addressed-tessages.md)
when that endpoint isn't, and an exactly-once tommand when it can't be bound to one endpoint: none that handles it has
been discovered, or several have and none of them is connected. It waits for the endpoint's *handler-availability timeout*,
30 seconds unless its declaration says otherwise:

[!code-csharp[](readiness-and-waiting-sends.cs#declaring_timeout)]

Waiting sends and readiness measure their timeout on the endpoint's registered `TimeProvider`. A specification
can advance that clock while a send is waiting. A handler becoming available still releases the send immediately,
even while the clock stands still.

When the timeout expires, the send fails with `NoHandlerForTessageTypeException` for an exactly-once tommand, and
`NoHandlerForTypermediaTypeException` for a tuery or typermedia tommand. The message distinguishes the two causes: an
endpoint that handles the type is known and is down, or no endpoint ever discovered handles it, which is most likely an
endpoint not deployed or not configured to find this one.

A send that could never succeed fails at once instead, such as one of a type that isn't remotable.

## Calls during a restart

A tuery or typermedia tommand can also be sent just as the process of the endpoint that handles it goes away, such as
when a new version of the application replaces it. As long as the call certainly wasn't executed, it waits, and is sent to
the endpoint's next process once that is connected:

- **The endpoint rejected the call because it is stopping.**
- **No process can be reached at the endpoint's address any more,** such as in the first second after a crash. Should the
  same process turn out to be reachable after all, the call is sent to it again.

It waits within the same handler-availability timeout, which counts all the waiting of one call together, however many
processes it meets. So a call to an endpoint that stops for good fails when the timeout expires, as a call to an endpoint
that has been away for longer does. The call's own deadline and cancellation end the wait sooner.

A call whose connection is lost after it was sent, before its result arrives, may have been executed. What happens then
depends on its kind:

- **A tuery is asked once more,** since it only reads. If the endpoint's process is gone, the tuery waits for the next one, as
  above, and all its waiting counts together. If no process comes in time, or the connection is lost a second time, the call
  fails with `TessageOutcomeUnknownException`. Its handler [must only read](~/Compze/Tessaging/Typermedia/_docs/navigating.md#what-a-navigation-guarantees),
  since it can run twice for one call.
- **A typermedia tommand is never sent again,** and fails with `TessageOutcomeUnknownException` at once.

A `TypermediaClient` waits for nothing, since it connects to the addresses it is given: see
[Processes on one machine](on-one-machine.md#handing-an-endpoint-over-to-its-successor).

## Sending while the endpoint stops

An endpoint that stops first ends its discovery of other endpoints and its deliveries to them, and then finishes
handling the tessages it has begun to handle. A handler can still send a tommand to another endpoint meanwhile:

- **The endpoint knows the endpoint that handles it:** the tommand is stored in the outbox when the handler's unit of work
  commits, as always, and delivered once the endpoint has started again. It arrives exactly once, after everything sent to
  that endpoint before it. If the endpoint knows several that handle it, the tommand goes to the one that was connected when
  the endpoint stopped.
- **The endpoint knows none that handles it:** the send throws `NoHandlerForTessageTypeException` at once, even if it was
  already waiting, since the endpoint can't discover one any more. It also fails at once when several are known and none of
  them was connected.

What a failed send leads to is the same as while the endpoint runs. In a transactional handler, the handling attempt
fails, and the endpoint's retry policy decides what happens next. In the handler of a tevent that a nontransactional handler
returned, it is fatal: the endpoint stops on the failure, and once it has started again, it runs the nontransactional
handler again.

A tevent observer that runs while the endpoint stops, and the endpoint's other work outside transactions, can still send
tueries and typermedia tommands to other endpoints too. The caller waits for the result, so these can't be stored for
later:

- **The endpoint that handles it was connected when the stop ended the discovery:** the call goes through, and the stop
  waits for it, within its 30 seconds. If the other endpoint is stopping or has stopped too, the call fails at once. From
  the moment its own stop begins, an endpoint waits for no other endpoint's next process, and a call that was already
  waiting for one fails then. Nor does it ask a tuery again whose connection is lost.
- **None was:** the call throws `NoHandlerForTypermediaTypeException` at once, even if it was already waiting. When several
  were, and the call isn't addressed to one of them, it throws `MultipleHandlersForTypermediaTypeException`.

Once the stop has ended, every such call throws an `InvalidOperationException`.

So let an endpoint discover its peers before you stop it. Its start completes before it necessarily has, and awaiting its
readiness, below, waits for that. An exactly-once endpoint stores which endpoints it has discovered, so it has to
discover each of them only once. An endpoint with an empty database, as in a test, knows none yet.

## Readiness

Waiting sends make the first callers after a start pay for the endpoints finding each other. An application that would
rather pay before it takes any traffic awaits its endpoint's readiness:

[!code-csharp[](readiness-and-waiting-sends.cs#awaiting_readiness)]

`AwaitReadinessAsync` completes when the endpoint can reach a handler for each of the types: its own handlers count, an
exactly-once tommand counts when its handler's endpoint is connected or known, and a tuery or typermedia tommand
when exactly one endpoint that handles it is connected. An
[endpoint-addressed](~/Compze/Tessaging/Typermedia/_docs/endpoint-addressed-tessages.md) type, which several endpoints may
handle, counts when at least one of them is connected. These are the conditions under which a send doesn't wait.

`ReadinessTypes` gathers the types by reflection, so that a type added later isn't forgotten:

- `ReadinessTypes.FromAssemblyContaining<T>()`: those in `T`'s assembly.
- `ReadinessTypes.FromNamespaceOf<T>(ancestorLevels)`: those in `T`'s namespace and the namespaces
  below it, after walking up the given number of levels.
- `ReadinessTypes.From(...)`: the types named.

They take only tueries, typermedia tommands and exactly-once tommands, the kinds that have one handler to wait for,
and fail at once on an empty set or a type of another kind. Readiness waits as long as the endpoint's
handler-availability timeout, or as long as its `timeout` argument says, then fails with
`EndpointNotReadyException`, naming every type still unreachable, and why. Its `cancellationToken` ends
the wait sooner, such as when an orchestrator's readiness probe gives up: the endpoint goes on running, and readiness can
be awaited again.

A publisher's ability to deliver tevents to this subscriber is a separate readiness condition.
Register `BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` on the subscriber. Its first call confirms
that the publisher has installed this subscriber's subscriptions and attached its best-effort delivery stream.
A tuery can already succeed in the other direction before that happens. The same registration handles a subsequent
gap. [Refreshing a subscriber after a gap](delivery-guarantees.md#refreshing-a-subscriber-after-a-gap).

Readiness is the readiness probe an orchestrator calls, and the place to give up on a misconfigured deployment once, at
startup, rather than through every call that times out. It covers startup; waiting sends cover the moments of a
restart, later.
