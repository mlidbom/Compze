# When a best-effort subscriber needs to reread its publisher

**Recommend one subscriber callback for both startup and recovery, registered by publisher.** Its first call tells the subscriber that the publisher has installed
its subscriptions and can deliver to it. A later call asks it to read again because its view may have missed a
committed change. Both calls run the same application code. A publisher must be able to cause the second call even
when the lost tevent was the last thing it will ever publish.

The price is one small exchange per start or coalesced gap on a healthy path. An ordinary successful delivery carries
zero extra bytes. Closing the race with a transaction already in progress costs a comparison at commit, including a
completion callback when a publish had no takers. Skipping serialization for those publishes is the largest measured
opportunity in Cloyd's case.

For Cloyd, the baseline is the result of the topic-list tuery against the hub. Reading it can restore a topic that
a missed snapshot would have added, and remove a list that disappeared. Compze knows when to ask for this read.
Only Cloyd knows which resource to read and how to install the answer alongside incoming tevents.

## What the two endpoints know today

These are the paths at `b3be1782f`. The two failure policies are materially different.

| What happened at the publisher | What happens to best-effort tevents |
|---|---|
| An ordinary remembered subscriber is down | Its queue retains committed tevents. A failed send loses the one in flight. The stream retains the tail and waits for a successful endpoint-information probe or a replacement connection. |
| A subscriber in `PeersNotQueuedFor` is down | Its detached queue declines tevents. An attached stream that fails a send drops the in-flight tevent and the queued tail. It can send the next publish on the **same logical connection**. Detaching also discards its unsent tail. |
| A required peer has never been met | Its queue holds everything. On first contact the advertised subscriptions select what to retain. An ordinary, previously unknown subscriber has no such queue of held publications. |
| The publisher process ends | In-memory queues and any unsent evidence of a gap go with it. A publisher starting under the same `EndpointId` must establish delivery afresh. |

[Delivery guarantees](../../src/Compze.Tessaging/_docs/delivery-guarantees.md) ·
[BestEffortDeliveryStream](../../src/Compze.Tessaging/_private/Routing/TessagingConnection.BestEffortDeliveryStream.cs) ·
[PeerQueue](../../src/Compze.Tessaging/TessageBus/_private/BestEffortDelivery/BestEffortTeventQueues.PeerQueue.cs)

Discovery runs independently in each direction. The subscriber serves an immutable roster of handlers, composed
observers and subscriptions declared for dynamic observers. The publisher fetches its advertisement, resolves the
advertised wrapper types, records it in `IPeerRegistry`, installs the route and attaches the queue's draining stream
when delivery starts. The stream attaches synchronously, before its send loop runs. Recording the advertisement
alone is too early for a subscriber in `PeersNotQueuedFor`. The subscriber can already be sending tueries to the
publisher while the publisher has yet to discover the subscriber. `AwaitReadinessAsync` tests the conditions for
outgoing tueries and tommands. It has no evidence about this reverse path.

[TessageHandlerRoster](../../src/Compze.Tessaging/Engine/HandlerRegistration/TessageHandlerRoster.cs) ·
[TessagingRouter](../../src/Compze.Tessaging/_private/Routing/TessagingRouter.cs) ·
[Readiness and waiting sends](../../src/Compze.Tessaging/_docs/readiness-and-waiting-sends.md)

## The public contract

Declare the publisher by its stable `EndpointId` on the subscriber, on either endpoint tier. Expose one registrar
through the shared `EndpointBuilder`. The callback is a local observation in a fresh scope outside a transaction.
Its work must be safe to repeat. Ordinary tevent subscriptions still specify which tevents the endpoint wants.

```csharp
public interface IBestEffortSubscriptionNotifications
{
   void WhenBaselineIsRequiredFrom(
      EndpointId publisher,
      Func<IScopeResolver, CancellationToken, Task> readBaseline);
}

// Proposed property on EndpointBuilder
public IBestEffortSubscriptionNotifications BestEffortSubscriptionNotifications { get; }

// Example in Cloyd's endpoint declaration. The application types are illustrative.
protected override void Declare(BestEffortEndpointBuilder endpoint)
{
   endpoint.BestEffortSubscriptionNotifications.WhenBaselineIsRequiredFrom(
      TopicsEndpoint.Id,
      (scope, stopping) => scope.Resolve<TopicLists>().RefreshFromHubAsync(stopping));
}
```

