# Remote typermedia calls during cancellation and endpoint handover

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.

Approved by Magnus on 2026-12-01 for implementation. Topics 40, 42 and 46. Source baseline `1aa76c244`.

**A caller may repeat an at-most-once post when Compze can prove its handler never started.** The proof is either
local, before sending could begin, or a complete rejection from the endpoint that received this attempt. Once the
receiver admits the call, a deadline, cancellation, broken connection or lost reply can all leave the caller
uncertain. The navigator sends each post once. The application decides whether and where to make another post.

Give each call one deadline and one cancellation token. Let the handler observe both. Put the decision to
admit or reject in the shared dispatcher, with separate lifetimes for remote calls and loopback. Maintain the exactly-once sender's
obligation until the inbox acknowledges durable admission.

## What goes wrong today

| Path | Consequence |
|---|---|
| The six `IRemotableTypermediaNavigator` members take only the tessage. `HandlerAvailability` bounds route lookup. `TypermediaTransport.SendAsync` supplies the transport client with no token. | A caller cannot bound the whole call. A pipe lease and a new connection each have a separate ten-second wait. Reading the reply can wait indefinitely. The HTTP client inherits a 100-second timeout, shorter than the sidecar's two-minute typing operation. [HttpClient.Timeout](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.timeout) |
| `TransportRequestHandlerMap` dispatches a `Func<TransportRequest, Task<string>>`. `TransportRequestController` leaves the HTTP request context before dispatch. `TypermediaHandlerExecutor` supplies `CancellationToken.None` on its void-tommand path. | Tuery, result-bearing tommand and void-tommand handlers all lack the caller's deadline and cancellation. |
| `NamedPipeTransportServer.StopAsync` disposes open streams, then joins the serving tasks. The ASP.NET Core server stops its host. Neither transport server's stop accepts the endpoint's stop token. | A handler can still commit after its caller loses the reply. A stuck handler can block the handover. The existing inbox stop registration reaches an exactly-once handler during this wait, but cannot reach a typermedia handler. |
| A busy pipe pool and a throwing handler both produce `TessageDispatchingFailedException`. A failed pipe connect and a lost reply both produce `PeerUnreachableException`. | Parsing exception text is the only way to distinguish some cases. An automatic retry after a lost reply could execute a post twice. |

The original TODO records the options. The Java sidecar would use this contract through its .NET participant.
Future TCP could reuse the pipe framing and its outcomes. Addressing multiple endpoints and discovering them across
machines have designs of their own.
[Original TODO](../TODO/remote-typermedia-calls-deadlines-cancellation-and-stopping.md) ·
[Java participants](../TODO/java-participants-through-a-dotnet-sidecar.md) ·
[TCP and discovery](../TODO/tcp-transport-and-discovery-across-machines.md)

## What the caller learns

| Evidence for this attempt | Caller observes | May another post duplicate this attempt? |
|---|---|---|
| No route, deadline expired waiting for capacity, connect failed before any request could be sent, deadline elapsed before send, or explicit rejection before execution | `TessageNotExecutedException`, including its more specific forms below | No. Choose a viable route and a still-valid budget. |
| The receiver closed admission before this request acquired it and returned the complete stopping reply | `EndpointStoppingBeforeExecutionException`, a `TessageNotExecutedException` | No. Wait for the successor or reconnect the explicit client, then post again. |
| A tuery handler threw, or a tommand handler threw and its unit of work rolled back. The receiver finished its permitted handling attempts and returned that failure, or the handler returned a result that could not be encoded | `TessageHandlerFailedException` with the receiver's exception type and detail as diagnostic text | The handler ran. A tommand's unit of work rolled back. Effects outside that transaction can remain. |
| A send might have reached the receiver and no definitive reply arrived, or the receiver cannot certify its outcome | `TessageOutcomeUnknownException` | Yes. Reconcile with application state before considering another post. |
| The caller's own cancellation wins before a definitive reply | `RemoteCallCanceledException`, an `OperationCanceledException` carrying the original token and `MayHaveExecuted` | Safe to repeat only when `MayHaveExecuted` is false. |
| Complete success reply | Return the result or complete the void post | The call succeeded. A local failure decoding a confirmed result surfaces as a serialization failure. Repeating the post would repeat completed work. |

