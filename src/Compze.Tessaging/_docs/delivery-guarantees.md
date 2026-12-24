# Delivery guarantees

A tessage's type declares what its delivery guarantees, and the endpoints honor it: neither the code that publishes or
sends it nor the code that handles it chooses. An endpoint that can't honor what a type declares rejects it, loudly,
when it is declared or when it is published: a guarantee is never silently weakened.

## The four ways a tevent reaches a handler

Each way gives up one thing the one above it has:

| | What it is | Gives up |
|---|---|---|
| **Participation** | Handlers in the publishing endpoint run within the publisher's transaction, before the publish returns. A failing handler fails the publish. | |
| **Exactly-once** | The tevent is stored in the publisher's transaction, and each subscribing endpoint handles it in a transaction of its own, which commits exactly once. | Taking part in the publisher's transaction. |
| **Best-effort** | The tevent is sent to the subscribing endpoints, which handle it in a transaction of their own. Nothing is stored, deduplicated or retried. | The certainty that it arrives. |
| **Observation** | [Observers](observing-tevents.md) watch committed tevents, outside every transaction. | Transactions. |

Which way a tevent reaches a handler is decided like this:

- **Every handler in the publishing endpoint participates,** whatever the tevent's type.
- **A handler in another endpoint receives it exactly once or best-effort,** as the tevent's type declares:
  `IExactlyOnceTevent` exactly once, any other `IRemotableTevent` best-effort. An `ITevent` that is not remotable never
  leaves the endpoint that publishes it.
- **An observer observes,** wherever it is.

Every way delivers a remote tevent on commit: a tevent whose publisher's transaction rolls back reaches no other
endpoint.

A nontransactional at-least-once tommand uses the same durable admission stream as exactly-once tessages.
Its outside work is unordered, unless the endpoint's ordering partitioner puts it in a partition
([Ordering partitions](ordering-partitions.md)). Later ordered tessages can finish while it runs, and its committed result
takes its place in the output streams when the completion commits.
[Nontransactional tommand handlers](nontransactional-tommand-handlers.md)

## Exactly-once delivery

An exactly-once tevent or tommand is written to the sending endpoint's outbox within the sender's transaction, so it is
sent if, and only if, the sender's change commits. The outbox delivers it until the receiving endpoint has stored it in
its inbox, through network failures and restarts on either side. The receiving endpoint deduplicates it by its `Id`, and
handles it in a transaction that also records that it was handled, so its handler's transactional effects commit once.

