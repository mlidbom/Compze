# Tevents at a set time

**The publishing endpoint keeps the scheduled tevent in its own inbox. When its clock reaches the due time, an
ordinary unit of work publishes the tevent to whoever subscribes then.** A subscriber that joins before publication
can receive the tevent. If the publisher is down at the due time, everyone waits until it returns.
Magnus approved this design on 2026-12-04 in entries 4–5 of topic `794e9d5470f042dc97b8636eb8532f3a`.

A reload can schedule “the time allowed for this start has elapsed.” That fact is true even if the child succeeded
yesterday. A handler looks up the reload and the child it awaited. If the reload still awaits that child, it can
raise its own `Ended.TimedOut` tevent. If the reload has moved on, the handler has nothing to do. This is why a
deadline fits a tevent and needs no cancel operation.

## What a caller writes

```csharp
// In the unit of work that records which child the reload awaits.
publisher.PublishAt(new TimeAllowedForTheStartElapsed(reload.Id, start.Id), reload.DeadlineUtc);
```

Add these members to `IUnitOfWorkTeventPublisher`. Both require an exactly-once endpoint with a durable inbox.
The synchronous form writes the schedule on the calling thread, as a synchronous taggregate participation
handler needs. The async form awaits the write.

```csharp
void PublishAt(IExactlyOnceTevent tevent, DateTime earliestHandlingTimeUtc);
Task PublishAtAsync(IExactlyOnceTevent tevent, DateTime earliestHandlingTimeUtc,
                    CancellationToken cancellationToken = default);
```

“At” is the **earliest** instant at which the publisher may begin publication, measured by that endpoint's UTC
clock. An instant already due becomes eligible once the scheduling transaction commits. The same applies if a
transaction schedules a tevent and remains open past its due time. Require `DateTimeKind.Utc` and preserve the
requested UTC ticks. A coarser clock first sees the instant as due at its next representable reading. The async
call's token can cancel the scheduling write. The caller's commit makes the schedule durable.

**Only plain exactly-once tevents can be scheduled.** A taggregate tevent records a change at a particular
version. The correct version and even whether the change is called for are known only when the taggregate changes.
A taggregate can arrange a plain deadline tevent transactionally, then raise its own tevent when it handles that
deadline. Some taggregate tevents also implement `IExactlyOnceTevent`. Reject them before writing the schedule.
One way to enforce this without a dependency from Tessaging to Teventive is an immediate-publication marker in
Tessaging.Abstractions inherited by `ITaggregateTevent`. Apply the check to the underlying tevent when wrapped.
[Taggregate tevent contract](../../src/Compze.Teventive/Taggregates/Tevents/ITaggregateTevent.cs)

## Two commits, one publication

| When | What commits |
|---|---|
| The caller schedules | Store one private item in the publishing endpoint's inbox, even if it currently has zero subscribers. It contains the due UTC instant and the tevent with its original identity and payload, serialized through Compze's configured serializer and type map. Commit it with the caller's changes. Rollback withdraws the whole schedule. |
| The publisher handles the due item | In one ordinary handling transaction, conditionally claim the private item, invoke the scoped `IUnitOfWorkTeventPublisher.PublishAsync` with the stored tevent, and mark the private item succeeded. Local participation effects, ordinary outbox rows and the mark commit or roll back together. |

Between these commits, no subscriber has received the tevent. The private item yields its original handling
place. No handler slot, transaction, row lock or pooled connection is held for the deadline. Identify the private
item separately from the public tevent so that its claim cannot suppress a legitimate delivery. Keep its type
internal to the publisher. It has no advertised handler, public tommand, observer notification or remote delivery.
The scheduling commit can wake the publisher only after it succeeds.

At publication, the ordinary publisher selects its current local participation handlers and its remembered
remote subscriptions through the normal publisher wrapper and tevent hierarchy. A newly met subscriber can
qualify, including an endpoint met after scheduling. An endpoint whose renunciation the publisher has learned
no longer qualifies. A remembered subscriber that is offline still gets its ordinary outbox row. With no
subscribers at publication the private item can complete normally. A failed publication rolls back fan-out and
local participation together. Its next try is another ordinary publication against the subscriptions then known.

