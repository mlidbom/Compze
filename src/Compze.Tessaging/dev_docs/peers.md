# Peers: what an endpoint knows about the endpoints it works with

This document takes a developer who is new to the Tessaging code from zero to understanding peers — the
endpoint's registry of known peers and how the endpoint uses it:
tevent fan-out membership, tommand receiver binding, queue-while-down, the advertisement lifecycle,
and handler availability (waiting sends and readiness). It is a companion to
[Tessaging](tessaging.md), which introduces the communication model, and to
[the tevent delivery model](tevent-delivery-model.md), which explains the delivery guarantees the peer registry
feeds.

## The concepts

- **A peer** is another endpoint, as seen from this one: the unit of identity (`EndpointId`), lifecycle
  (first contact → advertisement updates), and expectation (`RequirePeers`). An endpoint
  is never its own peer — its own handler map serves its tessages in-boundary.
- **`Peers.KnownPeer`** describes one peer: its identity and its last-known
  **advertisement** — which remotable tessage types it handles and subscribes to, one advertisement
  covering every tessage kind, typermedia types beside TessageBus ones.
- **`_internal.IPeerRegistry`** tracks known peers and the types they serve.
- **`Discovery.IEndpointRegistry`** lists current addresses for discovery.

The governing principle, in one line: **do not lose information unless it cannot be avoided. Dropping to a
lower guarantee is opt-in, never a default.** Two endpoints that converse without exactly-once guarantees
still depend on each other and know each other; endpoints whose relationships are genuinely disposable are
the edge case, declared per relationship (`DoNotQueueTeventsFor`), never assumed.

## Known peers

- **Written from the discovery flow**: every advertisement fetch records the peer — creating it on first
  contact, replacing its stored advertisement wholesale on every later fetch
  (`IPeerRegistry.RecordAdvertisementAsync`). The router records every advertisement *before* it builds
  routes from it, so a live connection always belongs to a known peer, never the reverse.
- **Mirrored in memory, loaded at start**: reads (`IPeerRegistry.Peers`, `IPeerRegistry.GetSubscriberIds`, `IPeerRegistry.GetHandlerIds`) are served
  from memory; the backing store is loaded in the endpoint's listening phase.
- **Durability follows the tier**: on an exactly-once endpoint the peer registry uses the endpoint's prefixed
  table-set (`DurablePeerRegistry`) and survives restarts on both sides; on a database-less endpoint it
  lives for the life of the process (`ProcessLifetimePeerRegistry`), and the `EndpointBuilder.RequirePeers` declaration
  specifies required peers across restarts.
- **Known isn't discovered.** A peer loaded from the store is known by what it last advertised to an earlier process. It is
  *discovered* once its advertisement has been recorded since this endpoint started. `KnownPeerMap` knows which are.
- **Absence is not a lifecycle event.** Crash, liveness pruning, clean stop with retraction: none of them
  remove a known peer. They affect connections and delivery timing only.

## How known peers affect delivery

### Exactly-once tevent fan-out: membership follows known subscriptions

