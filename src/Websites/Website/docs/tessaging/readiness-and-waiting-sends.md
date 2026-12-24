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
handles it is connected, one [addressed to an endpoint](~/docs/typermedia/endpoint-addressed-tessages.md)
when that endpoint isn't, and an exactly-once tommand when it can't be bound to one endpoint: none that handles it has
been discovered, or several have and none of them is connected. It waits for the endpoint's *handler-availability timeout*,
30 seconds unless its declaration says otherwise:

[!code-csharp[](readiness-and-waiting-sends.cs#declaring_timeout)]

Waiting sends and readiness measure their timeout on the endpoint's registered `TimeProvider`. A specification
can advance that clock while a send is waiting. A handler becoming available still releases the send immediately,
even while the clock stands still.

A tuery or typermedia tommand goes out as soon as one endpoint that handles its type is connected. While several are, and
it isn't addressed to one of them, it waits until only one is. So several endpoints that handle a type are noticed only
once more than one of them is connected.

When the timeout expires, the send fails: see [When no handler comes in time](#when-no-handler-comes-in-time), below. A
send that could never succeed fails at once instead, such as one of a type that isn't remotable.

**The calls of a [`TypermediaClient`](on-one-machine.md#calling-endpoints-from-a-process-that-hosts-none) wait in the
same way,** also during a restart, below. The client has a handler-availability timeout of its own, 30 seconds unless
`TypermediaClientBuilder.SetHandlerAvailabilityTimeout` says otherwise. It begins to count once the client has tried each
address that its registry listed as the client was built. So with `TimeSpan.Zero`, a call goes to an endpoint that was
there as the client was built, or that it has found since, and otherwise fails at once.

## Calls during a restart

A tuery or typermedia tommand can also be sent just as the process of the endpoint that handles it goes away, such as
when a new version of the application replaces it.

### When the endpoint stops normally

**An endpoint that stops normally loses no call,** at whatever moment the call is sent:

- **A call that had arrived when the stop began** is finished and answered.
- **Every later call** is rejected before it is executed, and waits for the endpoint's next process. It is sent to that
  process once it is connected.

So a normal stop never causes a `TessageOutcomeUnknownException`, which says that a call may have been executed.

An endpoint stops normally when the application stops or disposes it, and when it hands itself over to its next process,
unless the stop is *forced*. That happens when its work, such as a handler, still runs after 30 seconds, when the token
passed to `StopAsync` is cancelled, and when the endpoint stops on a fatal failure. See [Endpoints](endpoints.md#the-lifecycle).

### When the process crashes, the stop is forced or the connection is lost

What happens to a call then depends on whether it may have been executed:

- **It certainly wasn't if no process can be reached at the endpoint's address any more,** such as in the first second after a
  crash. The call waits for the endpoint's next process, as after a normal stop. Should the same process turn out to be
  reachable after all, the call is sent to it again.
- **It may have been if its connection is lost after it was sent, before its result arrives.** What happens next depends
  on its kind:
  - **A tuery is asked once more,** since it only reads. If the endpoint's process is gone, the tuery waits for the next one. If
    no process comes in time, or the connection is lost a second time, the call fails with `TessageOutcomeUnknownException`.
    Its handler [must only read](~/docs/typermedia/navigating.md#what-a-navigation-guarantees), since it can run twice for
    one call.
  - **A typermedia tommand is never sent again,** and fails with `TessageOutcomeUnknownException` at once.

### How long a call waits

A call waits for the endpoint's next process within the same handler-availability timeout, which counts all the waiting of
one call together, however many processes it meets. So a call to an endpoint that stops for good fails when the timeout
expires, as a call to an endpoint that has been away for longer does. The call's own deadline and cancellation end the wait
sooner.

## When no handler comes in time

When the timeout expires before a tuery or typermedia tommand could be sent, the exception says what the caller knows of
the handler:

| Exception | What it means |
|---|---|
| `HandlerUnavailableException` | **The endpoint that handles the type is down.** The caller has discovered it, but it has stopped, crashed or can't be reached, and no next process of it has come. The `InnerException` says why, if anything has failed, such as an `EndpointStoppingBeforeExecutionException` or an `IOException`. |
| `NoHandlerForTypermediaTypeException` | **No endpoint that the caller has discovered handles the type.** Most likely the endpoint isn't deployed, or doesn't announce itself in the registry that the caller finds endpoints through. The handler may also be at a registered address that couldn't be connected to: `FailedConnections` has each of those, with the exception that says why. |
| `MultipleHandlersForTypermediaTypeException` | **Several connected endpoints handle the type,** and the call isn't addressed to one of them. |

All three are a `TessageNotExecutedException`: the call wasn't executed, and can safely be made again. A call that may have
been executed throws a `TessageOutcomeUnknownException` instead, as [above](#calls-during-a-restart).

**To handle that a server is down, catch the first two.** A caller can't know what an endpoint handles that it has never
discovered. So a `TypermediaClient` that was built while the server was down throws the second:

[!code-csharp[](readiness-and-waiting-sends.cs#server_is_down)]

An exactly-once tommand fails with `NoHandlerForTessageTypeException` when no endpoint that handles its type has been
discovered. One for an endpoint that is down doesn't fail: it waits in the outbox.

## Sending while the endpoint stops

This is about what a stopping endpoint sends itself. What happens to the calls that others send to it is
[above](#when-the-endpoint-stops-normally).

An endpoint that stops finishes handling the tessages it has begun to handle. From the moment its stop begins, no send
waits for another endpoint to be discovered or to connect any more, so that a waiting handler doesn't hold up the stop.
A handler can still send a tommand to another endpoint meanwhile:

- **The endpoint knows the endpoint that handles it:** the tommand is stored in the outbox when the handler's unit of work
  commits, as always, and delivered once the endpoint has started again. It arrives exactly once, after everything sent to
  that endpoint before it. If the endpoint knows several that handle it, the tommand goes to the one that was connected when
  the endpoint stopped.
- **The endpoint knows none that handles it:** the send throws `NoHandlerForTessageTypeException` at once, even if it was
  already waiting. It also fails at once when several are known and none of them is connected.

What a failed send leads to is the same as while the endpoint runs. In a transactional handler, the handling attempt
fails, and the endpoint's retry policy decides what happens next. In the handler of a tevent that a nontransactional handler
returned, it is fatal: the endpoint stops on the failure, and once it has started again, it runs the nontransactional
handler again.

A tuery handler or a tevent observer that runs while the endpoint stops, and the endpoint's other work outside
transactions, can still send tueries and typermedia tommands to other endpoints too. The caller waits for the result, so
these can't be stored for later:

- **The endpoint that handles it is connected:** the call goes through, and the stop waits for it, within its 30 seconds.
  If the other endpoint is stopping or has stopped too, the call fails at once rather than wait for that endpoint's next
  process, even if it was already waiting for it. A tuery whose connection is lost isn't asked again, and fails with
  `TessageOutcomeUnknownException`.
- **None is, or several are and the call isn't addressed to one of them:** the call fails at once, even if it was already
  waiting.

A call that fails at once throws what it would have thrown [when its timeout expired](#when-no-handler-comes-in-time).
Once the stop has ended, every such call throws an `InvalidOperationException`.

Disposing a `TypermediaClient` waits for none of its calls. One that waits for an endpoint fails at once in the same way,
and one that an endpoint is executing fails with a `TessageOutcomeUnknownException`.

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
[endpoint-addressed](~/docs/typermedia/endpoint-addressed-tessages.md) type, which several endpoints may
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