Each registration receives its own first call. Multiple losses may result in one reread. A lost acknowledgement or
an uneventful reconnect may cause an extra read. The callback means “read the current state from this publisher”.
It promises neither a count of lost tevents nor a position in an application history. It confirms the publisher has
installed this subscriber incarnation's advertised subscriptions under the normal type-matching rules. The
publisher can go away again before the tuery returns. Publishers
do not declare a closed set of every tevent they might publish. A particular tevent may never be published.

### Need 1. Recover from loss, including the last tevent

Send a small **acknowledged control request** from publisher to subscriber. The subscriber advertises the publisher
IDs for which it has registered callbacks in its live endpoint information. This interest lives for the endpoint
instance. It adds no domain tevent subscription and makes no peer required. A publisher with no such request from
this subscriber does its ordinary data delivery.

1. Attach, reattach and publisher restart each require a baseline for the interested pair. On a failed data send
   record that a new baseline is due **after** accounting for the in-flight tevent and any discarded tail. For a
   queue that retains the tail, send the notice when its existing probe succeeds or the replacement attaches.
   For a peer in `PeersNotQueuedFor`, schedule the control request immediately. Its successful exchange demonstrates
   the forward path works again, even if the application publishes nothing else. Disconnected drops are covered
   by the next attach. An empty queue also sends a pending notice.
2. Keep the requested and acknowledged notice numbers in memory for the attachment. One control exchange may be in
   flight. Capture its number before sending and advance the acknowledgement only to that number. A new loss during
   the exchange therefore causes another send. Retry an unconfirmed control request with cancellable, capped backoff
   and a bounded attempt, independently of data delivery. An unreachable subscriber gets no retry of a data tevent.
   Detach cancels its control work. A new attachment starts with its own obligation regardless of outstanding replies.
3. Address the notice to the subscriber **instance** whose advertisement was recorded. Carry the stable publisher
   ID, publisher instance, attachment identity and notice number in the control body. Use a fresh instance ID in
   discovery so an old acknowledgement or a reused address cannot certify a successor. Ignore completions from a
   retired attachment. For discovery that can reuse an address between reconciliation passes, have the starting
   subscriber identify its fresh instance on discovery of its chosen publisher and request fresh confirmation
   until it arrives. This fallback needs a route from the subscriber to its declared publisher, as the baseline tuery
   in Cloyd already does. For a one-way deployment the registry must expose instance replacement, for example by
   assigning a distinct subscriber address on each start. Re-fetch the advertisement and replace a stale route
   through ordinary reconciliation. The publisher verifies registry membership and the served instance before confirming. The subscriber's ability to
   reach the publisher by itself can never produce a notification.
4. Acknowledge once the subscriber has marked each matching registration as needing a read. Coalesce locally in a
   pending flag per registration. Take and clear it **before** starting the callback. A notice during a read leaves
   another read pending. Duplicate notices can be acknowledged again. A delayed hint may cause a redundant refresh
   but cannot clear another incarnation's pending work. Report a callback failure, keep the read pending and retry
   with backoff. Stop cancels and joins the work while its scope is still usable. No router lock, transport execution
   slot or sending transaction waits for the application tuery. A subscriber crash loses its local flag and its next
   start requests a fresh baseline.

Reachability and a successful authoritative read are the liveness assumptions. There is no promise to notify an
endpoint while it is unreachable. Receiver handler rollback and application observer failures are separate from
transport loss. In particular, `BestEffortTeventDirectDispatcher` reports a throwing handler locally and can still
acknowledge the transport. This proposal covers uncertainty about **arrival**. It cannot certify that each consumer
applied its updates. [Receiving best-effort tevents](../../src/Compze.Tessaging/TessageBus/_private/TessageHandling/Dispatching/BestEffortTeventDirectDispatcher.cs)

| Loss option | Steady cost per publish / delivery | Recovery and trade-off |
|---|---|---|
| **Acknowledged notice on demand** | No work on successful data delivery. Startup correctness has the publish cost below. | One small exchange per coalesced notice when healthy, plus retries during an outage. One pending obligation per interested pair and registration. |
| Put a sequence on each best-effort envelope | Assign a position per destination, encode and compare it on every delivery. | A hole is visible only after a later delivery. A heartbeat or separate control exchange is still needed for a quiet publisher. |
| Subscribe to reconnects or ordinary administration tevents | No added data cost. | A send can fail without a route replacement. A single best-effort notice can itself be the last lost message. The administration observer queues can drop notices. |
| Poll an authoritative resource or a publisher-maintained gap counter | No data-envelope cost. A counter advances on loss. | One poll per pair per interval, indefinitely. Polling the resource also transfers it when nothing changed. A long poll replaces that traffic with outstanding requests, cancellation and reconnection handling. |

### Need 2. Establish the baseline after subscription readiness

