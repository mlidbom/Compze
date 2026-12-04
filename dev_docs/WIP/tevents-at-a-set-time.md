# Tevents at a set time

**A reload can publish “the time allowed for this start has elapsed.”** Each subscriber decides what that fact
means. A reload still waiting for that start can time out. One whose child already completed has nothing to do.
The elapsed deadline remains true in both cases. Only the reload can decide whether to publish its own
`Ended.TimedOut` tevent.

**Recommendation.** A unit of work fixes the recipients and the UTC instant when it schedules a plain
`IExactlyOnceTevent`. Each recipient admits it immediately and makes it visible when its own clock reaches that
instant. Subscribers can act independently even if the publisher is then down. The cost of this choice is that an
endpoint first subscribing tomorrow misses a deadline scheduled today for Friday. Another consequence is local
consistency. Even the publisher's local handler runs in a later transaction.

Design proposal for `794e9d5470f042dc97b8636eb8532f3a`, following Magnus's example in entry 2.

## What a caller writes

```csharp
// In the unit of work that records which child the reload awaits.
publisher.PublishAt(new TimeAllowedForTheStartElapsed(reload.Id, start.Id, reload.DeadlineUtc),
                    reload.DeadlineUtc);
```

Add these two members to `IUnitOfWorkTeventPublisher`. Both require an exactly-once endpoint capable of durable
publication and self-admission. A lesser composition rejects the call before delivering anything. The synchronous
form writes its rows on the calling thread, as a taggregate participation handler needs. The async form awaits
the writes. Neither invokes a subscriber inside this call.

```csharp
void PublishAt(IExactlyOnceTevent tevent, DateTime earliestHandlingTimeUtc);
Task PublishAtAsync(IExactlyOnceTevent tevent, DateTime earliestHandlingTimeUtc,
                    CancellationToken cancellationToken = default);
```

Require `DateTimeKind.Utc` and preserve the requested UTC ticks. A receiver with a coarser clock first sees a
finer instant as due on the next representable reading. An instant already due still goes through the inbox after
commit. The token can abort scheduling in the caller's transaction. Commit makes the schedule durable.
“At” is an earliest instant on the recipient's clock. A busy or offline endpoint handles the tevent later.
Two machines with different clocks can act at different real times. There is no global simultaneous publication.

**Only plain exactly-once tevents.** A taggregate tevent says a particular taggregate changed at a particular
version and time. Scheduling that change today would assign it a place before the intervening changes are known.
Delaying an already raised tevent would separate its participation handlers from the change they maintain.
Let a taggregate publish `Begun` normally. Its participation handler can schedule the separate deadline tevent in
that same transaction. On Friday the deadline handler loads the taggregate for update and raises whichever tevent
is true then. The scheduled envelope carries its original identity, type and publisher information.

Some taggregate tevents also implement `IExactlyOnceTevent`, so the parameter alone cannot enforce the distinction.
Make immediate publication a marker in Tessaging.Abstractions that `ITaggregateTevent` inherits. `PublishAt`
rejects such a tevent, including a publisher-wrapped one, before any write. This keeps the dependency pointing
from Teventive to Tessaging.Abstractions. [Taggregate tevent contract](../../src/Compze.Teventive/Taggregates/Tevents/ITaggregateTevent.cs)

## When to choose subscribers

| Choice | Subscriber added before Friday | Publisher down on Friday | Local participation and stream order |
|---|---|---|---|
| **Choose endpoints when scheduling, recommended** | A newly subscribing endpoint misses this publication. | Every recipient that already admitted it can handle it. An undelivered outbox row needs its publisher back to finish transport. | Local and remote subscribers wait in their own inboxes. Remote admission follows scheduling-transaction commit order. Handling yields the original place. |
| Publish normally when due | An endpoint the publisher remembers as subscribed at publication receives it. One that has renounced it does not. | All publication waits for the publisher to return. | One durable timer at the publisher. Its due transaction runs normal local participation and binds the normal outbox fan-out. Stream sequence is assigned then. |

The second option expresses a single publication at the publisher's clock and needs less transport work. It is
the better choice if “whoever subscribes on Friday” is the contract. The first fits the operation that schedules
its deadline alongside the child it is already waiting for. In both options, “subscribers” means endpoints the
publisher knows through normal declared subscriptions. No global subscriber census is available.

Under the recommendation, **snapshot endpoint identities, never handler instances**. Use the existing publisher
wrapper and type-compatible subscription matching. Bind one dispatching row per remembered matching remote
`EndpointId`, including those offline. Use the scheduling endpoint's own inbox for a matching local subscription
(including its declared observation interests). Select local handlers/active observers at due time on each bound
endpoint. A new endpoint cannot inherit another's row. A new handler on an endpoint already selected can see it.
Zero subscribers is a successful publication with zero deliveries.

