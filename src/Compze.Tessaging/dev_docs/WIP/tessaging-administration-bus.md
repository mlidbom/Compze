# Tessaging's administration bus: design

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.

## Status

A design, begun 2026-11-27 by a helper of its own, as Magnus chose on topic 7 of the tessaging-deferred-handling helper.
Its decisions are settled, and increment 1 is being built. The calls made on judgment are listed beside the decisions,
for Magnus to overrule.

- **Decision 1 is settled:** every endpoint serves its own administration (Magnus, on this helper's topic 1, 2026-11-28).
- **Reworked the same day on his comments on that topic:** the administration bus routes its tevents with Tessaging's
  tevent routing, and shares no resources, transports or ports with the application's bus. The first version served
  administration on the endpoint's application transport server, beside discovery, and had endpoints pull notices from a
  journal; both are gone.
- **Magnus approved the rework, 2026-11-28, with these corrections on topic 1:**
  - **Not an endpoint of its own:** agreed.
  - **Administration tevents are observed through an API of the administration bus's own,** not `ObserveTevents`, whose
    promises they don't keep: they may come from a unit of work that rolled back, or while one runs.
  - **Publishing one never blocks or noticeably slows the handling that raised it.**
  - **The administration transport starts as the named pipes,** since no bus has security yet, and must work across the
    network in real applications.
  - **First up, last down:** agreed.
- **Decision 2 is settled the same day, on his comments on topic 3:** the administration API is a typermedia API on the
  administration bus, with the types a consumer holds public and the great majority internal, addressed with
  `navigator.At(endpointId)`, which the application's bus needs anyway.
- **Magnus approved those calls the same day, as a start:** "That sounds like a good starting point. Let's try it and see what
  happens." Pages that only structure the API create their own results, with no round trip. Increment 1 is being built
  on that word, as the build plan below says; he approved the plan's decisions, closing topic 3.
- **Steps 1 and 2 of increment 1 are built:** the inbox's administration storage, and the administration API on
  `ITessagingAdministration.Navigator`. As built, the mark-failure window is closed by construction rather than by rejecting the retry: see the
  walk through a retry.
- **Step 3 is built:** administration tevents, in the endpoint's own process. As built, its queues are bounded queues
  under a lock of their own rather than the BCL's channels, so that a drop is reported without a race: see "Publishing never
  slows what raises it".
- **The administration API got a navigator of its own,** `IAdministrationNavigator`, on Magnus's go on topic 6: the compiler
  keeps the two buses apart.
- **Step 4 is built:** each tessage marked failed is published again after each start.
- **Step 5 is done, and with it increment 1:** the public page `_docs/administration.md`, Compze.Tessaging's changelog,
  pointers from the current-state documents, and the failed-tessage todo marked as superseded by this design.
- **Magnus approved the four places where the build departed from this design** (on topic 7 of this helper, 2026-11-28): a
  retry takes turns with marking failed instead of being rejected; bounded queues under a lock of their own instead of the
  BCL's channels; the storage takes the mark's time; and a drop is reported to every observer of
  `IAdministrationTeventsDropped`. Each is written into the sections above.

Magnus, on topic 7, 2026-11-27:

> Tessaging at current completely lacks a "management bus" (not sure about that name) ... It is not a tevent that any
> domain other than the bus(compze) itself owns, and it can hardly use the existing guaranteed delivery mechanisms since
> that would both be performance prohibitive and a catch 22 if any handler of management tevents or commands ever fail...
>
> So this needs us taking a big leap back and considering the BIG picture of managing tessaging infrastructure in
> production, building administration APIs for it etc. If we just duct tape something onto the bus that can sorta-kinda
> support this use case and nothing else I think we will bitterly regret it in the not too distant future...
>
> my thinking is that the admin API for tessaging will itself be a tessaging endpoint, but NOT a guaranteed delivery one

Magnus, on this helper's topic 1, 2026-11-28:

> Oh come on. We have super competent tevent routing and we are throwing all of that out the window to avoid figuring out
> how to leverage it in the administration bus without it slowing things down? ... Maybe by behavior similar to a best
> effort endpoint but much less forgiving of peers being down? If no admin UI is up and subscribed and available right
> now, the tevents are dropped on the ground?

> They should not be sharing resources, transports, port etc. The admin bus has its own endpoints.

> It's own ports etc at least... maybe calling it its own endpoint is off the mark.

This document calls it the **administration bus**: the bus through which Tessaging's own infrastructure is seen and acted
on in production, beside **the application's bus**, which carries the tessages of the application's domains. "Admin bus"
is Magnus's word; "administration" is the one Tessaging's documents already use, for peer administration and failed-tessage
administration.

## The headline

**The administration bus is a Tessaging bus of the endpoints' own, beside the application's, sharing none of its
transports, ports, connections or queues, and never using guaranteed delivery:**

1. **Every endpoint joins the administration bus through an administration transport of its own:** a transport server of
   its own, on a port or pipe of its own, with connections, bounds and a registry of their own. It stays the same endpoint,
   with the same `EndpointId`: it is not an endpoint of its own.
2. **Every endpoint serves an administration API about itself on it:** tueries to see and tommands to act, at most once,
   handled outside the inbox, addressed to the endpoint by `EndpointId`.
3. **What an endpoint says about itself is an administration tevent,** routed by Tessaging's tevent routing, by type
   compatibility, and observed through the administration bus's own API. It reaches only the observers connected right
   now; otherwise it is dropped. Publishing adds it to an in-memory queue. This never fails, blocks or noticeably slows
   the handling that raised it. A drop is reported, so an observer knows to read the record again.
4. **The endpoint's own tables are the durable record.** An administration tevent only says when to look again.
5. **Only the endpoint that owns state changes it:** a running endpoint through its administration API; a stopped or
   retired endpoint through its storage, by a process that holds its process lock for the act.
6. **Administration keeps working while the application's handling is stuck,** and is up before the application's bus at
   a start and after it at a stop.
7. **Authorization sits above the transport seam.** The administration transport starts as the named pipes, which admit
   only the current user, unless the endpoint declares another. Real applications need it across the network, with a
   transport that authenticates its callers.

**The first increment serves Cloyt's hub, with no transport at all:** this endpoint's failed tessages, read in
its own process, their retry, and the administration tevents for a failed handling attempt and a tessage marked failed, observed in its
own process.

## The need

### What is gathered, each with its record

| Need | Record | Served by |
|---|---|---|
| See failed tessages, retry them once the problem is fixed | [failed-tessage administration](../TODO/failed-tessage-administration.md) | Increments 1, 3 |
| Receive notification that a tessage was marked failed: alerting, and a flow that must end | the same; topic 7 | Increments 1, 4 |
| Receive notifications of each failed handling attempt, not only from a console warning | Magnus, on tooling-with-magnus's topic 325, forwarded 2026-11-28; recommended by tessaging-and-taggregates and tooling-owner | Increments 1, 4 |
| Resolve orphaned tessages per kind; an archive; reject decommissioning while anything is owed | [peer administration](peer-administration.md) | Increment 6 |
| Drop a retired endpoint's storage, rejected while its process lock is held | `ITessagingSqlLayer.IEndpointCatalogSqlLayer`; [storage](../storage.md) | Increment 7 |
| Distributed quiescence, readiness's sibling | [the style-substrate evaluation, question 6](../DONE/style-substrate-and-hosting-evaluation.md) | Increment 5 |
| Authorization by tessage type, above the transport seam | [TCP transport and discovery](../TODO/tcp-transport-and-discovery-across-machines.md), "A pipeline belongs above the seam" | Increments 3, 8 |

### The big picture: what running Tessaging in production requires of it

- **Seeing.** Which endpoints make up the suite, which run, and where. Which peers each endpoint knows. What each holds:
  failed tessages, tessages owed to a peer that is down, stranded ones, best-effort queues. Who holds a process lock.
- **Acting.** Retry a failed tessage. Resolve what will never be delivered: archive it, with the decision recorded. Remove a known
  peer that is gone for good. Drop a retired endpoint's storage. Later, perhaps, pause sending ahead of an update.
- **Notifications.** A handling attempt failed; a tessage was marked failed; tessages were stranded; an endpoint lost its process lock's
  session. For alerting, for a console, for an application's own log, and for a flow that waits on a step.
- **Winding down and coming up.** Readiness: safe to take traffic. Quiescence: safe to stop.
- **The same, securely,** across processes and machines.

### The waiting consumer: Cloyt's hub

A deferred step that fails until its `RetryPolicy` gives up is marked failed, and the operation's request then waits for
ever ([durable multi-step work on one endpoint](../DONE/durable-multi-step-work-on-one-endpoint.md)). Until it receives that notification, the
hub's handler catches the failure itself and records the operation's end, which gives up the retries. The hub's need is in
its own process: its own endpoint marks its own tessage failed.

It needs notification of each failed handling attempt as well. A step's handler once ran on a thread of its own, and the inbox's next
database read went on on that thread. When the thread ended mid-read, Windows cancelled the read, the handling rolled
back, and the inbox retried the step at once: it typed into a session twice, every ten minutes or so. It went unseen
for days, since the only trace was a warning that Compze's global logger wrote to the console. Cloyt now routes
Compze's warnings into the hub's log, but an application should receive notification of a failed handling attempt through Tessaging itself.

## What the administration bus holds to, and why

- **It is the bus's own, and shares nothing with the application's bus** but the endpoint's identity, its process and its
  database, where the record is. Its transport, ports, connections, registry, known peers and bounds are its own. So a burst
  of administration tevents can't fill the application's best-effort queues, nor make its publishes fail with
  `BestEffortTeventQueueOverflowException`, and nothing the application does can starve administration.
- **It uses Tessaging's own machinery,** as a bus of its own: tevent routing by type compatibility, advertisements,
  discovery through a registry, routers keyed by `EndpointId`. What it adds is a delivery rule, not a second machinery.
- **Never guaranteed delivery.** Magnus's two reasons: it would cost too much, and a failing handler of an administration
  tessage would be a catch-22. So tueries and tommands are at most once, and every act is safe to repeat: it acts only when
  its precondition holds, such as a retry only of a tessage marked failed. Administration tevents are dropped rather than
  queued. The failed-tessage todo gave a third reason, that an exactly-once retry tommand would queue behind the very
  tessage blocking the queue. Since the handling order, it holds only for `HandlingOrder.Ordered`: a handler registered
  with `HandlingOrder.Unordered` doesn't queue behind it. Magnus's two reasons stand on their own.
- **The durable record is the endpoint's own tables,** read through the endpoint, never by the administering side from the
  tables (agreed in the failed-tessage todo): the endpoint owns its inbox, its handling claim and its handlers.
- **Never slows what raises it.** A handler, a handling attempt or the inbox that causes an administration tevent never waits for it to
  be observed or sent: publishing adds it to an in-memory queue, and everything after it happens elsewhere (section 3).
- **Nothing waits for the administering side, and nothing is queued for it while it is away.** An administration tevent goes
  only to the observers connected at that moment, within a small fixed bound, so an administration UI that comes and goes
  costs the suite nothing durable, and nothing at all while it is away.
- **Administration works while the application's handling is stuck.** It is served by the administration transport, not by
  the inbox, so a tessage blocking the ordered queue cannot block administration, nor can the 20 tessages the inbox may execute at
  once when their handlers use unordered handling.

## 1. Every endpoint on the administration bus

- **The administration transport:** a transport server of the endpoint's own for the administration bus, on a port or pipe
  of its own, and the connections its administration router makes. Increment 3 builds it.
- **The same endpoint:** the administration transport responds for the endpoint's `EndpointId` and name. Nothing is
  declared twice, and the administration side has no identity, container or lifecycle of its own beyond the endpoint's.
- **Its own registry,** derived from the application's: the endpoints that find each other through a registry find each
  other's administration transports through its administration counterpart, with no configuration, and no application
  router ever sees an administration address.
- **Its own advertisement,** returned in response to the endpoint-information query on the administration transport: the
  administration tevents the endpoint's observers subscribe to, and the administration API it serves. It is the existing
  advertisement format, describing the endpoint's administration side alone.
- **Its own set of known peers, for the process's lifetime only.** Nothing of the administration bus is written to the endpoint's
  database, so an administration UI leaves no peer behind in any endpoint.
- **Connections only where they are used:** the administration router connects to the endpoints whose administration
  advertisement subscribes to administration tevents this endpoint publishes, and to the endpoints it administers while it
  administers them. An endpoint that observes nothing and administers nothing is connected to by the observers alone.
- **First up, last down:** `StartAsync` starts the administration transport before the application's bus, and `StopAsync`
  stops it after. So an endpoint whose start hangs, in its recovery scan or waiting for its database, can be seen. Acts on
  the inbox before its recovery scan, or after its stop, are rejected, as the deferred-handling design rejects a send to the
  endpoint itself.

## 2. The administration API: a typermedia API on the administration bus

Seeing and acting are a typermedia API: resources holding the tueries that reach other resources and the tommands that act
on the endpoint (Magnus, on topic 3, 2026-11-28: "Surely we can decide which of the types we make public and must version
control as public, and keep the great majority internal?"). It is navigated with a navigator of its own,
`IAdministrationNavigator`, which takes only the administration API's tueries and tommands, so that the compiler keeps the
two buses apart (Magnus, on topic 6 of this helper, 2026-11-28, which reshaped the first version: that one was navigated with
the application's `IRemotableTypermediaNavigator`, and rejected the other bus's tessages at run time).

### Public API (sketch)

```csharp
namespace Compze.Tessaging.Administration;

//review-naming:administration:
///The administration bus as this endpoint sees it. In every endpoint's container, as a singleton.
public interface ITessagingAdministration
{
   ///Navigates this endpoint's own administration API, in its own process: no transport, no authorization.
   IAdministrationNavigator Navigator { get; }

   ///The endpoints this endpoint finds on the administration bus, besides itself.
   IReadOnlyCollection<IAdministeredEndpoint> DiscoveredEndpoints { get; }
}

//review-naming:administration:
///An endpoint on the administration bus.
public interface IAdministeredEndpoint
{
   EndpointId Id { get; }
   string Name { get; }

   ///Navigates this endpoint's administration API on the administration bus. Every tuery and tommand goes to this
   ///endpoint, since every endpoint serves the same ones.
   IAdministrationNavigator Navigator { get; }
}

///Takes only the administration API's tueries and tommands; async only.
public interface IAdministrationNavigator
{
   Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery, CancellationToken cancellationToken = default);
   Task PostAsync(IAdministrationTommand tommand, CancellationToken cancellationToken = default);
}

///Only Compze implements them: each has an internal member, which runs it against the endpoint in its own process.
public interface IAdministrationTuery<TResult>;
public interface IAdministrationTommand;

//review-naming:administration:
///Where an endpoint's administration API starts: a tuery of each part of it. Made in the caller's process; they hold
///nothing of any endpoint's state.
public static class EndpointAdministration
{
   ///The first page of the tessages the endpoint's inbox has marked failed. Empty on a best-effort endpoint, which has no
   ///inbox.
   public static IAdministrationTuery<FailedTessagesPage> FailedTessages { get; }
}

///A page of the tessages an endpoint's inbox has marked failed. No order is promised.
public sealed class FailedTessagesPage
{
   public IReadOnlyCollection<FailedTessage> FailedTessages { get; }

   ///The next page, or null on the last.
   public IAdministrationTuery<FailedTessagesPage>? Next { get; }
}

///A tessage the endpoint's inbox marked failed: its retry policy gave up on it, and it waits for an administrator.
public sealed class FailedTessage
{
   public TessageId Id { get; }
   ///The endpoint itself, for what it sent itself.
   public EndpointId Sender { get; }
   ///Text: the administering side need not map the application's types.
   public string TessageTypeName { get; }
   ///As the endpoint's serializer wrote it.
   public string Body { get; }
   public int FailedHandlingAttempts { get; }
   public TimeSpan FailingDuration { get; }
   ///New: recorded by the mark, for display only.
   public DateTime MarkedFailedUtc { get; }
   ///The last handling attempt's exception: its type, message and stack trace, as text.
   public HandlingFailure LastFailure { get; }

   ///The tommand that retries the tessage: it is handled again, out of its pair's order. Posting it again, or after another
   ///retry, does nothing more.
   public IAdministrationTommand Retry { get; }
}
```

Retrying from the hub's own tooling, say:

```csharp
var failed = await administration.Navigator.GetAsync(EndpointAdministration.FailedTessages);
foreach(var tessage in failed.FailedTessages.Where(it => it.TessageTypeName.Contains("WorktreeRemovalStep")))
   await administration.Navigator.PostAsync(tessage.Retry);
```

- **What is public, and versioned as public:** the entry interfaces, the navigator, the entry tueries and the resources,
  the types a consumer holds. **What stays internal:** the tuery and tommand classes behind every `IAdministrationTuery`
  and `IAdministrationTommand`; the wire format; the transport, the registry and the dispatcher. So a tuery's shape can
  change between releases while the resources stay.
- **Underneath, the tessages are typermedia's own kinds,** remotable tueries and at-most-once typermedia tommands, so that
  the administration bus carries them as typermedia carries any. An internal marker, `IAdministrationTessage`, excludes
  them from the application's bus: its navigator rejects one, should a cast get one to it, and no application
  advertisement ever lists one.
- **Each navigator is addressed to one endpoint:** `ITessagingAdministration.Navigator`, or an `IAdministeredEndpoint`'s `Navigator`. The
  application's bus needs addressing one endpoint too, with `IRemotableTypermediaNavigator.At(EndpointId)` (below).
- **Parameterized entry tueries,** such as the failed tessages marked failed since a time, come when a consumer needs one:
  a filter on `MarkedFailedUtc` wants the index the inbox table lacks (the `todo:urgent:` in `IInboxSqlLayer`).

The names marked `review-naming:` are chosen, not decisions. `TessageTypeName` is text on purpose, and meets the existing
todo on `PersistedPeer.HandledTessageTypes` that type ids travel as plain strings.

"Retry" is the administrative act. "Try again" stays the retry policy's word for its own handling attempts, as in the inbox today.

### Mechanism: this endpoint, in its own process

`ITessagingAdministration.Navigator` runs the administration handlers in the endpoint's own process: no transport, no serialization, as the
handler map serves what an endpoint sends itself. The handlers read the inbox's table outside any transaction, and the retry
runs in a transaction of its own. Navigating within a transaction fails at once, as for any navigator, since the same
navigation on another endpoint can't take part in the caller's transaction.

### Mechanism: another endpoint, on the administration bus

- **The administration bus's own format:** the wire format discovery already uses (`EndpointInformationQuerySerializer`),
  renamed for what it then is. So an administration UI administers endpoints whatever serializer each declares.
- **Addressed by `EndpointId`, a capability both buses need.** Every endpoint serves the same administration tueries and
  tommands, so routing by type can't pick one. The application's bus has met the same need, several endpoints serving one
  role such as one per running IDE for Cloyt's IDE plugin, then called Cloyd, and Magnus expects it to be necessary
  anyway (topic 3, 2026-11-28). So it is built once, as the first option of [addressing one endpoint among
  several](../TODO/addressing-one-endpoint-among-several.md) has it: `navigator.At(endpointId)`, a navigator whose every
  navigation goes to that endpoint. On the application's bus, a navigation that names no endpoint follows the
  exactly-one-route rule; on the administration bus, every navigation names one.
- **To the address the router has for that id now,** so a link or form taken from a resource keeps working across the
  endpoint's restart, which moves its generated address. On the administration bus, an endpoint not reachable now fails the
  navigation at once, without the handler-availability timeout: an administrator wants to see that it is down.
- **Run once.** The administration executor is its own, so the retries of `TypermediaHandlerExecutor`, which runs a handler
  that threw up to five times, don't apply.

### What each tier serves

- **Pages that only structure the API create their own results** where they are navigated, as `EndpointAdministration`
  does: no round trip, since they hold nothing of the running endpoint's state (Magnus, on topic 3, 2026-11-28). Only the
  pages that show the endpoint's state, such as a page of failed tessages, require the endpoint to execute the tuery.
- **What each tier serves:** a best-effort endpoint serves its identity, its process-lifetime peers and its best-effort
  queues; an exactly-once endpoint adds its inbox, its outbox and its durably stored known peers. A part a tier doesn't have
  returns an empty result, as a best-effort endpoint's empty page of failed tessages does. Increment 1 serves only
  the failed tessages.

## 3. Administration tevent notifications

An **administration tevent** is a tevent an endpoint publishes about itself on the administration bus, as it happens. Only
Compze publishes them. Its root type derives from no tevent type of the application's bus, so the compiler excludes it from
every application API: the application's publishers and `ObserveTevents` can't take one.

### Public types (sketch)

```csharp
namespace Compze.Tessaging.Administration;

//review-naming:administration:
///A tevent an endpoint publishes about itself on the administration bus. Observed, never handled; delivered only to
///observers connected when it is published. Unlike the application's tevents, it may report a unit of work that rolled
///back, or one still running.
public interface IAdministrationTevent
{
   ///The endpoint the tevent is about, which published it.
   EndpointId Endpoint { get; }
}

///A handling attempt in the endpoint's inbox failed. The inbox retries the tessage or marks it failed.
public interface ITessageHandlingAttemptFailed : IAdministrationTevent
{
   TessageId TessageId { get; }
   EndpointId Sender { get; }
   string TessageTypeName { get; }
   ///How many handling attempts for this tessage have failed, this one included.
   int FailedHandlingAttempts { get; }
   TimeSpan FailingDuration { get; }
   HandlingFailure Failure { get; }
}

///The same, typed by the tessage that failed, for observers that know its type, as IPublisherTevent<TTevent> is typed by
///the tevent it wraps.
public interface ITessageHandlingAttemptFailed<out TTessage> : ITessageHandlingAttemptFailed where TTessage : ITessage
{
   TTessage Tessage { get; }
}

///The endpoint's inbox marked a tessage failed: its retry policy gave up on it.
public interface ITessageMarkedFailed : IAdministrationTevent
{
   TessageId TessageId { get; }
   EndpointId Sender { get; }
   string TessageTypeName { get; }
   int FailedHandlingAttempts { get; }
   TimeSpan FailingDuration { get; }
   DateTime MarkedFailedUtc { get; }
   HandlingFailure LastFailure { get; }
}

public interface ITessageMarkedFailed<out TTessage> : ITessageMarkedFailed where TTessage : ITessage
{
   TTessage Tessage { get; }
}

///Published by this endpoint for its own observers when administration tevents from Endpoint may have been dropped on the way.
///The observer reads the record again.
public interface IAdministrationTeventsDropped : IAdministrationTevent;
```

### Observed through the administration bus's own API, never handled

```csharp
public abstract class EndpointDeclaration
{
   //review-naming:administration:
   ///Declares this endpoint's observers of administration tevents: its own, in its process, and other endpoints', on the
   ///administration bus.
   protected virtual void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) {}
}

//review-naming:administration:
public interface IAdministrationTeventObservationRegistrar
{
   ///Observes the administration tevents compatible with TAdministrationTevent.
   IAdministrationTeventObservationRegistrar ForTevent<TAdministrationTevent>(
      Func<TAdministrationTevent, IScopeResolver, Task> observer) where TAdministrationTevent : IAdministrationTevent;
}
```

- **Not `ObserveTevents`,** whose promise is committed facts only (Magnus, 2026-11-28). An administration tevent may report
  a unit of work that rolled back, as `ITessageHandlingAttemptFailed` does, or one still running, as a later "handling is slow"
  tevent would. The surface says so where it is declared.
- **What it preserves of observation:** off-thread, a queue for each observer, no transaction, never retried, and an
  observer's failure reported to the background-exception reporter (`IBackgroundExceptionReporter`). Nothing waits for an
  observer, so there is no catch-22.
- **Never handled:** there is no handler verb for an administration tevent. Handled in a transaction or by the inbox, it
  would bring the catch-22 back.
- **Typed by the tessage that failed,** in the endpoint's own process, where it can deserialize what it stored: an observer
  of `ITessageMarkedFailed<IWorktreeRemovalStep>` gets exactly those, through type compatibility and covariance, as
  Compze's wrapped tevents are routed. On the wire the failed tessage travels as text with its type name, in the
  administration bus's format; the observing side gives the typed form when it maps that type, and the untyped one always.

### Publishing never slows what raises it

- **Publishing queues the data in memory in constant time:** the endpoint puts what the tevent is made from into a
  bounded queue of its own, which returns at once, and drops it when the queue is full. No I/O, no serialization, no
  await; the queue's lock is held only to enqueue. What is enqueued is what the inbox already has: ids, counts, the
  tessage it already deserialized, and the exception itself; turning the exception into text, and making the form typed
  by the tessage, happen later.
- **A full queue drops the tevent,** which is then reported as below. The handling goes on as if nothing happened.
- **Everything else happens on the administration dispatcher's pumps.** The publishing queue's pump makes each tevent and
  passes it to its own process's observers, each through a bounded queue of its own, and, in increment 3, to each connected
  subscriber on the bus, serialized into that connection's bounded send buffer. A slow observer or subscriber fills only
  its own queue or buffer, and drops only its own tevents.
- **Why not the BCL's channels,** as first planned: a drop must be reported even when nothing is published after it, and a
  channel's `TryWrite` failing reports the drop outside the channel's lock, so its reader may drain the channel and park
  before the drop is counted, and never report it. A queue that records "something was dropped" under its own lock, beside
  its items, stops its pump only once both are done. Compze.Threading's `IAwaitableThreadShared` holds it
  (`Administration/_private/Tevents/DroppingDispatchQueue.cs`), as the application's tevent observation queues are held.
- **The republication at a start waits for room** instead of dropping, since it runs on a task of its own, off the start's
  path and off every handling's.

### Delivered only to observers connected now

- **The delivery rule,** below best-effort: an administration tevent goes to each subscriber on the administration bus
  that is connected at the moment it is published, into that connection's small fixed bound. A subscriber that isn't
  connected doesn't get it. A full bound or a failed send drops it for that subscriber. Nothing is queued while a peer is
  down, nothing is held before first contact, nothing is probed or drained, and the publisher never fails.
- **A drop is reported, never hidden.** Each administration tevent carries its sequence number in the publisher's stream to that
  subscriber, and the publisher's process instance. When the observing endpoint sees a jump, or a new process instance of
  an endpoint it knew, it notifies its own observers through `IAdministrationTeventsDropped` for that endpoint, and they read
  the record again. A UI reads the record when it first discovers an endpoint, too.
- **The same, in the endpoint's own process:** a full queue drops the tevent, and every observer of
  `IAdministrationTeventsDropped` is notified, through its own queue, for its own endpoint. Every one, not only the
  observer that missed it: each `ForTevent` is an observer with a queue of its own, so an observer of `ITessageMarkedFailed`
  that misses a mark is notified of it only through its declaration's observer of `IAdministrationTeventsDropped`.
  If the observer queue is full, it reports the drop before delivering its next tevent.
- **Order:** each observer gets an endpoint's administration tevents in the order they entered its channel.

### In the endpoint's own process: notification at least once

- **Its own observers are notified in its own process,** by the administration dispatcher, through no transport.
- **A tessage marked failed is reported again at each start.** A crash between the mark's commit and the observer's end would
  lose it, and a flow such as the hub's would wait for ever. So, after each start, off the start's path, the endpoint pages
  through its tessages marked failed and publishes `ITessageMarkedFailed` again for each. No row, column or outbox is
  added: the failed mark is the record, and the start's scan reads it. Observers must then be safe to repeat, as a
  handler's effect outside its database already must. Connected observers on the administration bus get it again too;
  they key it by `TessageId`.
- **A failed handling attempt is reported at most once,** and not again at a start. It is history: the inbox row stores only the count and the
  last exception, and the next attempt's failure, if there is one, is reported in its turn. The inbox publishes it right after it
  records the failed handling attempt. Today the only trace is a warning in Compze's log, written as the inbox waits to retry. An
  observer of `ITessageHandlingAttemptFailed` receives notification of every failed handling attempt, which is what an application's log needs, and what the hub
  lacked.

## 4. Administering the suite

**The suite** here means the endpoints that find each other through one registry, and so through its administration
counterpart.

- **Any endpoint administers the endpoints it finds on the administration bus.** `DiscoveredEndpoints` is the endpoints
  its administration registry lists now. The cost is nothing until it is called.
- **An administration UI is an endpoint like any other:** Magnus's "a tessaging endpoint, but NOT a guaranteed delivery
  one", a best-effort endpoint whose application conversation may be empty. It joins the administration bus through its
  administration transport, observes administration tevents, and calls `DiscoveredEndpoints`. The failed-tessage todo's
  Blazor app, run in an endpoint, or an Avalonia app, sits on these interfaces.
- **Its `EndpointId` is stable,** since the application's bus records it as a known peer if it converses there, as any endpoint.

## 5. Authorization

- **Today no transport authenticates its callers.** The named pipes admit only the current user
  (`PipeOptions.CurrentUserOnly`); the ASP.NET Core transport listens on `127.0.0.1`, open to every user of the machine.
- **What the administration bus adds to the exposure:** bodies of failed tessages, which may hold personal data, and acts.
- **Increment 3's default, a start:** the administration transport is the named pipes, whatever transport the
  application's bus uses, since they vouch for their caller (Magnus, 2026-11-28: "We can start there since we have no
  security in the other buses yet, but this will absolutely need to work across the network in real life applications"). They are in Compze.Tessaging itself, so the default needs no package. An
  endpoint declares another, in a lab on an isolated network say, the way it declares its application transport with
  `ConfigureTransport`:

```csharp
//review-naming:administration:
public EndpointBuilder AdministrationTransportProtocol(Action<IComponentRegistrar> registerProtocol);
```

- **Where it is checked:** on the administration transport's request handling, above the seam, before dispatch, so it
  serves every transport. The transport passes it what it knows of the caller: today "this machine's user" or nothing.
- **Across the network, required for real applications:** the administration bus waits for the same transport that
  authenticates its callers across machines as the application's bus, from [TCP transport and discovery across
  machines](../TODO/tcp-transport-and-discovery-across-machines.md). With addresses of its own, it can then listen on
  another network interface than the application's, as Akka Management does "in most cases".
- **Later, increment 8,** when a transport authenticates its callers: authorization by act, such as reading bodies apart
  from retrying, on the general pipeline above the seam.

## 6. Administration of stopped endpoints

A stopped or retired endpoint serves nothing, but its storage stays in its domain database: failed tessages, rows it owes
its peers. The endpoint's process lock already makes "one process per endpoint" hold, so:

- **Any process whose endpoint joins the same domain database can act on another endpoint's storage while holding that
  endpoint's process lock,** for the act's length, through the SQL layers for that endpoint's table-set.
- **By construction, never both:** while the act holds the lock, the endpoint's start is rejected loudly, with
  `EndpointAlreadyRunningInAnotherProcessException` naming the administering process; while the endpoint runs, the act is
  rejected.
- **What it serves:** the failed tessages of a stopped endpoint, retried by marking them unhandled for its next start's
  recovery scan, which is today's manual workaround made safe; archiving them; and the storage drop, which is rejected while
  the table-set holds anything not finished.

## The catalogue of acts

| Act | Tier | Who performs it | Increment |
|---|---|---|---|
| Read failed tessages | Exactly-once | The running endpoint | 1 (in-process), 3 (bus) |
| Retry a failed tessage | Exactly-once | The running endpoint | 1, 3 |
| Observe failed handling attempts and tessages marked failed | Exactly-once | The endpoint's own process; observers on the bus | 1, 4 |
| Read work counts; await the suite's quiescence | Both | Each running endpoint; the administering endpoint aggregates | 5 |
| Archive a failed tessage | Exactly-once | The running endpoint | 6 |
| Resolve a stranded or undelivered tessage: archive it, or send it again | Exactly-once | The sending endpoint | 6 |
| Remove a known peer, rejected while anything is owed to it | Both | The endpoint that knows the peer | 6 |
| Retry or archive a stopped endpoint's failed tessages | Exactly-once | A process holding its process lock | 7 |
| Drop a retired endpoint's storage | Exactly-once | A process holding its process lock | 7 |

## Exactly-once in order, walked through

### A retry

- **The act:** one conditional update from `Failed` to `UnHandled`, the failing duration back to zero, atomic in itself. The
  earlier failures' count and last exception stay, for display, until the next failed handling attempt replaces them. The update that
  changed the row then reads the row's type and body, which never change, and the inbox enqueues the tessage in its
  ready queue, which looks up its handling order in the handler map as for any enqueue: at the end of the queue for
  `HandlingOrder.Ordered`, dispatched as soon as it is ready for `HandlingOrder.Unordered`.
- **Exactly once, by construction.** A row marked failed was never handled successfully: every handling attempt's unit of work rolled
  back. The claim still requires `UnHandled`, and the claim, the handler's work and the success mark still commit together.
  So the retry starts its first and only successful handling, whatever happens around it.
- **Two retries at once,** or one delivered twice: only the update that changes the row enqueues the tessage. The other
  finds nothing marked failed and succeeds, doing nothing.
- **The mark-failure window, closed by construction.** The inbox marks a tessage failed in the database, then releases it
  from its ready queue. A retry between the two would enqueue the tessage while the queue still holds it. So the changes
  of a failed mark take turns, each with the change of the queue that goes with it: marking a tessage failed and releasing
  it, or making a retried one unhandled again and enqueueing it (`Coordinator.MarkFailedExclusivelyAsync` and
  `RetryExclusivelyAsync`). Within its turn, a retry finds the ready queue holding the tessage only when it isn't marked failed, as
  while a handling attempt runs, and then does nothing, without touching the row: so it never waits on the row lock of a running
  handling attempt. As built, this replaces the design's first proposal, rejecting the retry while the queue holds the tessage and having
  the caller retry: posting a retry twice now does nothing more, whenever the second arrives.
- **Out of order, as agreed.** Marking failed gave up the tessage's place in its pair's order. A retry handles it after
  whatever its pair's later tessages have reached. The pair's admission is untouched: the high-water mark never moves back,
  so the sender's stream goes on. A tessage whose handlers used `HandlingOrder.Unordered` had none to lose.
- **Crash windows.** Before the commit: still failed, nothing lost. After it and before the enqueue: an `UnHandled` row,
  which the next start's recovery scan enqueues, in admission order among the unhandled ones: out of order either way.
- **Restarts:** the failed rows wait in the table-set and are listed again.
- **Replacement topologies:**
  - **The endpoint's next process,** same `EndpointId`: the navigator addresses the id, so a `Retry` form taken before the
    restart reaches the new process.
  - **A successor endpoint,** another `EndpointId`: a failed tessage is bound to the endpoint whose inbox admitted it, as an
    outbox row is bound to its receiver, and never moves. The retired endpoint's are for administration of stopped endpoints.
  - **A handler removed or changed across a restart:** the retried tessage is handled by what the handler map lists now. With no
    handler, it fails each handling attempt until it is marked failed again.

### An administration tevent

- **It changes no row and delays nothing.** It never enters an outbox or an inbox, and travels on the administration
  transport, so no pair's stream, sequence number or admission is touched.
- **After the record:** `ITessageHandlingAttemptFailed` is published once the failed handling attempt is recorded, and `ITessageMarkedFailed` once
  the mark has committed and the queue has released the tessage, so a retry it prompts never falls within the mark-failure window.
- **Lost at a crash, reported again at the next start** in the endpoint's own process, for a tessage marked failed. If the bus drops
  the tevent, it reports the drop through `IAdministrationTeventsDropped`.
- **A retry racing an observer** is the observer's domain question: a flow notified that its step failed may end the operation
  while an administrator retries the step. The flow decides what a step succeeding after its operation ended means.

### The later acts, in outline

- **Archiving** moves a row to the archive table-set in one transaction of the same database, with the decision and who
  made it. It is never handled or delivered after that: at most once, by a recorded decision.
- **An archived or stranded outbox row must leave its pair's stream for good:** the declared predecessor computation
  (`GetDeliveryStreamPredecessorSequenceNumberAsync`) excludes it, as it excludes stranded rows today, or the rows behind it
  wait for ever.
- **Sending a stranded tessage again** can't reuse its sequence number: the receiver's high-water mark has passed it, and
  admission would take it for a duplicate. It goes at the end of its pair's stream with a new number, out of order. A
  stranded row was never received, so the receiver admits it once.
- **Removing a known peer** is rejected while any row is bound to it, undelivered or stranded. With that rejection, rows owed to a
  removed peer can't exist, which is what makes the first-contact assertion in `Outbox.PeerLifecycleObserver` a true
  invariant, as peer administration says.
- **For a stopped endpoint,** the process lock makes the act and the endpoint exclusive: the act sees the table-set exactly as the
  endpoint's last process left it, and the next process sees exactly what the act left.

## The hub's flow with increment 1

```csharp
class HubOperations : ExactlyOnceEndpointDeclaration<HubOperations>, IEndpointIdentity
{
   protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
      //Notified when the step is marked failed, and again at each later start while it stays failed: safe to repeat.
      .ForTevent(async (ITessageMarkedFailed<IWorktreeRemovalStep> failed, IScopeResolver scope) =>
          await scope.Resolve<IIndependentTommandSender>().SendAsync(new EndTheRemovalAsFailed(failed.Tessage.RemovalId, failed.LastFailure)))
      .ForTevent((ITessageHandlingAttemptFailed tryFailed, IScopeResolver scope) =>
          scope.Resolve<ILogOfTheHub>().Warning($"Try {tryFailed.FailedHandlingAttempts} of {tryFailed.TessageTypeName} failed: {tryFailed.Failure}"));
}
```

- **The hub drops its stand-in,** and its steps retain the retry policy's retries.
- **`EndTheRemovalAsFailed` does nothing for a removal that has ended,** since it is sent again at each start while the step
  stays failed.
- **Every failed handling attempt reaches the hub's log** through Tessaging, not through Compze's global logger.
- **Retrying a step from the hub's own tooling** is a navigation on `ITessagingAdministration.Navigator`, as in section 2, until a UI exists.

## Beside the administration bus, not in it

- **Metrics and traces** belong to the BCL's `System.Diagnostics.Metrics` and `ActivitySource`, which every monitoring tool
  reads: Compze adds nothing that improves on them. Their place is the pipeline above the transport seam, an effort of its
  own.
- **Readiness** stays `IEndpoint.AwaitReadinessAsync`: the application's own wait at its start, for what it can reach.
- **The testing host's tessages-in-flight tracker** stays the tests' way to wait for no tessages in flight. It sees what is in flight between
  endpoints on a shared heap, which no endpoint's counts can.
- **The application's discovery** stays on the application's transport, as today. The administration bus discovers through
  its own registry and responds to the same query on its own transport.

## Prior art

- **NServiceBus's ServiceControl** ([contracts](https://docs.particular.net/servicecontrol/contracts)) is an endpoint of its
  own that takes in failed messages and publishes `MessageFailed` for alerting. It retries by returning a message to the
  endpoint's queue. Tessaging can't: the endpoint owns its inbox rows, so the retry is the endpoint's own act, through its
  administration API.
- **Orleans's `IManagementGrain`**
  ([API](https://learn.microsoft.com/dotnet/api/orleans.runtime.imanagementgrain)) is "an interface for system management
  functions of silos, exposed as a grain for receiving remote requests or commands": the administration API is a
  participant of the system it administers, as Magnus remembers for Tessaging. It shares the cluster's messaging, which the
  administration bus doesn't.
- **Akka Management** ([health checks](https://doc.akka.io/docs/akka-management/1.1.1/healthchecks.html)) is served by every
  node, with readiness and liveness checks, on an HTTP server of its own, usually on another network interface: the
  nearest to the administration transport.

## What changes in the current-state documents

- **[Tessaging](../tessaging.md), "Known peers and administration":** the administration surfaces become the administration
  bus, pointing here. "Lifecycle and topology" gains the administration transport, first up and last down.
- **[The tevent delivery model](../tevent-delivery-model.md):** a pointer to administration tevents, which are outside its
  ladder: observed through the administration bus's own API, delivered to observers connected now.
- **[Storage](../storage.md)** and the todo at `IEndpointCatalogSqlLayer`: the storage drop is increment 7's.
- **[Peers](../peers.md), "Removing known peers: future design, deliberately unimplemented":** increment 6's.
- **The failed-tessage todo and peer administration** are absorbed into this design once it is agreed, at the merge of the
  tessaging-deferred-handling branch, whose helper still works on the first.
- **The public `_docs`:** a page on administration, with increment 1. Done: `_docs/administration.md`. The pointers from
  Tessaging and the tevent delivery model, and the failed-tessage todo's, are in place; the rest come with their increments.

## Increments

Each builds with no warnings, passes the full suite on MsSql, PgSql and MySql, and is releasable
alone. Specified through the public API only.

1. **This endpoint's failed tessages, in its own process:** `ITessagingAdministration.Navigator`, navigating
   `EndpointAdministration.FailedTessages`, `FailedTessagesPage` and `FailedTessage` with its `Retry` tommand, navigated with
   `IAdministrationNavigator`; `ITessageHandlingAttemptFailed` and `ITessageMarkedFailed`, typed and untyped, published through a
   bounded queue and the administration dispatcher, and observed in the endpoint's own process through
   `ObserveAdministrationTevents`, with the republication at each start; the mark's time on the inbox row. No transport. For
   the hub. Built.
2. **Addressing one endpoint, on both buses:** `IRemotableTypermediaNavigator.At(EndpointId)`, which the administration bus
   needs for every navigation, and the application's bus for several endpoints serving one role.
3. **The administration bus:** the administration transport, its registry and advertisement, the administration API on
   it, `DiscoveredEndpoints`, and authorization's default. For a UI or a tool, such as the hub's.
   - **Required: pin the administration API's wire contract** (Magnus, on topic 5 of this helper, 2026-11-28: "Please
     ensure somehow that we do not forget this."). Once a tuery or tommand travels the bus, a tommand taken from one
     version of an endpoint, such as a resource's `Retry`, must deserialize in the version it is posted to, as during a
     rolling restart. The classes behind `IAdministrationTuery` and `IAdministrationTommand` are internal, so how they
     serialize is a contract no public type shows. A specification round-trips each of them through the administration
     bus's serializer, and fails when one's serialized form changes, so that a change to it is made on purpose, compatibly.
     A `todo:` in `Administration/_private/_AdministrationTessages..Interfaces.cs` says the same at the code.
4. **Administration tevents across the bus,** delivered to the observers connected now, with
   `IAdministrationTeventsDropped`.
5. **Work counts and the suite's quiescence,** each count tagged durable or volatile, as the evaluation sketched.
6. **The archive table-set, resolving per kind, and removing a known peer.**
7. **Administration of stopped endpoints,** and the storage drop.
8. **Authorization by act,** when a transport authenticates its callers.

Increment 1 is being built, on Magnus's word on topic 3, 2026-11-28. The others are built when a consumer needs them.

### Building increment 1, step by step

Each step is a commit of its own that builds with no warnings and passes the suite on Sqlite and SqliteMemory; the
suites on MsSql, PgSql and MySql run against threadripper's servers, which compze-agent-rep is asked about first.
`IAdministeredEndpoint` and `DiscoveredEndpoints` wait for increment 3: nothing in increment 1 would use them.

1. **The inbox's administration storage, internal.** On `ITessagingSqlLayer.IInboxSqlLayer` (`_internal/SqlLayer/_ITessagingSqlLayer.cs`)
   and its four implementations (`Compze.Tessaging.{Sqlite,MicrosoftSql,PostgreSql,MySql}/_private/*InboxSqlLayer.cs`,
   schemas in `*InboxSqlLayer.Schema.cs`, column names in `InboxTessageDatabaseSchemaStrings`): a `MarkedFailedUtc`
   column that `MarkAsFailedAsync` sets; a page of the rows marked failed after a `GeneratedId`, in `GeneratedId` order
   for keyset paging, with their sender, type, body, count, failing duration, mark time and last exception; a conditional
   update from `Failed` to `UnHandled` with the failing duration back to zero, true only for the update that changed the row.
   Through `Inbox.ITessageStorage` and `InboxTessageStorage`. A changelog line in each SQL layer package, as for
   `FailingTimeMilliseconds`.
2. **The administration API on `ITessagingAdministration.Navigator`.** Built, as follows, and reshaped on topic 6 to a navigator of its own.
   Public, in `Compze.Tessaging.Administration`: `ITessagingAdministration`, `IAdministrationNavigator`,
   `IAdministrationTuery<TResult>`, `IAdministrationTommand`, `EndpointAdministration` (a static class of entry tueries),
   `FailedTessagesPage`, `FailedTessage`, `HandlingFailure`. Internal, in `Compze.Tessaging.Administration._private`:
   - **The tessages carry what they request from the endpoint:** the public `IAdministrationTuery<TResult>` and
     `IAdministrationTommand` each have an internal member, `ExecuteAsync` on both, which runs them against
     `EndpointUnderAdministration`, the endpoint as the administration API sees it in its own process. Only Compze can
     implement them. No handler registry: increment 3's administration endpoint calls the same members on the tessages it
     receives.
   - **The tuery of a page,** `FailedTessagesPageLink`, carries the cursor; a page holds at most 100.
   - **The retry tommand,** `RetryFailedTessage`, carries the administered endpoint's id beside the tessage's, and is rejected
     by any other endpoint: endpoints that receive one tevent hold it under one tessage id.
   - **`_private.LocalAdministrationNavigator`** executes administration tessages in process and rejects navigation within
     a transaction; the application's `_private.RemotableTypermediaNavigator` rejects an administration tessage, should a cast get one
     to it.
   - **The inbox's acts,** `IInboxAdministration`, which `IInbox` extends; a best-effort endpoint registers
     `NoInboxAdministration`, which lists nothing. A retry takes its turn among the changes of failed marks, as the walk
     through a retry below says, and notifies the tessages-in-flight tracker that the tessage is in flight again.
3. **Administration tevents, in the endpoint's own process.** Built, as follows. Public, in
   `Compze.Tessaging.Administration`: `IAdministrationTevent`, `ITessageHandlingAttemptFailed` and `ITessageMarkedFailed`, each with
   its typed form, and `IAdministrationTeventsDropped`, in one file (`_AdministrationTevents..Interfaces.cs`);
   `IAdministrationTeventObservationRegistrar`; and `ObserveAdministrationTevents` on `EndpointDeclaration`, wired in
   `ConfigureSharedAspects` beside `ObserveTevents`, and on `EndpointBuilder`. Internal, in
   `Compze.Tessaging.Administration._private.Tevents`:
   - **`AdministrationTeventDispatcher`,** one for each endpoint, both tiers: a `DroppingDispatchQueue` of what tevents are
     made from, whose pump makes each and passes it to an `ObserverQueue` for each observer of it, each another
     `DroppingDispatchQueue`, of capacity 1000 as well. Each call in a fresh isolated scope; what an observer throws goes to
     `IBackgroundExceptionReporter`. The endpoint's stop drains it after the inbox, before the application's tevent
     observation, since an observer of administration tevents may publish application tevents; what is published after,
     by a handling attempt that outlived the inbox's drain, is dropped.
   - **What is published is what the tevent is made from:** a `FailingTessage`, a snapshot of the tessage's id, sender,
     type, deserialized instance and failures so far, and the exception. The pump makes the tevent: the exception into a
     `HandlingFailure` (`HandlingFailure.FromException`, which the inbox's storage records a failed handling attempt with too), and the typed form
     closed over the runtime type of the tessage, or, for a tevent, of the tevent its `IPublisherTevent` wraps. Typed
     only when a handling attempt deserialized the tessage (`TransportTessage.Incoming.DeserializedApplicationTessage`); untyped otherwise.
   - **Published from `HandlerExecutionTask`** (`Inbox.HandlerExecutionEngine.Coordinator.HandlerExecutionTask.cs`):
     `ITessageHandlingAttemptFailed` once `TryRecordFailedHandlingAttemptAsync` has recorded the failed handling attempt, `ITessageMarkedFailed` after
     `_coordinator.Failed`, inside the mark's turn.
   - **The failed handling attempt count spans processes and retries,** as `FailedTessage.FailedHandlingAttempts` does: `ITessagingSqlLayer.UnhandledTessage`
     gained `SenderEndpointId` and `FailedHandlingAttempts`, read by the recovery scan and by `TryMarkForRetryAsync`, and
     `Inbox.HandlingFailureHistory`, a value object of the count and the failing duration, replaced the failing duration
     `HandlerExecutionTask` was passed. Its sender comes from the delivery stream position for a tessage received, from the
     row for one recovered or retried, and is the endpoint itself for what it sends itself.
   - **The storage records and returns the mark's timestamp:** `ITessageStorage.MarkAsFailedAsync` truncates it to
     whole microseconds, the finest time every SQL layer holds, records it and returns it, so `ITessageMarkedFailed` reports
     the time the row holds. First planned as taken by `HandlerExecutionTask` and passed to the storage; the storage owns
     the record, and with it the precision.
   - **The tessages-in-flight tracker doesn't count administration tevents:** nothing waits for the administering side,
     so a specification waits for its observer itself.
   - **Not specified: a drop.** Filling a queue of 1000 through the public API takes over 500 failing tessages, too slow
     for the suite. `DroppingDispatchQueue` enforces its rule in one place, under one lock.
4. **Republishing at each start.** Built, as `Inbox.FailureNotificationRepublisher`: after the inbox's recovery
   scan (`Inbox.RequeueUnhandledTessagesAsync`), on a task of its own, the rows marked failed are paged through, 100 at a time, and
   `ITessageMarkedFailed` published again for each, as the record holds it, with
   `AdministrationTeventDispatcher.RepublishTessageMarkedFailedAsync`, which waits for room in the publishing queue
   (`DroppingDispatchQueue.EnqueueWhenCapacityAvailableAsync`) rather than drop. An observer's own queue still drops when full, and
   reports the drop. The typed form needs the tessage deserialized from its row; a body that can't be deserialized, often why its handling attempts
   failed, is republished untyped, logged, and the walk goes on. Nothing is read when nothing observes. The endpoint's stop
   ends the republishing and waits for its end (`Inbox.DrainAndStopHandlingAsync`) before the dispatch drains.
5. **The documents.** A public page on administration in `src/Compze.Tessaging/_docs`, with its table of contents entry;
   Compze.Tessaging's changelog; the current-state documents listed above; the failed-tessage todo pointed here.

Specifications, through the public API only, on the pattern of
`test/Compze.Tessaging.Specifications/ExactlyOnce/ExactlyOnceSenderAndReceiverSpecification.cs`: a tommand marked
failed is listed with what it failed with; retried, it is handled once, however often the retry is posted, also while
the retry's handling attempt runs; a best-effort endpoint lists none; navigating inside a transaction fails; an observer receives notification of each failed handling attempt and the mark, typed and untyped; the mark is reported again after a
restart; an observer that throws is reported and continues to receive notifications.

## Decisions for Magnus

1. **Where an endpoint's administration is served.** Settled: by every endpoint itself (Magnus, 2026-11-28), on an
   administration bus that shares no resources, transports or ports with the application's (his comments on the same
   topic, the same day).
2. **The public contract.** Settled: a typermedia API on the administration bus, with the types a consumer holds public
   and the great majority internal, navigated through `navigator.At(endpointId)`, which both buses need (Magnus, on topic
   3, 2026-11-28). The interface facade first recommended here would have rebuilt by hand what typermedia exists to give.
3. **Authorization's default.** Settled as a start: the named pipes, unless the endpoint declares another; across the
   network, authenticated, for real applications (Magnus, on topic 1, 2026-11-28).

## Calls made on judgment, for Magnus to overrule

- **The administration tevents' root derives from no application tevent type,** so the compiler, not a check at
  composition, excludes them from the application's publishers and `ObserveTevents`.
- **Publishing through a bounded queue that never waits,** dropping when full; an observer's or a subscriber's own bounded
  queue behind the dispatcher.
- **A drop is reported to every observer of `IAdministrationTeventsDropped`,** not only to the one that missed it.
- **A drop is reported,** by sequence numbers, beyond "dropped on the ground": it costs a counter for each subscriber, and lets
  an observer know when to read the record again.
- **Typed by the tessage that failed,** through covariant generic tevents, as Compze's wrapped tevents are.
- **A tessage marked failed is reported again at each start;** a failed handling attempt is reported at most once.
- **The administration bus's known peers are tracked only for the process's lifetime,** and its registry is derived from the application's.
- **The administration transport is first up and last down.**
- **A retry is idempotent,** handled as its handling order says, its failing duration from zero; it does nothing while the
  ready queue holds the tessage, which is then not marked failed, and is rejected before the recovery scan and after the stop.
- **Failed tessages come in pages, with no order promised,** since an inbox may hold any number.
- **Metrics and traces are left to the BCL.**
- **"Administration bus"** for the concept, Magnus's "admin bus" in the word Tessaging's documents use.

## Not in this design

- **Transferring a retired endpoint's failed tessage to its successor's inbox.** Possible within one domain database, outside any
  delivery stream, once a consumer needs it.
- **Pausing sends** ahead of an update: an application's act first, as the evaluation says.
- **Failover,** two processes for one endpoint: [Tessaging](../tessaging.md) leaves it to an effort of its own.
- **A UI.** Magnus expects a Blazor app, run in an endpoint, or an Avalonia app: either sits on `ITessagingAdministration`.