Track the sender's phase inside the exchange owner. Prepare the request before the first possible application
write. Enter “possibly sent” **before** invoking that write, including on a reused connection. A failed write can
be partial. At the receiver, admitting a request means irrevocably taking responsibility for running its dispatch.
Only the pre-dispatch path may issue the stopping rejection. A handler throwing a similarly named exception can never
manufacture that proof.

One completion wins between a validated, complete reply and local abandonment. If the reply wins, return its
outcome even if the token is now cancelled. If abandonment wins, use the phase at that instant. Never overwrite an
unknown result with a late rejection or pass a late success to a different caller. A rejection of a second attempt says
nothing about an earlier unanswered attempt, even if both posts have the same `TessageId`. Typermedia has no
durable record to deduplicate those posts.

Caller cancellation throws `RemoteCallCanceledException` with the original cancellation token. Its
`MayHaveExecuted` property is false only with proof that the handler never ran. A caller can catch the .NET
`OperationCanceledException` normally and inspect the subtype when deciding about replay. Deadline expiry preserves the
typed execution outcome with a `TimeoutException` as its cause. Local validation, composition errors and request
serialization errors retain their own diagnostics.

## Deadline and handler execution

- **At the navigator.** A supplied deadline fixes its instant at construction. An omitted deadline is five minutes from
  entry, leaving room for the known two-minute call. Normalize to UTC milliseconds, rounding down. An already
  expired deadline or cancelled token ends a valid call before dispatch. Give route selection, waiting for capacity, connect,
  request write and response read the same remaining budget. A shorter route or connection timeout
  still wins its own phase. Use monotonic elapsed time for local waits. User-supplied synchronous serialization or
  projection code can only be checked at its boundaries.
- **At the router.** Pass the token into `TryAwaitConnectionsOrPeerMemorySatisfyingAsync`. If handler-availability
  timeout expires first, preserve the precise no-handler or multiple-handlers exception.
  `TypermediaClient.Navigator` still reports either routing error immediately. A caller repeating a rejected post
  resolves the route again. An explicit-address client can call `ConnectAsync` for the successor with the same
  `EndpointId`. Each attempt chooses exactly one handler.