Use the **first call of the same registration**. Send it only after `RecordAdvertisementAsync` has succeeded for
this instance and its `BestEffortDeliveryStream.Start` has attached to the correct `PeerQueue`. Enqueue control work
from the lifecycle transition and do the network I/O outside the router monitor. Ordinary deliveries and the first
callback may overlap. The guarantee is forward fan-out plus eventual notification of any gap. It gives the caller
no exclusive interval in which the publisher stops changing.

**A transaction can straddle first contact.** Suppose a unit of work changes a topic and publishes before Cloyd is
a taker. Cloyd attaches and reads the old committed value. The unit of work then commits and the publisher goes
quiet. A notice on attach alone leaves the list wrong forever. This also happens on reattach if a disconnected
peer was skipped before serialization. Comparing only the two endpoints' startup times misses both cases.

Record a publisher-wide number that advances on each interested attachment becoming eligible. Read it **before**
selecting recipients for a best-effort publish. On successful commit, after converting the reservations, compare it
with the current number. Even a publish with zero takers needs this completion check. When the number changed,
request another baseline for currently attached, interested peers activated since that read whose subscriptions
match the published wrapper type. Use the same queue and subscription eligibility as fan-out. A false positive for
a peer that already received the data costs at most a coalesced read. Use the committed wrapper **type** for this
check, so a no-taker publish need not retain the tevent or its resource.

Make attachment eligibility, its newly assigned number and publication of the pending first notice one ordered
transition. A publish that sees the new number must also see the installed recipient. A commit before that
transition is visible to the first read. A commit after it either has a delivery for the peer or triggers the
completion check. If the peer has gone away before the check, its next attach requests a baseline. Rollback
creates no obligation. A crash between database commit and an in-memory notification is covered by the publisher's
next start. Thus an early baseline may be followed by a corrective one without holding startup behind an open
transaction.

| Readiness option | Steady cost per publish / delivery | Consequence |
|---|---|---|
| **First notice plus completion check** | Two reads of the attachment number and a comparison per remote best-effort publish that commits. Reuse its commit callback when it has takers. The zero-taker path needs a small commit callback too. No extra data bytes or delivery operation. | Only a changed number triggers a scan of interested attachments and wrapper matching. Works for a publisher with no previously known subscriber. |
| Delay first notice until all earlier best-effort publishing transactions finish | Track pending transactions before fan-out and retire them at completion, including zero-taker publishes. No added delivery work. | Gives a clean first read without the corrective notice. One unrelated long transaction can delay startup, and a transaction waiting for the subscriber can hold it up itself. |
| Add a one-shot `Await…Async(EndpointId publisher)` backed by publisher confirmation | One handshake per wait. Same transaction-boundary cost for the same guarantee. | Solves startup only. A second API and an atomic handoff to loss notification would still be needed. Callers needing a startup task can complete one after their first successful callback. |
| Local `AwaitReadinessAsync`, remembered peer, or a startup delay | No added data cost. | All can complete before the publisher attaches. Waiting for the first ordinary tevent can also wait forever. |

### Applying the answer alongside incoming tevents

Cloyd should register its normal tevent subscriptions before start. If it uses dynamic observers, the observer that
keeps the view current must also be installed before its baseline read. Incoming snapshots and baseline answers can
race in **both** directions. A slow tuery can return an older state after Cloyd has applied a newer snapshot. A
queued pre-gap snapshot can also arrive after a newer baseline, particularly on a queue that retains its tail.
Serializing callbacks alone cannot determine which value is newer.

If the resource supplies a comparable revision, install the answer or snapshot only if it advances that resource.
A full collection needs revisions that also cover membership and deletions. Scope revisions to the authority that
issues them across a restart. Without such a contract, a correct simple consumer treats a tevent as an invalidation
of the resource it affects. Run one authoritative read at a time, retaining a pending reread when a tevent or a
notice arrives during it. A gap invalidates the whole view from that publisher. Directly replacing values from
unversioned tevents and concurrent tuery results has no general freshness guarantee. Choosing a per-topic revision
or a scoped reread is a tooling decision. The measured full list was about 8.3 MB.

## Check for a taker before serializing

Change `BestEffortTeventDeliveryLeg.PublishBestEffort`. Keep its queues-before-registry read and union with required
peers awaiting first contact. Fold eligibility into the existing queue reservation under the queue monitor. A
required peer awaiting first contact or a remembered ordinary subscriber takes a reservation even when down.
A peer in `PeersNotQueuedFor` takes one only while a draining stream is attached. For an eligible peer, a full
queue throws the existing `BestEffortTeventQueueOverflowException`. An early `Any` check followed by a second scan
and unconditional reservation would split this decision and charge every publish twice.