- **A subscriber that is down gets it when it returns.** An exactly-once tevent goes to every endpoint whose
  subscription the publisher *knows*, not only to those connected when it is published. An endpoint knows every
  other endpoint it has discovered, connected or not, with what that endpoint handles and subscribes to: its *known peers*.
  What it publishes before it has discovered a subscriber at all isn't stored for that subscriber, unless it requires it:
  see [Required endpoints](#required-endpoints).
- **A tommand is bound to one receiver when it is sent:** the endpoint that handles its type and is connected, or else
  the one known endpoint that handles it. When that endpoint is down, the tommand waits for it.
- **In order.** What one endpoint sends another, tevents and tommands alike, the other receives in order, across restarts
  on either side. What one transaction sends comes in the order it sent it. When a transaction begins to commit after
  another has committed, what it sends comes after what the other sent. Two transactions that commit at the same time, so
  that neither could see the other's work, may come in either order, but in the same order to every endpoint they both
  send to. Transactions that send to the same endpoint don't wait for each other to commit. An endpoint handles its
  exactly-once tessages one at a time, in the order they arrived, unless their handlers are unordered
  (below), or the endpoint preserves the order for each key instead: see [Ordering partitions](ordering-partitions.md). An
  application can take a key's partition offline, and its tessages then wait, unhandled, until it is back online: see
  [Offline ordering partitions](offline-ordering-partitions.md).
- **An endpoint doesn't start while it still has to send a tessage whose type is gone from its code,** since it could then
  neither send that one nor what comes after it. The same goes for what it has yet to handle, and for a scheduled tevent:
  see [Deleting a tessage type](administration.md#deleting-a-tessage-type).
- **A failing handler is retried, for 5 minutes unless the endpoint declares otherwise.** When a handler throws, its
  transaction rolls back and the tessage is retried: a few times at once, then with a delay that grows from a second
  up to a minute. The ordered tessages behind it wait. When its handling has failed
  for 5 minutes, the tessage is marked failed, and isn't handled again, not after a restart either, until someone retries
  it: see [Administering endpoints](administration.md). The endpoint goes on with the next. The time counts while the
  endpoint runs and can reach its database, across restarts: when the endpoint can't reach its database, it is the
  endpoint that is failing, not the tessage, and nothing counts.
- **When to give up, declared on the endpoint:** its `RetryPolicy`, in an exactly-once declaration, or on its builder.
  `RetryPolicy.GiveUpAfter(...)` gives up after another time, and `RetryPolicy.RetryForever` never gives up on a tessage:
  the order is preserved, whatever that costs the tessages behind it.
- **A tessage the endpoint can't deserialize is marked failed at its first handling attempt,** since no attempt can fix that, and the
  endpoint goes on with the next. Under `RetryPolicy.RetryForever` it stays in the order, for a deployment of the endpoint
  that can read it to handle it in its turn.
- **A handler can be unordered:** with `HandlingOrder.Unordered`, an argument of each handler verb, the
  endpoint handles its tessages as soon as it can, up to 20 at once, at the same time as anything else, whatever arrived
  before them, and one that keeps failing blocks nothing. Its handler then runs at the same time as the endpoint's
  other handlers, so what it shares with them in memory needs locking. A tevent is unordered only when every
  handler it runs in the endpoint is.
- **A handler can have a longer transaction, or a shorter one:** `transactionTimeout`, an argument of each handler verb,
  sets how long the transaction in which the endpoint handles one of its tessages may run, where it is 45 seconds by
  default. So a handler that waits a minute on something outside the database runs as any other. A handling whose
  transaction times out rolls back, and is retried as any failing handling is. The timeout is at most .NET's
  `TransactionManager.MaximumTimeout`, 10 minutes unless the process raises it, and a tevent's handling gets the longest
  of its handlers'. A long transaction holds its locks while it runs.
- **A handler's transaction holds a connection to the domain database, and its locks, for the handler's whole run.**
  The endpoint claims the tessage, records it handled and runs the handler in one transaction, which doesn't return its
  connection to the connection pool until it commits. So a handler mustn't wait, while it runs, for other work that
  needs a connection to the same database, such as another unit of work, or a call whose handler stores in it: once
  handlers waiting so hold every connection of the pool, none is left for what they wait for. Slow work outside the
  database belongs after the commit, in a [nontransactional tommand handler](nontransactional-tommand-handlers.md),
  which runs outside any transaction.
- **A handler can be cancelled.** A handler that takes a `CancellationToken`, after the unit of work, is passed the
  token of the execution it serves: for a tessage the endpoint received, one the endpoint's stop cancels; for a handler
  run within a send or a publish, the token given to `SendAsync` or `PublishAsync`. A handling attempt that a stop cancels doesn't
  count toward the retry policy. If stop wins before the inbox records a failed attempt, recovery sees the previous
  history. If the attempt was recorded and stop wins before the terminal mark, recovery sees that attempt and leaves the
  tessage at its place in the stream. When a write's acknowledgement is lost, the endpoint waits for the database
  to settle that row before its successor can take the process lock.

[!code-csharp[](delivery-guarantees.cs#declaring_a_retry_policy)]

## Best-effort delivery

A best-effort tevent is sent to each endpoint that subscribes to it. Its handlers there run in a transaction of their
own, so their effects are atomic, but nothing is stored, deduplicated or retried, and a handler that throws is logged
and not run again.

Best-effort is still the best effort the publisher can make: it doesn't drop tevents merely because a subscriber is
away.

- **Held while a subscriber is down.** The publisher has, in memory, a queue for each endpoint it knows as a
  subscriber. Tevents published while that endpoint is down wait in the queue, and are delivered, in order, when it
  returns.
- **In order, also across the publisher's restarts.** A subscriber receives a publisher's tevents in the order they
  were published. Each time the publisher starts, as when its process restarts or hands over to a new process, it is a
  new instance of the publisher. The subscriber finishes with the old instance before it handles anything of the new
  one: it handles the one tevent the old instance may still be delivering, or sees the old instance's connection
  close, or waits for it at most ten seconds on the subscriber's registered `TimeProvider`.
- **What can be lost:** what was published before a subscriber that the publisher doesn't require was first discovered, the one tevent being delivered when a
  delivery fails, what is queued when the publisher's process ends, and what an old instance of the publisher still
  delivers once the subscriber has gone on to a new one. A failed delivery pauses the queue until the subscriber
  responds again: the tevents behind the lost one are delivered, in order, never skipped.
- **Bounded.** A queue holds at most 10,000 tevents. A publish that would overflow one fails with
  `BestEffortTeventQueueOverflowException`, naming the subscriber.

Two declarations adjust this for chosen endpoints:

- **`RequiredPeers`** lists endpoints that everything published is held for until they are discovered: see
  [Required endpoints](#required-endpoints).
- **`UnqueuedPeers`** lists subscribers for which the publisher queues nothing while they are away. A subscriber
  detached when the publisher reserves queue space misses that publication, even if it reconnects before commit.
  Detaching discards its unsent queue. A failed send discards the tevent in flight and its queued tail.

The publisher reserves space before serializing. If every candidate declines, it skips serialization. Any number of
accepting peers share one serialization inside the publishing transaction. Local handlers still participate.

## Required endpoints

A publisher delivers a tevent to the endpoints that it knows subscribe to it. It knows nothing of an endpoint that it has
yet to discover, such as one deployed for the first time. And of one that was down when the publisher started, it knows only what that
endpoint subscribed to before, which its next version may add to. An endpoint names those it can't do without in `RequiredPeers`, in its
declaration, or with `RequirePeers`, on its builder:

[!code-csharp[](delivery-guarantees.cs#requiring_an_endpoint)]

**Each time the publisher starts, it holds every tevent it publishes for each required endpoint, until it discovers that
endpoint.** Then it delivers, in order, those that the endpoint subscribes to, and drops the rest. So it doesn't matter
which of the two starts first. Publishing never waits for a required endpoint, and each required endpoint is on its own: one that is
missing holds up nothing for the others.

| | Exactly-once tevents | Best-effort tevents |
|---|---|---|
| **Held** | in the publisher's outbox, stored in the publishing transaction | in memory |
| **When the publisher restarts** | stay held | are lost |
| **When the endpoint is in `UnqueuedPeers` too** | are held all the same | aren't held |
| **How many** | without a limit. The log warns at 1,000 for an endpoint, and at each tenfold of that | at most 10,000 for an endpoint, as [above](#best-effort-delivery) |

- **An exactly-once endpoint can require an endpoint and list it in `UnqueuedPeers` too.** Then only the exactly-once tevents are held
  for it. Best-effort tevents reach it only while it is connected, from the publisher's start on. That suits an endpoint that must
  get every exactly-once tevent, and [reads the current state](#refreshing-a-subscriber-after-a-gap) of the rest when it returns.
  A best-effort endpoint that lists an endpoint in both fails as it is built: it publishes no exactly-once tevents, so nothing would be held.
- **From the discovery until the publisher restarts,** a required endpoint is a known peer like any other. What it subscribes to is
  decided when a tevent is published, also while it is down.
- **The first discovery after the publisher's start settles what the endpoint gets of what was held.** Say that Shop requires
  Billing, that both are replaced by new versions, one after the other, and that only the new Billing subscribes to
  `OrderShipped`. If Shop is replaced first, the new Shop discovers the old Billing, which still runs. The old Billing doesn't
  subscribe to `OrderShipped`, so Shop drops those that it held, and stores no more of them for Billing until it discovers the new one. If Billing is
  replaced first, it gets every `OrderShipped` that the new Shop publishes.
- **Require an endpoint that will come.** What is held for one that never does stays stored, and grows. The next version
  can stop requiring it: then nothing more is held for it. What is held already stays until the endpoint is discovered, or until
  [you delete it](administration.md#tevents-held-for-a-required-endpoint).

## The types a publisher must know

A subscription names a type by its [type id](~/docs/type-ids.md). A publisher ignores a subscription to an id that it doesn't
map, since it could be to a type that it never publishes.

**So when a type is merged into another, its publishers must go on mapping the old id,** with `ReadRetiredTypeAs`, for as long as
any subscriber may run a version from before the merge. Such a subscriber still asks for the old id. A publisher that no longer
maps it sends that subscriber none of the tevents, and says nothing: neither endpoint can tell that something is missing.

## Refreshing a subscriber after a gap

The subscriber can register a handler for delivery starting or resuming from a particular publisher.
Its first call confirms that the publisher installed this endpoint instance's advertised subscriptions and can
deliver to it. Later calls signal that delivery resumed after tevents may have been lost. The publisher can
report a gap even when its failed send was the last tevent it published. A transaction that selected its
recipients before attachment and committed afterward can also cause a notification.

Each registered handler runs in a fresh scope outside a transaction. Compze runs one invocation at a time
per registration. Several possible gaps can produce one notification. A notification received while the handler
runs leaves another invocation pending. Compze logs a failed handler invocation and retries it. Each endpoint uses
its registered `TimeProvider` for retries. The first delay is 100 milliseconds and doubles on each failure up to
6.4 seconds. A notification exchange with another endpoint gets five seconds per attempt. Endpoint shutdown
cancels the handler's token and joins active invocations. Handlers must be safe to repeat.

The publisher must discover and reach the subscriber. If the registry reuses an address across restarts without
exposing the departure, the subscriber must also discover the publisher so it can identify its new instance.

For example, an invoice list can use the notification to read a **baseline**, the billing endpoint's authoritative
view of its current invoices.

[!code-csharp[](delivery-guarantees.cs#reading_a_baseline)]

**Read the state a subscriber holds about a publisher in this handler.** Read the publisher's state there, and apply its
tevents to it from then on. When a new instance of the publisher starts delivering, the handler runs only once the
subscriber has handled the old instance's last tevent, and no tevent of the old instance is handled after it. So a read
in the handler is never overwritten by an older tevent, and it covers whatever the old instance left undelivered.

Ordinary tevents can arrive on either side of a read. If both carry a revision, apply only the newer state,
including changes in collection membership. For unversioned resources, treat each tevent as a reason to reread and
serialize those reads with the baseline read. Each application decides how to install its view. Handler failures
and observer failures are reported by the receiving endpoint independently of these delivery notifications.

## Consistency: the endpoint is the boundary

After each unit of work an endpoint is consistent, not eventually consistent: what one tessage's handling changed in the
endpoint has been changed in full, by the handlers of every tevent it published there, within the same transaction.
Where a handler lives decides when it runs:

- **Within the endpoint, at once.** A tevent's handlers in the publishing endpoint participate in the publish, and a
  tommand whose handler is in the sending endpoint is handled at once, within the sender's unit of work: no outbox, no
  inbox, and exactly once because it is one transaction.
- **Within the endpoint, after the sender commits, when the handler is deferred.** A tommand handler registered in an
  exactly-once declaration's `RegisterDeferredTommandHandlers` is never run within its sender's unit of work. The
  endpoint stores the tommand in its own inbox within the sender's transaction, and handles it in a unit of work of its
  own once the sender has committed: exactly once, what the endpoint sends itself in the order the senders committed
  unless the handler is unordered, and retried while it fails, as the endpoint's retry policy says. The sender neither waits for it nor sees it fail.
- **In another endpoint, eventually,** with the guarantee its type declares.

So moving a handler to another endpoint, or deferring it, is a decision about consistency, and it is visible where it is
made, in the declarations. The price of the boundary is that everything within it runs in one transaction: each participating
handler adds to the time it holds its locks. When that costs too much, split the endpoint, observe instead of
participating, or send a tommand to a deferred handler, or to an endpoint, that does the work later.

Each sender and publisher has a synchronous form beside its asynchronous one, `Send` beside `SendAsync` and `Publish`
beside `PublishAsync`, with the same guarantees. The synchronous form runs on the calling thread, and so runs only
synchronous handlers: a tevent's participating handlers, and the handler of a tommand handled at once. Encountering one that
returns a `Task`, it fails before any handler runs, saying to call the asynchronous form or make the handler
synchronous. A deferred handler, or one in another endpoint, runs later in a unit of work of its own, so either form
sends to it. `Send` waits for a receiver as `SendAsync` does: see [Readiness and waiting sends](readiness-and-waiting-sends.md).

Work of several steps, each of which must be durable, runs on one endpoint as deferred handlers that each send the next
step to the endpoint itself: once a step's sender has committed, the step is sure to be handled, across crashes and
restarts. Sending one is rejected before the endpoint has started and once its stop has ended; one sent while the
endpoint stops is handled when it next starts.

[!code-csharp[](delivery-guarantees.cs#deferring_a_tommand_handler)]

## What isn't there yet

- **Forgetting an endpoint.** An endpoint knows every endpoint it has discovered, and nothing yet makes it forget one. What
  is owed an endpoint that never returns waits for it: exactly-once tessages in the outbox, and best-effort tevents in
  memory until the queue's bound fails the publishes. While such tessages wait in the outbox, their types can't be deleted:
  see [Deleting a tessage type](administration.md#deleting-a-tessage-type).
