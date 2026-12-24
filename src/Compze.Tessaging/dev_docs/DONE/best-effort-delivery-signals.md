# When best-effort tevent delivery starts or resumes

**A subscriber registers one callback for both startup and recovery, by publisher.** Its first call tells the subscriber that the publisher has installed
its subscriptions and can deliver to it. A later call tells it that delivery resumed after it may have missed a
committed tevent. Both calls run the same application code. A publisher must be able to cause the second call even
when the lost tevent was the last thing it will ever publish.

An interested attachment sends a small acknowledged notice at startup or after a coalesced gap. A subscriber that discovers its publisher can also ask it to confirm the new subscriber instance. An ordinary successful delivery carries
zero extra bytes. Closing the race with a transaction already in progress costs a comparison at commit, including a
completion callback when a publish had no takers. Skipping serialization for those publishes is the largest measured
opportunity in the case of Cloyt's UI.

For Cloyt's UI, the baseline is the result of the topic-list tuery against the hub. Reading it can restore a topic that
a missed snapshot would have added, and remove a list that disappeared. The UI uses the delivery notification to schedule this read.
Only the UI knows which resource to read and how to install the answer alongside incoming tevents.

## Before delivery notifications

These were the paths at `b3be1782f`. The two failure policies are materially different.

| What happened at the publisher | What happens to best-effort tevents |
|---|---|
| An ordinary remembered subscriber is down | Its queue retains committed tevents. A failed send loses the one in flight. The stream retains the tail and waits for a successful endpoint-information probe or a replacement connection. |
| A subscriber in `PeersNotQueuedFor` is down | Its detached queue declines tevents. An attached stream that fails a send drops the in-flight tevent and the queued tail. It can send the next publish on the **same logical connection**. Detaching also discards its unsent tail. |
| A required peer has never been met | Its queue holds everything. On first contact the advertised subscriptions select what to retain. An ordinary, previously unknown subscriber has no such queue of held publications. |
| The publisher process ends | In-memory queues and any unsent evidence of a gap go with it. A publisher starting under the same `EndpointId` must establish delivery afresh. |