- **At the receiver.** Read how long remained when the caller sent the call, and make the receiver's own instant of
  it when the call arrives. Reject an expired call before admission and arm a local timer for its remaining time.
  Link expiry, observed caller disconnect and forced endpoint stop into one token. A normal stop allows an admitted
  call to finish. The receiver's clock need not agree with the caller's. The receiver does not count the time the
  call was on its way. The caller still enforces its own budget, and a partition can delay notification at the
  receiver. The deadline bounds waiting and signals cooperative work. It cannot interrupt arbitrary application code.
  (Version 2 sent the caller's UTC instant, which a receiver whose clock was ahead rejected as expired:
  [version 3](multiplexed-named-pipe-transport.md#the-deadline).)
- **Inside the handler.** Pass the call explicitly through `TransportRequestHandlerMap`,
  `TypermediaRequestHandlers` and all three paths through `TypermediaHandlerExecutor`. Initialize the scoped
  implementation of `IRemoteTypermediaCall` before resolving any handler dependency. A handler can obtain it from
  its existing `IScopeResolver` or `IUnitOfWorkResolver`, or through the dependency-taking registration overloads.
  It can pass `call.CancellationToken` to an asynchronous operation and `call.Deadline` to a permitted onward call.
  Each retry scope sees the same deadline and linked token. Access outside a remotable call fails with an
  explanation. Tueries retain their transactionless scopes.
- **At a retry or commit.** Tueries run once. Tommands retain the receiver's maximum of five handling attempts in fresh
  units of work. Check cancellation before starting each attempt and before authorizing commit. Once any attempt has started,
  cancellation cannot yield a pre-execution rejection, even if a later attempt never starts. Stop retrying when the call
  token fires. Preserve the existing exclusion of `NoHandlerException`. A confirmed handler exception and rollback
  can be reported as handler failure. Ambiguous rollback or commit acknowledgement loss yields an unknown outcome.
  Serialize the result and validate its UTF-8 inside the tommand's unit of work. A failure at either step rolls back
  that attempt and returns a handler failure naming the cause. Preparing the result never retries the handler. A commit
  already under way can win a race with cancellation.
- **Loopback.** Use the same execution context, reply classification and result copying with a separate admission gate in
  `TypermediaLoopback`. Give the caller a cancellable wait on endpoint-owned execution, including a handler that
  blocks before returning its task. Track that execution and its scope to completion even after
  abandonment. `ICreateMyOwnResultTuery.CreateResult()` checks the budget before its caller-local fast path. It
  invokes no endpoint handler. Strictly-local navigation and this endpoint's administration API have their own
  contracts.

## Stopping an endpoint

Remote admission closes first, before retraction. The gate covers discovery, best-effort dispatch, exactly-once
inbox receipt and remote typermedia. Each request either acquires admission or gets the stopping rejection.
Loopback stays available through the inbox, administration-tevent and observation drains, so the endpoint can
complete the work it already owns. Before the observation drain, though, the stop closes the engine to units of work
that would begin publishing or sending: a loopback tommand whose handler would begin to then is rejected, as any such
unit of work is. Then close loopback admission, join its remaining executions and release the process lock. If a stopping phase throws, its cleanup still closes and drains loopback before disposal. A later
loopback call gets the same stopping rejection.

1. Retract the address. Have the transport continue to reject requests while admitted work drains. Requests already read on
   open connections, and new arrivals that reach the gate, can get the typed reply. A rejection creates no scope,
   inbox row, observer notification or handler execution. Once listeners close, a failed connect is evidence of no
   send. Losing a connection while sending or reading a rejection remains ambiguous.
2. Track admitted remote work through the handler or durable inbox receipt and the handoff of its terminal reply
   to the transport. Each transport owns its writes. A gracefully retiring pipe stops reading new requests and
   gives its outstanding bytes up to two seconds to finish on the connection's own task. Forced stop cancels
   those writes immediately. Endpoint stop joins the readers and application executions independently of the
   writer. Kestrel stops accepting connections and has up to two seconds to finish replies before aborting its
   connections. Forced stop interrupts the pipe connection and HTTP request immediately. A partial reply leaves
   the caller uncertain.

3. Use the existing 30-second inbox drain timeout as a shared grace period from the start of stop. The stop token,
   including an already cancelled token on a fatal stop, cuts that grace period short in any phase. Signal the
   typermedia calls and the inbox's own stopping machinery. Abort remaining wire waits. Finish or resolve durable
   writes already under way. Preserve the existing ordering of admission quiescence, inbox drain, administration
   and observation drains, and release of the process lock. Join the required work before releasing resources. The
   internal `IEndpointTransportServer` participates in these phases on both transports.
4. **If a handler ignores cancellation**, a deadline can release the caller, but another process cannot safely take
   ownership while that handler can still write. Give outstanding work a final bounded join (five seconds), including pending durable writes and cancellation callbacks. Run callbacks outside the admission lock.
   On expiry, fault the stop attempt with a `TimeoutException` identifying the outstanding work. Leave admission
   closed, retain the container and hold the process lock. One endpoint-owned continuation completes the stopping
   phases when the work actually exits. On an ordinary timeout, `Stopped` reports the failure after cleanup. On a
   fatal timeout, `Stopped` reports the failure and outstanding phase as soon as the final join expires. A repeated
   stop or disposal while still held reports the outstanding stop failure promptly. Disposal
   after quiescence can dispose the container on its caller's thread. Process termination is the host's available
   hard boundary. This requires changing today's disposal-on-stop-failure path.
   [Endpoint lifecycle](../../Endpoints/Endpoint.cs)

On a graceful handover, a call admitted just before the gate closed can therefore succeed on the retiring endpoint.
A call rejected just after closure can run on its successor. If the retiring process dies after committing but
before replying, the caller gets an unknown outcome. Re-advertisement alone proves nothing about that first call.

## Wire contract

Version 2 uses the existing seven request kinds. A typermedia request (kind 3, 4 or 5) also carries its deadline:
in version 2 as its UTC instant, a signed 64-bit Unix millisecond value, and since version 3 as the signed 64-bit
count of milliseconds that remained when it was sent. Kinds 1 and 2 retain the sender's `EndpointId`, sequence
number and declared predecessor. The `TessageId`, canonical type id, diagnostic payload type name and serialized
body retain their meanings. Consumer types still go through Compze's serializer.

| Response code | Meaning | HTTP status and body |
|---|---|---|
| 1 `Success` | Complete result, or the acknowledgement specific to this kind | 200, existing payload, including empty |
| 2 `HandlerFailed` | Receiver certifies handler failure | 500, exception type and detail |
| 3 `StoppingBeforeExecution` | Admission was closed | 503, empty |
| 4 `ExpiredBeforeExecution` | Receiver rejected an expired call before admission | 408, empty |
| 5 `RefusedBeforeExecution` | Other positive rejection, including an inbox awaiting the declared predecessor | 409, reason and detail |
| 6 `OutcomeUnknown` | Receiver cannot certify a terminal result, including an interrupted admitted call | 500, reason and detail |

**Named pipes.** Magnus approved the topic 64 design on 2026-12-02. Its frame assigns an exchange id to
every request, response and cancellation in the first version 2 release. It replaces the original lockstep
proposal here. The deadline, envelope, response codes and
meaning of the admission decision above apply to either carrier. [Multiplexed named-pipe transport](multiplexed-named-pipe-transport.md)

**HTTP.** Use versioned POST routes under `/compze/v2/`. Carry the deadline in `Compze-Deadline-Unix-Ms` alongside
the existing envelope headers. Every v2 reply carries `Compze-Protocol: 2` and `Compze-Outcome` with the numeric
code. (Version 3: the routes are under `/compze/v3/`, a reply carries `Compze-Protocol: 3`, and the deadline
travels in `Compze-Deadline-Remaining-Ms`.) Validate the code, status and complete body together. Error detail uses the existing problem-details
type/detail fields. A generic 503, gateway timeout, truncated result or malformed problem document after sending is
unknown. A connection refusal proven to precede every possible application write means the request was never sent.
Default to unknown where `HttpClient` hides the phase.

Use the call budget throughout reading the response, including error content. Disable `HttpClient.Timeout` for
budgeted typermedia exchanges and disable redirects. Use direct POSTs with a body and no application retry on
ambiguous loss. Capture `HttpContext.RequestAborted` before `RunOutsideRequestContextAsync`, then pass the token
explicitly. An abort signals the handler without importing the HTTP execution context. For both transports the
receiver's timer remains effective even if the disconnect signal never arrives.
[ASP.NET Core request abortion](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/use-http-context?view=aspnetcore-11.0#requestaborted)
·
[HTTP redirects](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.socketshttphandler.allowautoredirect)

**Mixed versions.** A new pipe client rejects a legacy pipe address before writing. A new server closes on the
first invalid preface byte, so a legacy kind byte cannot dispatch and the old client sees the broken exchange. A
new HTTP client discovers only through the v2 route. An old server's 404 there yields no usable advertisement. A
new HTTP server responds to requests on the seven legacy routes with a 426 problem document readable by the old client, before the
admission gate. Neither version retries on the other's routes. An unmarked reply on a business call to a
stale/reused HTTP address still gives the new caller an unknown outcome. Mixed peers may log discovery failures
until all participants upgrade. Their durable backlogs wait. A version 3 server responds to requests on the routes of version 2
as it does the legacy ones, and a version 3 pipe client rejects a version 2 pipe address.

## Exactly-once delivery, step by step

1. The outbox assigns a per-receiver sequence number in the transaction that saves the tessage. The single sender
   for that peer leads with the lowest outstanding sequence. Each attempt reuses its `TessageId`, receiver
   identity and sequence and recomputes its predecessor from durable rows. A successor address can serve the same
   `EndpointId`. Selecting a different receiver would start a different pair's stream.
2. Closing admission and acquiring it are mutually exclusive. If stop wins, no call into `Inbox.ReceiveAsync` is
   possible. If admission wins, finish the receive independently of the sender's timeout or disconnect. The inbox
   admits only against the declared predecessor and advances its high-water mark with the row. At or below the mark
   it acknowledges the duplicate. A missing predecessor is a retryable rejection. Admission queues observation and
   handling on first receipt only.
3. On a rejection, failed connect, partial write, missing reply or receiver failure the sender retains the head. It
   records a delivery-attempt failure and backs off. Cancelling the sending connection for stop leaves the outbox
   row undelivered for recovery. Only a complete success lets `MarkAsReceivedAsync` run, and only its success
   removes the head. If either process dies after durable admission but before sender bookkeeping, recovery sends
   the same row and receives the duplicate acknowledgement. If it dies before admission, the same retry admits it
   once. Nothing advances a later row around this one. Existing route registration/backlog loading and old-stream
   termination before replacement still apply.
4. An inbox acknowledgement promises durable receipt. Its handler belongs to the inbox from then on. Its claim,
   transactional effects and success mark commit together. With `HandlingOrder.Ordered` the head holds its place
   through failed handling attempts and backoff. The endpoint's `RetryPolicy` owns the deliberate terminal failure that unblocks
   the queue. A caller deadline, `RequestAborted`, a missing acknowledgement and an outbox delivery failure each
   leave that policy alone. Existing explicit choices of handling order and administrative retry retain their
   meaning.

**Where a stop races a failed mark.** `TryRecordFailedHandlingAttemptAsync` records the failed handling attempt and failing duration.
`MarkFailedExclusivelyAsync` serializes the later durable mark and release from the ready queue against `RetryExclusivelyAsync`. A
single check of the stopping token before recording the attempt leaves a window across both storage awaits and waiting
for the mark's turn. Order the permission to start each write with the coordinator's decision to stop inbox
handling. A write that already took its turn finishes or stops the endpoint. Recovery waits for its durable outcome. A stop that wins the turn
prevents the write from starting. Inbox handlers still have the ordinary graceful drain in which to finish.
[Handling a queued tessage](../../TessageBus/_private/Inbox/Inbox.HandlerExecutionEngine.Coordinator.HandlerExecutionTask.cs)
· [Coordinator](../../TessageBus/_private/Inbox/Inbox.HandlerExecutionEngine.Coordinator.cs)

| Last durable boundary | What must happen at stop or restart |
|---|---|
| Handler rolled back, stop won before recording the attempt | Leave the row `UnHandled` with its earlier history. Recovery enqueues it in admission order. |
| Genuine failed handling attempt recorded, terminal mark still waiting for its turn | Preserve the recorded history and the row's place. Recheck permission inside the mark's turn. A cancelled wait cannot release the next tessage. |
| Terminal mark in progress, acknowledgement uncertain | Stop dispatch before releasing the head. Recovery waits for the write to settle. A rolled-back mark leaves the head unhandled. A committed mark is authoritative even if its acknowledgement was lost. |
| Mark committed, queue release or notification still pending | Complete the in-memory release before allowing an administrative retry. Publish `ITessageMarkedFailed` after the durable mark. The startup scan re-enqueues unhandled rows and republishes recorded failed marks. A retry of a marked row re-enters at the tail through its existing serialized turn. |

### Best-effort delivery and discovery

Before reserving queue slots, the publisher validates the best-effort tevent's serialized representation. If UTF-8
encoding fails, it aborts the publishing transaction and throws `InvalidDataException` with the encoding cause.
Each subscriber's stream continues in order. For a queued tevent,
preserve the existing best-effort policy. `BestEffortDeliveryStream` dequeues once and never resends that tevent,
including a proven rejection. A queueing peer drops the one in-flight tevent, records the loss and retains the tail
in publish order. It waits for a successful, tessage-free discovery probe or a replacement connection. A
`DoNotQueueTeventsFor` peer drops the failed tevent and queued remainder together. A stop that cancels an
already-dequeued send accounts for that tevent once, joins the outgoing loop and preserves the peer's queue policy
on detach. Receiver-side handling already admitted runs independently of that sender's disconnect. Best-effort
handler failures continue through the receiver's exception reporter. A probe proves reachability only. It cannot
establish when a previously disconnected handler finished.

Reuse one **internal** classification at the exchange boundary for all non-success outcomes in the wire table and
all transport-phase failures. The navigator and the explicit client's discovery call translate it to the public
exceptions. All four sites below must consume that classification in the first increment that emits it. A new
outcome escaping any of the four today can stop the endpoint.

| Current filter at the baseline | Policy |
|---|---|
| `TessagingRouter.ReconcileConnectionsAsync` (line 167) | A failed discovery exchange or incompatible peer leaves the address unconnected. Retry on reconciliation. A local storage failure recording a valid advertisement still takes the fatal path, as does discovering another instance of this endpoint that is newer, or of an exactly-once endpoint: see [when two instances of an endpoint meet](../when-two-instances-of-an-endpoint-meet.md). |
| `BestEffortDeliveryStream.SendLoop` (109) | Apply the declared drop policy, including a stopping rejection. |
| `BestEffortDeliveryStream.DropTheInFlightTessageAndPauseUntilThePeerAnswersAProbe` (167) | Any unsuccessful probe leaves the stream paused. A locally cancelled connection exits. |
| `ExactlyOnceDeliveryStream.TrySend` (164) | Any unsuccessful exchange retains the durable head. A locally cancelled connection exits. Sender storage, bookkeeping and invariants are outside the exchange classification. |

The streams and discovery share physical connections with typermedia. Their transport cancellation tokens end
their own local exchanges. Thread the reconciliation token through `TessagingConnection.InitAsync` as well. Its
discovery call currently omits the token, so a held advertisement reply can stall the join in
`TessagingRouter.StopDeliveryAsync`. Only typermedia carries the caller's deadline and links caller loss to
handler cancellation.
Abandoning one typermedia call leaves the other calls on its pipe alone. A transport receipt or retry never marks an inbox tessage
failed. [Delivery and ordering](../tevent-delivery-model.md) · [Peer queue policies](../peers.md)

## Public API

All six existing navigator members gain the trailing parameters
`CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null`. The table lists every public
change, including the forwarding entry points. Optional parameters preserve ordinary source calls. Changing
signatures requires rebuilding implementations and binary callers, and some method-group conversions need a
forwarding lambda.

| Type and member | Why a consumer needs it |
|---|---|
| `IRemotableTypermediaNavigator.PostAsync`, `Post` | Bound a void tommand in either calling style. |
| `IRemotableTypermediaNavigator.PostAsync<TResult>`, `Post<TResult>` | Bound a tommand whose result the caller awaits or reads synchronously. |
| `IRemotableTypermediaNavigator.GetAsync<TResult>`, `Get<TResult>` | Bound a remotable tuery. |
| `NavigationSpecification.NavigateOn`, `NavigationSpecification<TResult>.NavigateOn` | Take the same two arguments for a composed navigation. Resolve one deadline at entry and pass it through every step. |
| `NavigationSpecificationTessageExtensions.Navigate`, `NavigateAsync`, generic and void forms | Forward both arguments when executing a navigation through the navigator. An outcome describes the failing step. Earlier successful posts stay committed. |
| `NavigationSpecificationTessageExtensions.PostOn<TResult>`, `GetOn<TResult>` | Forward both arguments on the direct tessage entry points. |
| `TypermediaClient.ConnectAsync(EndpointAddress)` | Same signature. Use the same typed exchange failures for discovery. A failed discovery attempt installs no route and can be repeated safely. |
| New `RemoteCallDeadline`, with constructors accepting a `TimeSpan` or `DateTimeOffset`, factories `Seconds` and `Minutes`, getter `Instant`, and value equality | Express a deadline as a duration from construction or an absolute instant and pass the same value onwards. Since version 3 the instant is one on the clock of the machine that holds it: a receiver makes its own. Working sname for review. |
| New `RemoteCallCanceledException : OperationCanceledException`, with getter `bool MayHaveExecuted` | Preserve .NET cancellation while letting callers determine whether replay can duplicate work. Working sname for review. |
| New `IRemoteTypermediaCall`, with getters `RemoteCallDeadline Deadline` and `CancellationToken CancellationToken` | A handler can see its effective instant and stop work, using its existing scope. |
| New `TessageNotExecutedException` | Catch the whole class of safe-to-repeat attempts, including deadline expiry while waiting for capacity. |
| Existing `NoHandlerForTypermediaTypeException` and `MultipleHandlersForTypermediaTypeException` derive from `TessageNotExecutedException` | Existing specific catches still work. One catch suffices for proof that routing never started a handler. |
| New `EndpointStoppingBeforeExecutionException : TessageNotExecutedException` | A caller can distinguish handover from other rejections without parsing text. |
| Replace `TessageDispatchingFailedException` (including its public string constructor) with `TessageHandlerFailedException` | Catch a receiver's confirmed handler failure, including when served through loopback. |
| Replace `PeerUnreachableException` with `TessageOutcomeUnknownException` | Catch uncertainty about the effect or result of an attempt. A failed connect moves to the proven-not-executed case. |
| `IEndpoint.StopAsync(CancellationToken)`, `Stopped` and inherited `IAsyncDisposable.DisposeAsync` | Same signatures. Stopping governs admitted calls as well as the inbox. The stop attempt can time out while the endpoint still owns outstanding work. `Stopped` distinguishes eventual release. |

The new exception types inherit diagnostic members from `Exception` and have internal constructors. The new
interface and exceptions live in `Compze.Tessaging.Typermedia`. Admission, timers, reply codes, stream
classification and transport context are internal.

## Alternatives and costs

| Alternative | Trade-off behind the proposal |
|---|---|
| Local `WaitAsync` only, or an application cancel tommand | The former leaves the receiver working. The latter requires an application protocol and can queue behind the call it must cancel. An exchange-addressed cancellation can pass waiting calls on the pipe. |
| Relative timeout renewed at each hop | Easy to express on one host, but a route wait, a retry and a forwarded call can each spend the original budget. One absolute instant composes and makes clock skew visible. |
| The caller's UTC instant on the wire, as version 2 had it | Simple, and equal on both sides. But what "makes clock skew visible" meant in use is that a receiver whose clock is ahead rejects calls as expired. Version 3 sends the time that remained at the send, and each machine maintains one instant of its own, so the budget still composes. The receiver does not count the time on the way. |
| A bound navigator carrying a deadline, or deadline/token overloads for each handler registration | A bound navigator saves forwarding signatures at the price of another navigator lifetime and rules for rebinding. A scoped call interface already fits both handler registrars and dependency-taking overloads. |
| Automatic failover, or receiver deduplication for every typermedia post | Automatic replay after uncertainty can duplicate effects. A deduplicated request/reply protocol needs durable result storage and a retention policy. The stopping rejection gives the caller the narrower proof it needs. |
| Retain a rejected best-effort tevent at the front | It could safely be sent on that proof, but stop, detach, reconnect, overflow and tracker accounting would all have to transfer ownership of the head. Retain today's explicit loss policy. |
| Dispose a handler's dependencies when its stop deadline elapses | Bounds stop time by allowing a live writer to overlap its successor. Faulting the stop and retaining ownership can delay handover, while preserving the process-lock guarantee. |

## Implementation increments

1. **Introduce the outcome boundary.** Replace the catch filters in all four consumers together, preserving
   previous wire behavior behind the boundary. Specify through endpoint APIs that an unavailable peer leaves the
   endpoint running and a local invariant failure still faults `Stopped`.
2. **Version both transports and place the admission gate.** Use the default deadline internally until callers can
   supply one in increment 3. Exercise mixed versions both ways, a complete stopping
   rejection, a lost rejection, predecessor rejection and an unmarked HTTP 503. With two real endpoints, hold an admitted
   handler, start stop, then show that a later rejected post has zero handler entries and can run once on the
   successor.
3. **Carry deadline and cancellation from every navigation entry to each handler shape.** Exercise route and capacity
   waits, an expired arrival, disconnect during execution, loopback and explicit-address clients. Use a held
   handler to verify cancellation at the receiver and a separate live call to verify isolation. Race success with
   cancellation on a pipe carrying other calls and check which result each caller receives. Count
   attempts and committed effects across handler failure, cancellation, commit ambiguity and lost reply.
4. **Complete bounded stop and durable recovery.** Exercise graceful, already-cancelled and fatal stop, including a
   handler that ignores its token. Verify when a successor can acquire the process lock. Interrupt delivery on both
   sides of durable receipt and sender acknowledgement. Fail a handler, race stop with recording its handling attempt, terminal
   mark and administrative retry, then restart with the same storage. Assert committed tessage ids, order, failed
   history and notifications through the bus and administration API. Exercise queueing and opted-out best-effort
   peers and failed probes on the same transport.
   Kestrel now gives final replies a two-second graceful drain. The shared admission specification also verifies that
   a forced stop can finish while the transport reply delegate is pending.

Use black-box specifications on named pipes and ASP.NET Core for the shared behavior. Coordinate through handlers,
transactions, observed tevents and process lifetime. Where a lost reply must be forced, control bytes at the public
transport address. Use observable barriers for interleavings. A timing-only race cannot establish which side won.

## Decisions by Magnus on 2026-12-01

Magnus approved implementation on topic 40. Compze's raigent forwarded these decisions.

1. The default deadline is five minutes. A caller can specify a duration or instant through the small deadline
   type. Its instant is fixed when constructed. The handler receives the same type for onward calls.
2. The cancellation token precedes the deadline on all six navigator members and the navigation specification
   entry points, following Compze.Threading's ordering.
3. Caller cancellation follows the .NET `OperationCanceledException` convention and exposes the execution
   outcome. Deadline expiry continues to report its typed execution outcome. The implementation uses
   `RemoteCallCanceledException.MayHaveExecuted` for the two possible states at abandonment.
4. An endpoint retains its process lock while an uncooperative handler can still write.
5. The accepted public snames are `TessageNotExecutedException`, `EndpointStoppingBeforeExecutionException`,
   `TessageHandlerFailedException`, `TessageOutcomeUnknownException` and `IRemoteTypermediaCall`.
   `RemoteCallDeadline` and `RemoteCallCanceledException` carry `review-naming:` for Magnus's pass.

On 2026-12-02 Magnus decided that the deadline no longer travels as an instant (topic "TCP: a deadline needs the two
machines' clocks to agree", and compze-owner-rep's topic on reconsidering it): "Clock skew is not a rare edge case I
would not think, more like very common". Version 3 of the wire carries the time remaining.

## Independent review decisions, 2026-12-02

Validate the outbox's serialized representation before saving it and reuse it for live delivery and recovery. An
unencodable representation aborts the sending transaction with an InvalidDataException naming the tessage and its
encoding cause.
Prepare each pipe request before claiming its id. Prepare a typermedia tommand's result before commit. The
receiver can then certify rollback if preparing the result fails. Preserve an existing failure's outcome if only
its diagnostic is unencodable. A failure encoding an unexpected success payload after that boundary is unknown.
An unmapped type id, an unreadable typermedia body or a missing handler map registration is a pre-execution rejection. An invoked handler that reports a missing nested
handler has executed and fails without a receiver-side retry. A definitely unwritten call can move to one shared
replacement connection under its original budget. The per-peer capacity gate is a semaphore. The delivery streams
continue to own the order of their tessages.


## Increment 4 verification

The inbox orders permission to write a failed handling attempt after reading the exception detail, and permission to mark
it failed inside the same turn that excludes administrative retry. Both decisions observe the cancellation
published when dispatch stops. A failed acknowledgement now stops the endpoint. The recovery scan acquires locks before reading
the backlog, so a predecessor still settling its transaction cannot leave recovery with stale retry history or an
apparently unhandled head. The handling claim also waits for a writer that acquired its lock after the scan.

The shutdown specifications stop before the write recording the failed handling attempt and while the terminal mark waits for its turn.
Both cases restart the two unhandled rows on the same storage and check their prior history and admission order.
The SQL specifications hold real transactions open across recovery and verify the backlog after commit and rollback.

The inbox engine specifications distinguish a handling transaction that committed despite a failed scope disposal
from a lost acknowledgement of a failed handling attempt or terminal mark. The first unblocks the queue because its conditional
update recording the failed handling attempt returns zero. The other two stop dispatch with the committed record or mark intact.

The exactly-once delivery stream is stopped before posting its head, after durable receipt with the reply
withheld, and on either side of the sender's durable receipt mark. These specifications restart the stream from
the same two outbox rows and compare its attempts with the receiver's committed ids. A queueing best-effort
stream is held through a failed probe and resumes on a successful one. A peer declared not-queued-for drops its
queued remainder and sends the next publish without probing.

A held handler verifies both an explicit forced stop and a fatal stop. A competing endpoint tests the process
lock during a final-join timeout and after a writer-joining phase failed. A timeout alone lets stopping continue
toward a clean release. A failed writer join leaves the process lock held until process exit. Expiry of the
final join is logged at Critical, with the phase. Magnus agreed on topic 40, forwarded by compze-owner-rep, that a fatal failure
must be visible while work is still running. After the final join expires the endpoint and host fault their
public `Stopped` tasks, including when a fatal failure arrives during a previously timed-out stop. An independent
completion signal governs resource release. The exactly-once inbox and the process lock retain their existing
write, ordering and handover boundaries. A later stop or disposal can report additional cleanup failures.

Kestrel's graceful handoff is exercised with concurrent real HTTP calls, and a forced stop with a held HTTP
handler aborts the caller's exchange. The exact two-second reply-drain cutoff has no timing-independent
specification. Kestrel and the operating system can buffer the complete response before the client reads it.
The dispatcher-level pending-delegate specification establishes the application drain boundary only.