A subsequent renunciation before remote admission follows the normal stranding rules for a bound exactly-once
tevent. Surface the undelivered obligation at the publisher. Never redirect it. After admission the recipient
owns the row. A new roster with no handlers has the ordinary no-handler tevent semantics. Detect an unsupported
scheduled-envelope capability before a receiver can acknowledge it or run a handler early.

## Admission, handling and observation

1. **Schedule.** Store the serialized tevent, its due instant and remote dispatching rows in the scheduling
   transaction. Allocate each receiver's usual sequence number. If the endpoint subscribes locally, advance the
   self-admission counter and insert its due row in the same transaction. Serialization uses Compze's configured
   serializer and type map. Rollback leaves no local effect and no remote obligation.
2. **Admit.** Deliver to each remote inbox immediately over the same stream as ordinary tevents and tommands.
   The receiver compares the declared predecessor with its high-water mark, inserts the original identity/body/due
   instant and advances the mark atomically. It acknowledges admission without waiting for the clock. A duplicate
   cannot change the instant or create a second handling. The normal arrival path queues observers immediately.
   The scheduled path must bypass that queue at admission, including on loopback.
3. **Wait.** Keep future rows out of the ready handling line. If one peer sends an update, a Friday deadline and
   another update, all three are admitted in order and both updates can finish on Monday. No transaction, pooled
   connection, row lock, order reservation or handler slot is held for Friday.
4. **Handle.** When due, give the tevent a fresh position among ready work. A handler that requires serialized
   execution still shares the exclusive slot with ordinary serialized handlers. Only when all matching handlers
   choose `HandlingOrder.None` may this tevent run concurrently with that group. A sender choosing a date must
   not introduce concurrent calls into another endpoint's serialized code. Run the recipient's handlers together
   in the usual claim/handling/success transaction. Use its ordinary `RetryPolicy` for handling failures.
   Relinquish the temporary position during a retry delay. Other ordinary ordered tessages retain their order.
   Equal due times make no promise between scheduled tevents.
5. **Observe.** Preserve independent, best-effort observation, including when transactional handling later fails.
   On first eligibility, durably claim the right to enqueue observation once, then offer the due tevent to the
   local observer dispatcher outside that transaction. Complete this eligibility transition once even when no
   observers are present. A crash in the gap can miss observation, as on ordinary remote admission. Recovery or
   a handling retry cannot enqueue it twice. A due delivery is one observation batch of its own. Observers
   present when it is offered see it as due work, in enqueue order, never as an early member of the scheduling
   unit of work.

The result preserves ordinary per-pair exactly-once in-order **admission**. Default transactional effects of a
scheduled tevent commit once at each bound subscriber that successfully handles it. The original handling position
and participation in the scheduling transaction are explicitly given up. Processing a batch at a subscriber must
not republish the scheduled tevent through its outbox and fan it out a second time.
[Delivery guarantees](../../src/Compze.Tessaging/_docs/delivery-guarantees.md) · [Observation guarantees](../../src/Compze.Tessaging/_docs/observing-tevents.md)

## One receiver clock and one wait for due work

`IUtcTimeTimeSource` reads UTC, `ManualUtcTimeSource` lets a test change it, and `UseFailureMarkTimeSource`
currently supplies timestamps only for failure marks. Assigning to the manual source cannot wake a sleeping inbox
today. Give the inbox one endpoint clock for eligibility, retry due times and failure marks. In the testing package
generalize the override to `UseTimeSource(ManualUtcTimeSource)`. Provide an internal change notification from the
manual source to every interested endpoint. This clock is shared with the workers across awaits and restarts.

Index unfinished delayed work by due UTC instant. Startup reads immediate pending work in admission order and
discovers the earliest delayed work separately. Read due rows in bounded batches. Keep future payloads on disk.
One interruptible wait per active receiver is sufficient. Earlier committed work, a changed test clock or shutdown
wakes it. Subscribe before taking the next due-time snapshot, or compare the wake generation when arming the wait,
so a newly earlier deadline cannot be missed. Recheck the clock when authorizing execution. A backward jump
postpones a still-future instant. It cannot recall an already authorized attempt. Bound the timer recheck while
there is pending work if the production clock cannot notify a forward wall-clock change. An empty schedule needs
no periodic scan. Surface a failed post-commit wake and recover with a scan, as for failed enqueue after admission.

**A tommand retry uses this inbox mechanism privately.** Its failure transaction records the next eligible time
on its existing row. The same wait wakes it, retaining its sender, identity, attempt history and receiver.
There is no publication, subscriber lookup, second stream sequence or new tommand for that retry.
[Nontransactional handling](non-transactional-at-least-once-tommand-handlers.md)

## Restarts and hand-over

* After the scheduling commit, the publisher can recover every bound dispatch from its outbox. A lost
  acknowledgement after a subscriber committed admission causes redelivery of the same stream position and identity.
  Once admitted, a subscriber needs only its own clock and database. A subscriber first reached after the due
  time can handle the tevent immediately.