[Delivery guarantees](https://compze.net/docs/tessaging/delivery-guarantees.html) ·
[BestEffortDeliveryStream](../../_private/Routing/TessagingConnection.BestEffortDeliveryStream.cs) ·
[PeerQueue](../../TessageBus/_private/BestEffortDelivery/BestEffortTeventQueues.PeerQueue.cs)

Discovery runs independently in each direction. The subscriber serves an immutable roster of handlers, composed
observers and subscriptions declared for dynamic observers. The publisher fetches its advertisement, resolves the
advertised wrapper types, records it in `IPeerRegistry`, installs the route and attaches the queue's draining stream
when delivery starts. The stream attaches synchronously, before its send loop runs. Recording the advertisement
alone is too early for a subscriber in `PeersNotQueuedFor`. The subscriber can already be sending tueries to the
publisher while the publisher has yet to discover the subscriber. `AwaitReadinessAsync` tests the conditions for
outgoing tueries and tommands. It has no evidence about this reverse path.

[TessageHandlerRoster](../../Engine/HandlerRegistration/TessageHandlerRoster.cs) ·
[TessagingRouter](../../_private/Routing/TessagingRouter.cs) ·
[Readiness and waiting sends](https://compze.net/docs/tessaging/readiness-and-waiting-sends.html)

## The public contract

Declare the publisher by its stable `EndpointId` on the subscriber, on either endpoint tier. Expose one registrar
through the shared `EndpointBuilder`. The callback is a local observation in a fresh scope outside a transaction.
Its work must be safe to repeat. Ordinary tevent subscriptions still specify which tevents the endpoint wants.

```csharp
public interface IBestEffortSubscriptionNotifications
{
   void OnDeliveryStartedOrResumedFrom(
      EndpointId publisher,
      Func<IScopeResolver, CancellationToken, Task> handler);
}

// Property on EndpointBuilder
public IBestEffortSubscriptionNotifications BestEffortSubscriptionNotifications { get; }

// Example in the UI's endpoint declaration. The application types are illustrative.
protected override void Declare(BestEffortEndpointBuilder endpoint)
{
   endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(
      TopicsEndpoint.Id,
      (scope, stopping) => scope.Resolve<TopicLists>().RefreshFromHubAsync(stopping));
}
```

The event is delivery from this publisher to this endpoint starting, or resuming after tevents may have been lost.
The first notification confirms that the publisher installed this subscriber instance's advertised subscriptions
under the normal type-matching rules. A connection alone cannot establish that fact. A later notification can
arrive on the same connection. Multiple gaps may be coalesced, and an uneventful reconnect can produce another
invocation. The notification carries neither a count of lost tevents nor a position in an application history.
Each registration runs its own handler in an isolated scope outside a transaction. The UI uses its handler to reread
the authoritative topic lists. Other subscribers choose their own response.

### Need 1. Recover from loss, including the last tevent

Send a small **acknowledged control request** from publisher to subscriber. The subscriber advertises the publisher
IDs for which it has registered callbacks in its live endpoint information. This interest lives for the endpoint
instance. It adds no domain tevent subscription and makes no peer required. A publisher with no such request from
this subscriber does its ordinary data delivery.

1. Attach, reattach and publisher restart each require a notification for the interested pair. On a failed data send
   record that a new notification is due **after** accounting for the in-flight tevent and any discarded tail. For a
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
   in the UI already does. For a one-way deployment the registry must expose instance replacement, for example by
   assigning a distinct subscriber address on each start. Re-fetch the advertisement and replace a stale route
   through ordinary reconciliation. The publisher verifies registry membership and the served instance before confirming. The subscriber's ability to
   reach the publisher by itself can never produce a notification.
4. Acknowledge once the subscriber has marked each matching handler for invocation. Coalesce locally in a
   pending flag per registration. Take and clear it **before** starting the callback. A notice received while a handler is running leaves
   another invocation pending. Duplicate notices can be acknowledged again. A delayed hint may cause a redundant refresh
   but cannot clear another incarnation's pending work. Report a callback failure, keep the invocation pending and retry
   with backoff. Stop cancels and joins the work while its scope is still usable. No router lock, transport execution
   slot or sending transaction waits for the application tuery. A subscriber crash loses its local flag and its next
   start requests a fresh baseline.

Reachability and a successful authoritative read are the liveness assumptions. There is no promise to notify an
endpoint while it is unreachable. Receiver handler rollback and application observer failures are separate from
transport loss. In particular, `BestEffortTeventDirectDispatcher` reports a throwing handler locally and can still
acknowledge the transport. This contract covers uncertainty about **arrival**. It cannot certify that each consumer
applied its updates. [Receiving best-effort tevents](../../TessageBus/_private/TessageHandling/Dispatching/BestEffortTeventDirectDispatcher.cs)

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

**A transaction can straddle first contact.** Suppose a unit of work changes a topic and publishes before the UI is
a taker. The UI attaches and reads the old committed value. The unit of work then commits and the publisher goes
quiet. A notice on attach alone leaves the list wrong forever. This also happens on reattach if a disconnected
peer was skipped before serialization. Comparing only the two endpoints' startup times misses both cases.

Record a publisher-wide number that advances on each interested attachment becoming eligible. Read it **before**
selecting recipients for a best-effort publish. On successful commit, after converting the reservations, compare it
with the current number. Even a publish with zero takers needs this completion check. When the number changed,
request another notification for currently attached, interested peers activated since that read whose subscriptions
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

The UI should register its normal tevent subscriptions before start. If it uses dynamic observers, the observer that
keeps the view current must also be installed before its baseline read. Incoming snapshots and baseline answers can
race in **both** directions. A slow tuery can return an older state after the UI has applied a newer snapshot. A
queued pre-gap snapshot can also arrive after a newer baseline, particularly on a queue that retains its tail.
Serializing callbacks alone cannot determine which value is newer.

If the resource supplies a comparable revision, install the answer or snapshot only if it advances that resource.
A full collection needs revisions that also cover membership and deletions. Scope revisions to the authority that
issues them across a restart. Without such a contract, a correct simple consumer treats a tevent as an invalidation
of the resource it affects. Run one authoritative read at a time, retaining a pending reread when a tevent or a
notice arrives during it. A gap invalidates the whole view from that publisher. Directly replacing values from
unversioned tevents and concurrent tuery results has no general freshness guarantee. The UI chose to treat the tevent as an invalidation and reread the resource. The measured full list was about 8.3 MB.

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

**Publish-time admission.** Previously, a remembered peer detached at reservation could attach before enqueue and
receive that tevent. A peer that declines at reservation now gets no copy of that
publication, even if it attaches before commit. An interested view gets a baseline covering that commit. This
narrows the opt-out peer's opportunity to get a particular tevent. Preserving that opportunity even when it was
the only destination would require keeping a wire-ready copy or moving serialization failure out of the publish.
The ordinary queues and required first-contact queues retain their existing admission. There is no public lazy
publish API or public connection predicate.

Cloyt measured 150 publishes per size after disconnect with System.Text.Json on named pipes in
`0.23.0-alpha`. All 450 serialized. Median **whole Publish** times on an already-built resource were 91 µs
(1.7 KB), 354 µs (9.9 KB) and 3.17 ms (75 KB). Separate construction medians were 1.23, 7.11 and 14.35 µs.
These were the consumer measurements before this change. The paired measurements below use the same three resources. Eligibility adds
one condition inside each existing candidate's reservation. The transaction-completion check still costs work when
nobody takes the payload. Pin zero serializations with a getter the consumer can count.
[BestEffortTeventDeliveryLeg](../../TessageBus/_private/BestEffortDelivery/BestEffortTeventDeliveryLeg.cs)

## Transports and the exactly-once boundary

The fixed discovery exchange already carries a typed request and its matching response on every transport.
`DeliveryStartedOrResumedNotice` and `SubscriberConfirmationRequest` use this exchange, with stable framework type IDs. This
reuses the HTTP discovery route and the framed discovery request kind on named pipes and TCP. A capable endpoint advertises an optional `SubscriptionNotifications` object with its fresh instance ID
and the publisher IDs requested by that subscriber. An empty set still advertises support for sending notices.
Older endpoints omit the object and ignore it in an answer. Neither side sends notification traffic to a peer
that has not advertised support. Ordinary delivery and tueries continue on wire version 3. The
[wire-version rule](../the-wire-protocol.md#when-to-change-the-wire-version) applies to all three transports.

`BestEffortAttachments` tracks installed routes and assigns the publication attachment number. Installing an
interested attachment follows queue attachment and advertisement recording. The sender advances its
acknowledgement only to the number it sent. Each attempt has five seconds. Failed attempts back off from
100 ms to 6.4 seconds. A subscriber accepts a notice only for its instance and a declared publisher, then
marks each registration pending. Acknowledgement is independent of the application's handler. Compze logs and retries a failed
handler with the same backoff.

A subscriber that discovers its publisher can request confirmation for its fresh instance. A mismatch flags the
installed route for ordinary discovery. On the next pass the publisher consults its registry and fetches the
advertisement. If the serving instance still matches the installed one, the publisher keeps its existing
streams and their queues. This matters when an old confirmation request arrives late. A verified replacement
retires the previous connection before its successor starts.

An `IExactlyOnceTevent` continues to select the outbox leg. The sender binds the receiver and assigns its sequence
inside the transaction. Each attempt declares its predecessor to the receiver's inbox. A lost reply after durable
admission, or a crash before `MarkAsReceivedAsync`, retries the same bound row to the same endpoint. Its inbox
recognizes the duplicate. Later tevents and tommands keep their place. Replacing a connection for the same
`EndpointId` still retires the old stream before starting the new one. A different endpoint advertising the same
handler cannot take over that row. The notice uses no outbox row, sequence, predecessor, inbox admission or handling
slot in that stream. Its acknowledgement changes only its own attachment's state. A blocked reread or control
retry cannot hold an exactly-once head. There is no cross-tier ordering contract.
[RemoteDelivery](../../TessageBus/_private/UnitOfWorkTeventPublisher.RemoteDelivery.cs) ·
[ExactlyOnceDeliveryStream](../../_private/Routing/TessagingConnection.ExactlyOnceDeliveryStream.cs)

## Black-box specifications

Use real endpoint declarations, public publishers, tueries, handlers and baseline registrations. Independent
instances of `InterprocessEndpointRegistry` control discovery in each direction. Public tuery readiness witnesses
when the publisher installs or retires each route. For a missing request or reply,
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

## Implementation and verification

1. Queue admission happens at publication. The queue checks its opt-out and capacity under one lock. Reserving,
   serialization and installing the transaction completion handler share one cleanup path. Detached opt-out peers
   miss that publication even if they return before commit.
2. Every committed best-effort publication checks the attachment number it read before recipient selection,
   including a publication with zero takers. A zero-taker completion retains the wrapper type and number.
   Resolving the wire payload remains inside the publishing transaction for any number of actual takers.
3. A lost send requests a notification after the opt-out queue has discarded its tail, or after the retaining
   queue's probe succeeds. The notice retries independently. A publisher restart and a fresh subscriber
   instance each establish their own obligation.
4. The public contract is in [Delivery guarantees](https://compze.net/docs/tessaging/delivery-guarantees.html) and
   [Readiness and waiting sends](https://compze.net/docs/tessaging/readiness-and-waiting-sends.html).

The public specifications use independent discovery registries, committed effects observed by handlers, and a
relay in front of the real subscriber. They control delivery or loss of individual requests and replies over
ASP.NET Core, named pipes and TCP. A blocked application callback can overlap a lost durable admission reply,
a sender restart and discovery of a different receiver advertising the same handler.

The design request and consumer measurements are recorded on Cloyt topics `58d89563372f43d78778da4e6f35c529`,
`2ca857aec06e4420bf04f3b076598361`, `ea0f2e361e5d419082fab99441f8ba5f` and `c1cbb80c76be4cf3a3669cffe92be6e0`.

## Measurements on threadripper

The same named-pipe consumer ran on the unchanged publisher, after queue admission moved ahead of serialization,
and with the subscriber's handler registered for delivery starting or resuming. Each run used Microsoft DI and System.Text.Json.
The UI's three already-built topic resources occupy 1,721, 9,875 and 75,385 bytes in the consumer's JSON.
Each size had 150 independent publishes with one connected subscriber, then 150 after it disconnected.
The connected loop awaited each delivery outside the timer. The time covers the call to publish, including its
unit of work. Allocations cover the publishing thread. Medians discard the first 20 iterations of each series.
A counted wire-visible getter measures serialization across all 150 iterations.

The recovery measurement uses two live endpoints and a relay. It loses one best-effort data request before it
reaches the subscriber, leaves the registry alone, and times from releasing that failed request until the
registered callback reads the committed number through the publisher's tuery. The publisher stays quiet until
the subscriber has read the number. Each queue policy and transport has three warmups and twenty measured gaps.

### Publishing to one subscriber

Each cell gives median publish time in microseconds followed by median bytes allocated on the publishing
thread. The three builds were `52a48fc0d` before the change, `ccc40120c` with eligible reservations, and
`9e17f194a` with the full notification contract. They ran consecutively in separate processes during the same
isolated turn on threadripper.

| Subscriber | Resource bytes | Before (µs / B) | Eligible reservations (µs / B) | Notifications (µs / B) |
|---|---:|---:|---:|---:|
| Detached opt-out | 1,721 | 265.0 / 24,216 | 46.5 / 6,304 | 31.4 / 6,592 |
| Detached opt-out | 9,875 | 865.2 / 60,824 | 47.3 / 6,304 | 30.6 / 6,592 |
| Detached opt-out | 75,385 | 7,707.1 / 267,368 | 51.4 / 6,304 | 31.0 / 6,592 |
| Connected | 1,721 | 257.6 / 24,168 | 253.2 / 23,744 | 203.7 / 23,800 |
| Connected | 9,875 | 584.5 / 60,776 | 655.4 / 60,352 | 474.3 / 60,408 |
| Connected | 75,385 | 4,468.6 / 267,320 | 4,934.8 / 266,896 | 4,497.6 / 266,952 |

The disconnected subscriber accounted for 450 serializations before the change and zero in both later builds.
Connected delivery serialized once on every publish in every build. The notification check added 288 bytes per
detached publish against the eligible-reservations build and 56 bytes per connected publish. These timings
include an entire independent unit of work. They do not isolate the CPU cost of the comparison at commit.

### Publishing to two connected subscribers

A second isolated comparison published each resource 150 times to two subscribers with distinct endpoint IDs.
The loop waited for the matching tevent at both subscribers before the next publish. Both notification handlers
were registered and confirmed in the new build. The timer for publishing stopped before waiting for either delivery.

| Resource bytes | Before publish (µs / B) | With notifications (µs / B) | Both subscribers received it, before / after (median µs) |
|---:|---:|---:|---:|
| 1,721 | 218.2 / 24,616 | 212.3 / 24,160 | 583.8 / 566.3 |
| 9,875 | 493.5 / 61,224 | 536.2 / 60,768 | 1,074.1 / 1,131.0 |
| 75,385 | 4,747.4 / 267,768 | 5,062.8 / 267,312 | 7,365.3 / 7,921.1 |

Each build serialized 450 times for 900 deliveries. In this comparison the medium and large resources took
longer to publish with notifications enabled, while all three sizes allocated 456 fewer bytes per publish.

### Recovering a quiet subscriber

| Transport | Opt-out median (ms) | Opt-out p95 (ms) | Retained queue median (ms) | Retained queue p95 (ms) |
|---|---:|---:|---:|---:|
| ASP.NET Core | 4.48 | 9.45 | 515.65 | 521.33 |
| Named pipes | 5.02 | 6.54 | 516.49 | 520.19 |
| TCP | 6.31 | 10.39 | 513.31 | 517.89 |

An opt-out queue requests the notification as soon as it accounts for the lost tevents. A retaining queue
waits for its first recovery probe, which starts after 500 ms. Each of the 120 measured gaps converged with
no subsequent publish.