Local observers see a successfully committed publication. Remote observers follow normal admission on their
endpoint. The public tevent gets ordinary observation batching, failure and ordering behavior in both cases.
Every remote receiver receives a normal exactly-once tevent. Its clock, inbox storage format, handling order and
transport protocol need no scheduled-delivery capability. [Delivery guarantees](../../src/Compze.Tessaging/_docs/delivery-guarantees.md) · [Observing tevents](../../src/Compze.Tessaging/_docs/observing-tevents.md)

## Publisher's clock and private inbox wait

`IUtcTimeTimeSource` reads UTC. `ManualUtcTimeSource` lets a test change it. Today `UseFailureMarkTimeSource`
only supplies timestamps for failure marks, and setting the manual source cannot wake the inbox. Use the same
endpoint clock for failure marks and determining which work is due. Generalize the testing override so the test
can install its manual clock on the publisher, and let changing that clock wake interested inboxes.

For the first implementation, encode the due instant in the private item's serialized body and reuse the publisher's
existing durable self-admission, startup scan, claim and mark. On startup, collect future private items separately
from ordinary ready work. Keep them by earliest due time in memory and arm one interruptible wait for the nearest.
A newly committed earlier item, a moved testing clock or shutdown wakes the wait. Subscribe before taking the
snapshot used to arm it, or compare the wake generation when arming it. Otherwise a Friday deadline can sleep
behind one for next month. Recheck the publisher's clock as the due handling is authorized. A backward clock
adjustment can postpone a still-pending publication. Bound the timer recheck for pending work on production clocks
that cannot signal forward adjustments. An empty schedule needs no periodic database scan.

A nontransactional tommand's `RetryAfter` uses the **same private wait** on the endpoint that owns the failed try.
Its work item is the original tommand. Its retry decision records the next eligible time there. A wake makes
that tommand eligible again, with its identity and attempt history. The retry publishes no tevent and creates no
second tommand. [Nontransactional handling](non-transactional-at-least-once-tommand-handlers.md)

## Order, restarts and replacement

* **Publication determines stream position.** Schedule a Friday deadline on Monday, then send two ordinary
  tessages to the same subscriber. Both can arrive and finish on Monday. When Friday's publication commits,
  its ordinary outbox writes take the per-receiver sequence numbers for *that* transaction. The usual declared
  predecessor, admission high-water mark, deduplication and `HandlingOrder` apply. Equal due times make multiple
  private items eligible together. The order their publication transactions commit determines per-pair delivery.
* **A crash before publication.** The scheduling transaction either committed a recoverable private item or left
  nothing. A publisher that dies after commit but before the wake finds the item in its startup scan. If the
  publisher restarts overdue, it can publish as soon as it owns the endpoint and is ready. A different publisher
  with a different `EndpointId` does not inherit the schedule.
* **Two processes at hand-over.** Under the existing endpoint process lock, close admission, stop dispatching due
  work and settle outstanding writes before releasing ownership. The successor with the same `EndpointId` and
  store rescans. An old timer callback is never authority to publish. The private item's transactional claim is
  required in the same unit of work as publication. If the commit acknowledgement is lost, settle the specific
  row before deciding. A succeeded item has already published. A rolled-back transaction can be tried again.
* **Failure during publication.** A local participation handler throwing rolls back every transactional effect
  and the success mark. Apply the publisher inbox's ordinary `RetryPolicy` to this private handling, with delays
  yielding its place. Exhaustion leaves a visible failed item for normal administration and retry. Keep the public
  tevent's identity across retries.
* **A crash after publication.** A committed outbox row stays bound to its original subscriber. A lost transport
  reply after admission redelivers the same stream position. A replacement process using the subscriber's store
  deduplicates it. A different endpoint taking over the subscription gets no copy of that old publication.

## Alternative and cost

**Fix the recipients when scheduling.** Each selected subscriber could receive a future-dated envelope immediately,
then handle and observe it independently with its own clock. Subscribers already holding the envelope could act
with the publisher down. An endpoint that first subscribed before the deadline but after scheduling would miss it.
Implementing this would change the transports, remote inbox persistence, handling order and observation to withhold
a tevent already admitted. Magnus chose publisher-side waiting and accepted that publisher downtime delays everyone.