An exactly-once tevent's receivers are every known peer whose stored advertisement subscribes to it
(`IPeerRegistry.GetSubscriberIds`, matched by the same wrapper-type assignability the router's routes use) — never the
connections that happen to be live at publish time. The outbox stores the selected receivers with
the tevent in the publishing transaction. A disconnected peer's next connection loads the recovery
backlog for that peer. A subscribing peer that is down at publish time — a routine
rolling restart — receives the tevent on its return.

**A required peer that isn't discovered** (`EndpointBuilder.RequirePeers`) has every other exactly-once tevent *held* for
it: stored like those it is known to subscribe to, and marked. Its advertisement then decides which it gets, and the rest
are deleted. So a peer that is deployed for the first time, or that comes back in a build that subscribes to more, gets what was
published since the publisher started:
[holding exactly-once tevents for required peers](holding-exactly-once-tevents-for-required-peers.md).

### Tommand receiver binding: bind at send, to one specific receiver

An exactly-once tommand binds to its one specific receiver at send time — the live handler when one is
connected, otherwise the sole known peer whose advertisement handles the type (`IPeerRegistry.GetHandlerIds`) — and
every tessage between a sender and a receiver rides that pair's single ordered, receiver-deduped delivery
stream: **exactly-once in-order holds by construction**. Consequences:

- A known-but-down handler receives the tommand on its return; the send never explodes on downtime.
- A bound tommand never enters another endpoint's stream: when a handler endpoint is replaced by a
  successor with a new `EndpointId`, in-flight tommands wait for their bound endpoint while new sends bind
  to the live successor. A tommand stranded by its receiver's permanent departure awaits explicit
  resolution ([removing known peers](#removing-known-peers-future-design-deliberately-unimplemented)), never redelivery by inference.
- Several known handlers with none live is a diagnosable condition (a replacement whose retired peer
  is still known): the send waits — the moment one of them connects, binding to the live one is
  correct, so waiting legitimately resolves the ambiguity — and only a timeout throws
  `MultipleHandlersForTessageTypeException`, naming the peers and the remedy: bring the current handler up.
  The exception is internal on purpose: it reports a deployment to fix, not a condition for callers to catch
  and recover from.
- A tommand served by the sender's own handler map executes inline or, for a deferred handler, through
  the local inbox. Neither path binds to a remote peer.

### Best-effort queue-while-down: best effort means best

Every known subscriber has an in-memory queue on the publisher (`BestEffortTeventQueues`) that
outlives connections: tevents published while a known peer is down accumulate in publish order and drain on
its return. A delivery failure *pauses* the stream whole — the one tevent in flight is dropped, loudly;
everything behind it stays queued in order; draining resumes when the peer responds to a tessage-free probe
(the endpoint-information query) or reconnects. The tier's loss surface is exactly: that single in-flight
tevent, publisher crash (memory is memory), and queue overflow.

- **The bound is size-based and generous: 10,000 tevents per peer.** Overflow fails the publish loud
  (`BestEffortTeventQueueOverflowException`, naming the peer and the bound) — backpressure loses nothing
  while shedding does. The reservation is taken inside the caller's transaction; rollback releases it.
- **`RequirePeers` queues before first contact**: everything published before a required peer's first
  advertisement is held — in order, within the bound — and the subset matching its subscriptions delivers
  when it is first discovered. Startup ordering stops mattering: nothing a required peer should see is lost to the
  discovery race.
- **`DoNotQueueTeventsFor` is the per-peer opt-down**: ephemerality is a property of the *relationship*,
  not the endpoint. A declared peer is delivered to only while connected; a delivery failure drops its
  stream whole. It is about best-effort tevents alone. So an exactly-once endpoint can declare the same peer with
  `RequirePeers`, which then holds only the exactly-once tevents: the peer has no best-effort queue that awaits first contact.
  A best-effort endpoint that declares a peer with both is refused as it is built (`BestEffortEndpointBuilder`), since requiring the
  peer would do nothing there.
- **Request/response is excluded from queueing**: tueries and typermedia tommands have a caller awaiting a
  result — they get a timeout (below), never a queue.

## The advertisement lifecycle

- **First contact**: connecting to a newly discovered endpoint creates its peer entry. Everything published
  before first contact is out of scope by definition — except tevents held under `RequirePeers`, which
  exist precisely to bridge it. Nothing can be bound to a peer before it is first known — binding requires the
  peer to be known, and discovery records the peer — so first contact finding rows already bound
  to the peer's id is an invariant violation. What is held for the peer isn't bound to it, and is resolved once its
  advertisement is stored.
- **Update**: every advertisement fetch replaces the stored advertisement wholesale. The peer registries
  notify the `IPeerLifecycleObserver` component set from inside the recording, consequences-first: the
  observers reconcile — in transactions of their own — before the advertisement is saved, and the in-memory
  mirror learns the peer last, so nothing binds to an advertisement that is not yet durable. Always before
  the peer's connection loads its recovery backlog, so what is stranded never enters a delivery stream. Once the
  advertisement is in effect, in the store and in memory, the observers are notified once more
  (`IPeerLifecycleObserver.AdvertisementInEffectAsync`): the outbox then resolves what it holds for the peer. A
  crash between the steps loses nothing: reconciliation reruns on the peer's every later advertisement, and
  the next fetch records the advertisement again — the same rerun that covers a publish racing the
  recording. The one recording that can wait behind an open domain transaction is a replacement with
  something to strand — stranding writes the domain database; first contact and a growth never do.
- **Shrink**: a shrunk advertisement is the peer's own explicit declaration — an unsubscribe by the
  subscription's owner, nothing like absence. The outbox reconciles the peer's undelivered rows against
  every replaced advertisement: undelivered tessages of types the fresh advertisement no longer serves are
  **stranded** loudly (`IsStranded` on the dispatching row, excluded from the recovery backlog, never
  auto-un-stranded), retained and visible, never destroyed, awaiting explicit resolution
  ([removing known peers](#removing-known-peers-future-design-deliberately-unimplemented)). One the peer had admitted before its
  acknowledgement was lost is recorded as received once the peer reports admission as it rejects the next delivery (see Ordering in
  [the tevent delivery model](tevent-delivery-model.md)). Only the stranded rows themselves stay: what is delivered after them is
  deleted from the outbox like anything else. The warning names the kind:
  - **Tevents**: the subscriber renounced interest — the tevents lost their audience by that audience's
    own choice.
  - **Tommands**: someone commanded an action that now has no handler — almost certainly a deployment
    error. The tommand is bound to its receiver, so a successor does not automatically receive it.

## Removing known peers: future design, deliberately unimplemented

There is no operation to remove a known peer today. A speculative decommission act existed and was deleted 2026-07-24 — it
bulk-destroyed exactly-once content, had no reviewed design, no admin surface, and no consumer beyond its
own tests. What its deletion leaves is safe, since nothing is lost and everything is loud or inert:

- **Once discovered, a peer remains known indefinitely.** A retired handler-replacement peer leaves several known handlers
  for its tommand types until the current handler is live, which `MultipleHandlersForTessageTypeException` names.
- **A required peer that never arrives** has its first-contact hold grow. Best-effort, until the queue bound fails publishes
  loudly, with `BestEffortTeventQueueOverflowException`: backpressure, not silent growth. Exactly-once, without a bound, as
  what waits for any known peer that is down does: the log says at each start how many tevents are held, and warns at 1,000
  and at each tenfold of that.
- **Undelivered exactly-once tessages for a peer gone for good** wait in the outbox indefinitely, as inert rows.
- **Stranded tommands** are retained and visible indefinitely.

The design that will replace it is staged, never big-bang, and the exactly-once tier never destroys content:

1. **Obsolete subscriptions end through the advertisement lifecycle,** as they do today.
2. **Orphaned tessages are resolved explicitly, per kind.** Tevents that lost their audience may be archived. A tommand is
   a required domain action: resolving one that will never execute, by executing it elsewhere, cancelling it formally or
   archiving it with a recorded decision, is a deliberate act per tommand or per type, never a bulk sweep.
3. **An archive table-set is the destination of every "this will never be delivered" determination:** the rows move there
   in one transaction of the same database, queryable and never deleted. The report of every resolving act points into it.
4. **Decommission, if it returns, is the last step:** it rejects the request while anything is owed, then removes the peer
   from the known peers. That rejection makes rows owed to a never-met peer impossible, which is what makes the
   first-contact assertion in `Outbox.PeerLifecycleObserver` a true invariant.
5. **Removing a retired endpoint's storage,** its table-set and catalog entry, rejected while its process lock is held,
   belongs to the same surface: see the todo at `ITessagingSqlLayer.IEndpointCatalogSqlLayer`.
6. **All of it surfaces through the administration bus,** as its increments 6 and 7, built when something real consumes
   it: [the administration bus's design](TODO/tessaging-administration-bus.md).

## Handler availability: waiting sends and readiness

Request/response cannot defer — a caller is awaiting a response only a live handler can produce — so its
levers are how long a send waits, what the failure says, and what an application can await up front. Two
composing mechanisms:

### Waiting sends — implicit, per-call, a timeout

A send whose type has no live, unambiguous route right now does not explode. It waits — through
`IHandlerAvailability`, a condition wait on the router's state (the availability condition is re-evaluated
the moment the routes or the peer registry could have changed, never polled) — for the world to become right:
a first contact, a known peer's return, an ambiguity resolving. Then it proceeds normally, the instant the
world does.
This is what absorbs steady-state churn: a handler endpoint restarting mid-day creates a seconds-wide
window with no route, and calls in that window wait it out.

A request/response send can also find a route whose endpoint can't execute it any more. When the call certainly wasn't
executed, `WaitingTypermediaSend` has it wait for another route and sends it again. The transport says which it was, in the
`PeerExchangeFailedException`:

- **The endpoint rejected the call because it is stopping** (`PeerExchangeFailedException.IsPeerStopping`).
  `ITessagingRouter.CloseTypermediaRoute` closes the route for good, since a stop is final.
- **No process could be reached at the endpoint's address** (`PeerExchangeFailedException.IsPeerUnreachable`), such as
  during the second it can take until a reconciliation pass notices that a process has crashed.
  `ITessagingRouter.SuspendTypermediaRoute` closes the route until the same process responds to discovery again.

Both close the *connection* for calls, not the address, since the endpoint's next process can listen at the same address:
while such a connection's address is registered, every reconciliation pass asks who listens there. Neither touches the
connection's delivery streams, so exactly-once and best-effort delivery don't depend on it.

A call whose outcome is unknown is never sent again, except a tuery whose connection was lost
(`PeerExchangeFailedException.IsConnectionLost`), once for each call. `WaitingTypermediaSend` asks it again at once, and closes no
route first: a lost connection doesn't say whether the process is gone, and asking again shows it. A process that is gone
can't be reached, which is the second case above. A stopping process can't use up the one retry, since it negotiates no new
connection once it has begun to close the ones it has. When the call then ends without an answer, it reports an unknown
outcome, whatever ended it, since the tuery may have been executed the first time.

- **The timeout is the endpoint's handler-availability timeout**: a flat 30 seconds unless the
  composition declares otherwise (`EndpointBuilder.SetHandlerAvailabilityTimeout`). It covers all the waits of one call
  together. The time an endpoint has the call before it rejects it doesn't count; the time spent failing to connect does
  (`HandlerAvailabilityTimeout.Countdown`).
- **The no-handler exception family says that waiting failed, or could not help**
  (`NoHandlerForTessageTypeException` / `NoHandlerForTypermediaTypeException` /
  `MultipleHandlersForTessageTypeException`, the last internal on purpose): it is thrown when the timeout expires, and
  at once when the endpoint is stopping. The failure is classified from the same snapshot whose check ended the wait,
  distinguishing **known-but-down** (naming the
  known peer that serves the type and is down) from **never-seen** (nothing this endpoint has discovered
  serves the type — naming the probable deployment error).
- What still throws immediately is *different exception types entirely*: programming-error-shaped failures
  (a non-remotable type, an unmapped type, a message-type-rule violation — waiting only delays the stack
  trace) and request/response sends once the endpoint has stopped.
- **An exactly-once tommand sent during shutdown binds as before it.** The stop drains the inbox after it has stopped the
  router, so a handler can send one then. It binds to the handler that was connected as the router stopped, otherwise to
  the sole known one, and is only stored: the next start numbers it, after everything committed to that receiver before
  it, and delivers it. With no such receiver the send throws at once, since the endpoint can't discover one any more.
- **A request/response send during shutdown takes the routes that are live, and once the router has stopped, those that were
  live as it stopped.** The connections that
  carry it stay open until the container is disposed, so what the stop waits for, such as a tevent observer, can still call
  other endpoints. The stop closes the routes (`ITessagingRouter.CloseTypermediaRoutes`) when it closes the typermedia
  loopback: once the last work that it waits for has ended, or has outlived its final join.
- **No send outwaits its own endpoint's stop.** From the moment the stop is requested
  (`ITessagingRouter.OnStopRequested`), a send that finds no route or receiver fails at once, also if it was already waiting.
  A call that was sent in vain before fails with what it last failed with, whatever routes there are by then. The stop drains the handlers of the calls it
  has admitted before it stops the router, so a handler that waited for another endpoint would hold the stop up for as long
  as the timeout. The cost is that an endpoint that would have connected while the stop drains is not waited for.
- **The exactly-once cold-start bind waits too**: a tommand sent before its handler was discovered waits for
  the first contact and *then* binds — the wait strictly precedes the one bind-at-send, so the pair's
  single ordered receiver-deduped stream is untouched and exactly-once in-order holds unchanged.
- **The pure client fails immediately**: `TypermediaClient`'s connections change only by its own
  explicit connects, so there is nothing to wait for.

### Readiness — an explicit awaitable

`IEndpoint.AwaitReadinessAsync(ReadinessTypes, cancellationToken?, timeout?)` completes when the endpoint can reach a handler
for every named type: its own handler map serves it (in-boundary counts as available), an exactly-once tommand
type has a bindable receiver, or a request/response type has exactly one live route — precisely the
availability a send would not have to wait for, so the two mechanisms compose instead of overlapping.

- **Awaited on types, never on peers** — deployment topology stays out of application code. The type sets
  come from the reflection factories `ReadinessTypes.FromAssemblyContaining` and `ReadinessTypes.FromNamespaceOf`, which admit only the
  remotable single-handler kinds; a set that is empty or would include anything else fails loud at
  composition. Tevents are excluded — multi-subscriber, no "available" concept, fully served by the
  queue/persist machinery above.
- **What readiness buys that waiting sends cannot**: who pays the wait (front-loaded to startup instead of
  the first unlucky caller), operations integration (an orchestrator's readiness probe wires to it), and
  fail-fast policy (a misdeployment surfaces once, at boot, instead of as every call timing out forever).
- A timeout throws `EndpointNotReadyException`, naming every type still unavailable
  with the known-but-down vs never-seen wording per type.

### Structurally excluded, by construction

`ILocalTypermediaNavigatorSession` is a different type that never crosses the wire, so in-process
navigation cannot race discovery; and a "self" send does not exist remotely at all — a locally handled tommand
executes inline in the sender's execution, so it has nothing to wait for.

## Where the behavior is pinned

`test/Compze.Tessaging.IntegrationSpecifications/Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler/`
holds the known peer specifications (`Peer_registry_tests`, `Tevent_delivery_to_peers_that_are_down_tests`,
`Tommand_receiver_binding_tests`, `Advertisement_shrink_tests`);
`test/Compze.Tessaging.IntegrationSpecifications/Hosting/` the queue-while-down, best-effort required-peer, and opt-down specs;
`test/Compze.Tessaging.Specifications/ExactlyOnce/RequiredPeers/` the exactly-once tevents held for required peers;
`test/Compze.Tessaging.IntegrationSpecifications/` the readiness and exactly-once-bind-wait specs; and
`test/Compze.Tessaging.Specifications/Typermedia/` the typermedia waiting-send specs.