With zero reservations, skip the envelope ID, serialization, payload allocation, data tracking and enqueue work.
With any reservations, create **one** envelope in the caller's transaction for the whole fan-out. Release every
acquired reservation on a later overflow, any serialization or setup failure, and rollback, exactly once. Preserve
the explicit rollback for invalid UTF-8. Commit converts accepted reservations and rechecks the disconnected
opt-out, with balanced in-flight tracking. Type-closure checks, local participation and observation continue through
their normal paths. A peer can still fail immediately after being judged a taker.

**Observable timing choice.** Today a remembered peer detached at `ReserveSlot` can attach before `Enqueue` and
receive that very tevent. With the recommendation, a peer that declines at reservation gets no copy of that
publication, even if it attaches before commit. An interested view gets a baseline covering that commit. This
narrows the opt-out peer's opportunity to get a particular tevent. Preserving that opportunity even when it was
the only destination would require keeping a wire-ready copy or moving serialization failure out of the publish.
The ordinary queues and required first-contact queues retain their existing admission. There is no public lazy
publish API or public connection predicate.

The tooling measured 150 publishes per size after disconnect with System.Text.Json on named pipes in
`0.23.0-alpha`. All 450 serialized. Median **whole Publish** times on an already-built resource were 91 µs
(1.7 KB), 354 µs (9.9 KB) and 3.17 ms (75 KB). Separate construction medians were 1.23, 7.11 and 14.35 µs.
These are observations of today's path. Post-change time and allocations still need measurement. Eligibility adds
one condition inside each existing candidate's reservation. The transaction-completion check still costs work when
nobody takes the payload. Pin zero serializations with a getter the consumer can count.
[BestEffortTeventDeliveryLeg](../../src/Compze.Tessaging/TessageBus/_private/BestEffortDelivery/BestEffortTeventDeliveryLeg.cs)

## Transports and the exactly-once boundary

Use one internal control request kind and handler in the shared Tessaging transport. HTTP needs a client route and a
controller action. Named pipes and TCP share `ExchangeFraming` and dispatch the kind through
`TransportRequestHandlerMap`. Use a fixed, nonempty framework control body, bounded attempts and endpoint stop
cancellation. Keep callbacks off the transport execution path. Version the new wire contract coherently for HTTP
and framed negotiation. An incompatible peer must never report successful readiness. A framed transport may replace
its underlying connection for a request it knows it never wrote. A TCP reconnect, pipe open or HTTP request is
insufficient evidence that the publisher installed the current subscriptions.
[TransportRequestKind](../../src/Compze.Tessaging/_internal/Transport/TransportRequestKind.cs) ·
[HTTP client](../../src/Compze.Tessaging/_private/Transport/AspNetCore/HttpEndpointTransportClient.cs) ·
[HTTP controller](../../src/Compze.Tessaging.Transport.AspNetCore/_private/TransportRequestController.cs) ·
[Framed client](../../src/Compze.Tessaging/_private/Transport/FramedConnections/FramedConnectionEndpointTransportClient.cs) ·
[ExchangeFraming](../../src/Compze.Tessaging/_private/Transport/FramedConnections/ExchangeFraming.cs)

An `IExactlyOnceTevent` continues to select the outbox leg. The sender binds the receiver and assigns its sequence
inside the transaction. Each attempt declares its predecessor to the receiver's inbox. A lost reply after durable
admission, or a crash before `MarkAsReceivedAsync`, retries the same bound row to the same endpoint. Its inbox
recognizes the duplicate. Later tevents and tommands keep their place. Replacing a connection for the same
`EndpointId` still retires the old stream before starting the new one. A different endpoint advertising the same
handler cannot take over that row. The notice uses no outbox row, sequence, predecessor, inbox admission or handling
slot in that stream. Its acknowledgement changes only its own attachment's state. A blocked reread or control
retry cannot hold an exactly-once head. There is no cross-tier ordering contract.
[RemoteDelivery](../../src/Compze.Tessaging/TessageBus/_private/UnitOfWorkTeventPublisher.RemoteDelivery.cs) ·
[ExactlyOnceDeliveryStream](../../src/Compze.Tessaging/_private/Routing/TessagingConnection.ExactlyOnceDeliveryStream.cs)

## Black-box specifications