* If a receiver dies after admission but before its wake, the next process discovers the due row. If it dies
  during handling, transactional effects and the handled mark either both committed or both rolled back.
  After an uncertain commit, wait for that row's write to settle before deciding. Each subscriber settles its
  own result independently.
* During hand-over of the same `EndpointId` and database, join or fence the old dispatcher and settle outstanding
  admissions/claims under the existing endpoint process-ownership protocol. The new process scans under its
  ownership. An old timer firing cannot handle a row twice. A different endpoint taking over the same subscriptions
  acquires none of the retired endpoint's work. Its own deduplication history could never establish what the
  retired endpoint had committed.

## Cost and scope

An optional envelope field across transports, durable storage and a due index on each recipient, plus one shared
wake. A local subscription now costs one durable self-admission on a scheduled publish. A remote subscriber uses
the existing fan-out row and transfer plus its due metadata. Offering observation once costs a durable transition
at eligibility, even if the endpoint ultimately has no active observers.
The alternative that publishes only when due needs one publisher-side timer row and ordinary delivery at that
time. Both have storage proportional to outstanding deadlines. Ordinary publishes need no timers, additional
round trips or sorted subscriber lists. These are structural costs, not measured throughput.

There is no schedule handle to cancel. A deadline handler loads the operation for update and compares the awaited
child and stage. If the child is done, the handler commits without changing the operation. If the deadline wins,
a later child result sees the new stage. Recurrence, timed tommands, scheduling a taggregate mutation and an
independent publisher convenience are outside this design.

## Black-box specifications

Use public publishers, subscriptions, observation, durable handler effects and a shared `ManualUtcTimeSource`.
Run `[PCT]` across transports and persistence layers. Set the server-domain pool to `Max Pool Size=1` with inbox
concurrency greater than one. Exercise SQLite's single writer separately. Gates order work and advancing the
clock makes it due. Wall-clock timeouts only bound a broken specification.

1. Schedule in the transaction that begins an operation. With local and remote matching handlers and observers,
   prove rollback yields no effect or observation, even after advancing time. For a committed schedule, send an
   ordinary ordered barrier to the same peer. Observe its completion before due. Advance to just short, then
   exactly to due. Record each handler's clock on entry. Assert one effect per subscriber and no early observation.
   Cover synchronous and asynchronous publication, past due, invalid UTC and the taggregate-tevent rejection.
2. Bind two subscribers and admit while at least one is online. Start a newly interested endpoint before due.
   The new endpoint sees none. Take the publisher down after the two admissions, advance both subscriber clocks,
   and get both effects. Separately keep a remembered subscriber offline through due, then deliver after restart.
   Verify publisher wrapping and interface subscriptions, including a remote observer-only endpoint.
3. Lose an admission acknowledgement at the transport reply boundary. Hand the receiver's store to another
   process before due, then after due during a transactional handler. One committed effect survives and an
   observation is never duplicated. A different `EndpointId` replacing that subscriber receives no old tevent.
4. Schedule a later deadline first, then an earlier one while the inbox already waits. Advance only to the
   earlier instant. Repeat with a backward jump, equal due times and a clock advanced while down. Verify both
   child-completion/deadline orders. Hold a serialized handler open as a scheduled serialized tevent becomes due
   and measure maximum overlap from inside the consumer. Its value must be one.
5. Admit more future tevents than the inbox concurrency. An ordinary writer and another short unit of work
   finish on the single connection before advancing time. Graceful shutdown returns with the deadlines still in
   the future. Testing-host quiescence counts admissions and runnable executions, excludes durable future work
   and acknowledges a clock wake before reporting idle, so a negative assertion cannot race the due dispatcher.

## Implementation order and decision

1. Generalize the endpoint clock and test wake. Add durable scheduled publication to the local subscriber first,
   including observation, rollback, quiescence and the restriction on taggregate tevents.
2. Carry the due instant through each transport and all four persistence layers. Bind endpoint identities in
   the scheduling transaction. Exercise wire acknowledgement loss, substitution of a subscriber and recovery.
3. Verify bounded startup, earlier-deadline wakes, ordered handler concurrency, retries and the single-pool
   cases. Document the local participation exception and earliest-time guarantee when shipping.
4. Reuse inbox eligibility for the companion handler's retry delays.

**Decisions for Magnus**

1. Should a new subscriber receive a deadline scheduled before it subscribed? I recommend binding subscriptions
   when scheduling. Already-admitted subscribers can then act while the publisher is down. Choosing subscribers
   when due gives the newly subscribed endpoint the deadline and requires the publisher to be up before anyone
   can receive it.
2. Should the API accept only plain exactly-once tevents? I recommend yes. A taggregate can arrange its deadline
   transactionally, and its own transition still happens at the version at which it actually changes.