The approved design costs one private durable item per outstanding publication and one later transaction using
the usual local participation and outbox fan-out. Recovering a publisher reads its outstanding private items.
Keeping the due times in memory costs an entry per pending item and one armed wait per active inbox. Storing
the due time in the private payload reuses the existing inbox storage on all four providers. Ordinary publishers
and remote receivers incur no extra round trips or per-tevent timers. These are structural costs.

There is no cancel API. The subscriber checks its domain state when the tevent arrives. Recurrence, timed
tommands, an independent scheduling publisher and scheduling a taggregate's future mutation are outside the design.

## Black-box specifications

Use the public publisher, local participation, observers and remote handlers. Run `[PCT]` across the transports
and persistence layers. Give the publisher's server-domain pool `Max Pool Size=1` with inbox concurrency greater
than one. Exercise SQLite's single writer as well. Gates and observable commits establish order, and tests move
the publisher's `ManualUtcTimeSource` to make publications due. Wall-clock timeouts only bound a broken test.

1. **The caller's transaction owns the schedule.** Schedule and roll back, then advance past due. Neither local nor
   remote handlers or observers see the deadline. Repeat with a committed schedule. Prove an intervening ordinary
   publication reaches both endpoints before due. Advance to just short, await quiescence, then advance exactly to
   due and observe each effect once. Cover both API forms, an already-due instant, a caller still uncommitted at
   due time, invalid UTC and rejection of an exactly-once taggregate tevent.
2. **Subscriptions are chosen at publication.** With no interested remote endpoint at scheduling, introduce a
   subscriber and establish that the publisher knows its subscription before advancing time. It receives the
   deadline. In the converse case establish renunciation before advancing and verify no delivery. Keep another
   remembered subscriber offline across publication and verify delivery when it returns. Advancing only a
   subscriber's clock must never cause publication.
3. **Downtime delays everyone.** Commit a schedule, stop the publisher, advance its clock past due and keep the
   subscribers alive. No deadline arrives. Restart the same publisher on its store and observe one local change
   and one delivery per matching subscriber. A different publisher identity with the same registrations cannot
   take over the schedule.
4. **Publication and completion are atomic.** Let one local handler write a domain change and another throw.
   Observe the rollback and absence of remote delivery. Let a retry succeed and observe exactly one committed
   change and one remote effect. Repeat with real process hand-over during publication and a lost commit reply.
   Lose a separate remote admission reply after successful publication. Only the original bound subscriber can
   account for that delivery.
5. **Waiting occupies no ordinary capacity.** Schedule more future tevents than the inbox concurrency. An
   ordinary handler and an independent writer both commit through the same single-connection pool while the
   clock stays fixed. Graceful shutdown returns with future schedules pending. Quiescence excludes future items
   and acknowledges a clock wake before reporting idle, so a negative assertion cannot race the dispatcher.
6. **Wake and ordering.** Schedule an earlier deadline while the inbox waits for a later one. Advance only to
   the earlier instant and observe it. Cover backward jumps, equal deadlines and a deadline changing the
   taggregate only while it still awaits that child. Assert per-pair delivery order with ordinary tessages sent
   before and after the due publication. No test assumes ordering between deadlines solely from their dates.

## Implementation order

1. Supply the publisher inbox with its endpoint clock and give the testing clock a deterministic wake and
   quiescence boundary. Exercise an earlier deadline interrupting an existing wait.
2. Add `PublishAt` and `PublishAtAsync`, the plain-tevent check and private durable self-admission. Handle an
   eligible item by publishing in its claiming transaction. Verify rollback, local participation, observation
   and recovery through the public API.
3. Exercise ordinary remote fan-out through all transports and persistence layers. Pin due-time subscriber
   selection, lost replies, identity replacement, two-process hand-over, publisher downtime and the single-pool
   cases. Document publisher-clock timing and ordinary publication semantics when shipping.
4. In the companion handler work, enroll existing tommand retries in the same inbox wait on their recorded due
   time. Keep retry policy and outcomes with their original tommand.