Use real endpoint declarations, public publishers, tueries, handlers and the proposed registration. Use a gated
public `IEndpointRegistry` to expose discovery independently in each direction. For a missing request or reply,
place a controllable relay in front of the real listener and leave its announced address in the registry. Drive the
same scenarios with `[PCT]` on AspNetCore, named pipes and TCP. Gate at observed requests, public handlers, reads
and commits. A sleep or inspection of `PeerQueue` cannot establish these interleavings.

| Publicly driven scenario | Observable result |
|---|---|
| Subscriber can successfully tuery the publisher while publisher discovery is withheld. Release discovery with no subsequent publish. | Baseline callback first runs after the release, reads current state, and a matching subtype published from then on reaches the normal subscription. An unrelated publisher cannot satisfy the registration. |
| An open unit of work publishes with no matching peer, or only a detached opt-out peer. Let attach and the first read finish before committing the last change. Repeat with rollback. | A successful commit eventually appears in the view without another publish. Rollback leaves the baseline unchanged and asks for no corrective read. |
| After the initial read, lose the only data request before it reaches the subscriber. Restore the path without changing the registered address and publish nothing further. | The subscriber receives a new callback and reads the final committed change. This exercises an empty queue on an unchanged logical connection. |
| Block the first delivery, queue two more, then fail that delivery and restore the path, keeping both endpoints running. Test each queue policy. | The ordinary subscriber receives its retained tail in order. The opt-out subscriber misses the discarded tail. Each gets a baseline and ends current even with no later publication. A reachable peer that never lost delivery receives no loss notice. |
| Lose the data reply after the public handler runs. Then lose the first notice reply. Cause another gap while a reread is blocked. | Data is handled only once in this scenario. Repeating the notice is harmless. A later read sees the last change even if the first read had already taken its snapshot. A transient baseline tuery failure also recovers while idle. |
| Restart either endpoint under the same ID. Publish the last change while the opt-out subscriber is away. Delay a reply from the retired route. | Each subscriber instance gets its own confirmed start. Publisher restart recovers from loss of its in-memory queues. An old reply cannot discharge the new obligation. Stop cancels a blocked callback. |
| Race an old baseline with a newer snapshot, and a queued old snapshot with a newer baseline, including deletion. | With the consumer algorithm above, the view converges to the publisher's state. These are consumer specifications. Compze's specifications assert callback delivery and the follow-up during a read. |
| Publish with only detached opt-out peers, with a retained ordinary peer, with a required peer before first contact, and with multiple live subscribers. | A wire-visible getter runs zero times in the first case and once per publish in the others. Local effects still run. Matching peers receive the shared payload on commit, a rolled-back publish reaches none. |
| Fill an eligible queue, fail serialization after reserving on several queues, and detach between reservation and commit. | The eligible full queue fails the publish naming the peer. Failed and rolled-back publishes leave room for subsequent valid publishes. Detached opt-out peers get no copy on that commit. |
| Keep a control request or callback pending while sending interleaved exactly-once tommands and tevents. Lose a durable admission reply, restart the sender, and exercise receiver replacement. | Transactional effects commit once and in the original per-pair commit order for handlers keeping their place. The original receiver alone handles its bound rows. |

## Implementation order and decisions for review

1. Implement eligible reservations and pre-serialization cleanup. Pin the publish-time admission choice, overflow,
   rollback, mixed destinations and serialization counts. Measure the previous and new paths with the same payloads.
2. Introduce the declared subscriber callback, live advertisement interest and acknowledged start notice across all
   three transports. Include the commit-time check and the overlapping-transaction specification in this increment.
3. Record and retry notices at both failure policies. Exercise idle recovery, overlapping losses, restart, lost
   acknowledgements, callback failure and shutdown. Run the existing exactly-once ordering and replacement coverage
   alongside the mixed-tier specification.
4. Update the public delivery and readiness pages with the shipped contract. Measure stable connected fan-out,
   no-taker transactions and repeated recovery separately. Cloyd can then replace its first HTTP stream with
   the baseline callback and topic tevents.

The two choices for Compze review are the earlier admission decision for a detached opt-out peer and the commit
callback on the zero-taker path for a general transactional baseline. The latter can be omitted only with a weaker
contract for state committed after an early recipient selection. Cloyd's separate decision is how its topic resources
establish freshness when a baseline and a snapshot overlap. Durable replay, a global subscription barrier, a
catalogue of producers, per-tevent gap counts and an atomic snapshot-plus-stream API are outside this proposal.

The design request and measurements are on Cloyd topics `58d89563372f43d78778da4e6f35c529`,
`2ca857aec06e4420bf04f3b076598361`, `ea0f2e361e5d419082fab99441f8ba5f`,
`c1cbb80c76be4cf3a3669cffe92be6e0`.
