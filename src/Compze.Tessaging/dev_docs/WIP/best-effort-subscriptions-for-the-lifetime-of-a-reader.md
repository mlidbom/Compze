# Best-effort subscriptions for the lifetime of a reader

The design for Magnus's review, on the topic
[Best-effort subscriptions for the lifetime of a reader](cloyt:topic?id=fe03470963b9445fa46f1cf0dac4b1ce). Nothing is
built yet but the public types, whose new members throw `NotImplementedException`.

**A reader is a dynamic observation. While it observes, its endpoint subscribes to what it observes, and its publishers
deliver that, and build it, only meanwhile.** A publisher asks `ITeventTakers.AnyFor<TTevent>()` before building a
tevent. Best-effort tevents only: an exactly-once subscription stays fixed for the endpoint's life.

## What is asked

Cloyt's wish, [Compze best-effort subscriptions for the lifetime of a reader](cloyt:topic?id=2fe8f9c378e04876829a27305d887ab3):

1. **Subscriptions a subscriber opens and closes at runtime, one per reader.** An endpoint advertises a fixed set of
   subscriptions today. Cloyt's UI keeps one endpoint open for all its views, so it subscribes to everything, always.
2. **A publisher can ask whether anyone takes a tevent type now.** A publisher that builds what it publishes by
   observing and comparing state could stop that work once its last reader closes. Nothing outside Compze can know it.

Cloyt's workaround is a file per open reader, deleted on close: `FollowersOfAUiStream`, in Cloyt's repository.

## The public API

| Member | Where |
|---|---|
| `EndpointBuilder.SubscribeWhileDynamicObserversObserve<TTevent>()` | [EndpointBuilder.cs](../../Endpoints/EndpointBuilder.cs) |
| `IDynamicTeventObservers.ObserveTevents(observe, notifications)`, an overload | [IDynamicTeventObservers.cs](../../TessageBus/IDynamicTeventObservers.cs) |
| `ITeventTakers.AnyFor<TTevent>()`, a new interface | [ITeventTakers.cs](../../../Compze.Tessaging.Abstractions/TessageBus/ITeventTakers.cs) |
| `IBestEffortSubscriptionNotifications`, its documentation only | [IBestEffortSubscriptionNotifications.cs](../../TessageBus/IBestEffortSubscriptionNotifications.cs) |

```csharp
// EndpointBuilder: the endpoint subscribes to TTevent only while a dynamic observer of it observes.
public EndpointBuilder SubscribeWhileDynamicObserversObserve<TTevent>() where TTevent : IRemotableTevent;

// IDynamicTeventObservers: observers, and what to run when delivery from a publisher to them starts or resumes.
IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe,
                                         Action<IBestEffortSubscriptionNotifications> notifications);

// Compze.Tessaging.Abstractions, beside the publishers: would a tevent published now reach anyone?
public interface ITeventTakers
{
   bool AnyFor<TTevent>() where TTevent : class, ITevent;
}
```

How a reader uses it, with Cloyt's types for illustration:

```csharp
// Where the UI's endpoint is composed
endpoint.SubscribeWhileDynamicObserversObserve<ITurnAChatFollowsTevent>();

// As a chat opens a turn
var reading = observers.ObserveTevents(
   observe => observe.ForTevent<ITurnAChatFollowsTevent>((tevent, _) => turn.Apply(tevent)),
   notifications => notifications.OnDeliveryStartedOrResumedFrom(TheHubsEndpoint.Id, (_, stopping) => turn.ReadWholeAsync(stopping)));

// As it closes
await reading.EndAsync();
```

How a publisher uses it:

```csharp
if(takers.AnyFor<HProcessesChanged>()) publisher.Publish(new HProcessesChanged(Compare(before, now)));
```

## The calls I made

1. **A reader is a dynamic observation, with no new concept of a subscription.** Dynamic observers already are
   "observers that come and go while the application runs, such as one for a view". Only their endpoint's subscription
   was fixed: `SubscribeForDynamicObservers<TTevent>()` subscribes from the endpoint's start. A second declaration
   subscribes while they observe.
2. **Declared where the endpoint is composed, for best-effort types only.** The build then validates the type's
   mapping, as for every subscription. A dynamic observer of a type subscribed neither way is refused, as today, so
   nothing observes only its own process's tevents unawares. An exactly-once type explodes at the declaration.
3. **Delivery notifications for each observation,** through an overload that takes the same
   `IBestEffortSubscriptionNotifications` the endpoint registers through. One reader's subscription starting at a
   publisher calls that reader's handler, and no other: the endpoint's handlers would have every open view read again,
   such as Cloyt's topic lists, 8.3 MB, each time a chat opens.
4. **The publisher learns of a change by asking the subscriber,** with a request the subscriber holds until its
   subscriptions change. Only the publisher is sure of a route: it delivers to the subscriber. Cloyt's UI announces its
   address and discovers no one, so it couldn't tell the hub.
5. **A subscription made while observers observe belongs to the subscriber's connection.** The publisher never
   remembers it, and keeps nothing for it while the subscriber is away. It ends with the subscriber's process.
6. **A taker can be in the publishing endpoint itself:** a handler, a composed observer, or a dynamic observer while
   it observes. Whether a reader runs in the publisher's process or another is a matter of deployment, which a publisher's
   code shouldn't depend on. A peers-only answer would stop a publisher whose one reader runs beside it.

## How it works

### The subscriber's live subscriptions

An endpoint's **live subscriptions** are what the publishers must learn while it runs:

- **the types:** each type declared with `SubscribeWhileDynamicObserversObserve` that an observer of a current dynamic
  observation is compatible with, as `SubscribeForDynamicObservers` matches them;
- **the publishers of interest:** those that a current observation registered notifications for;
- **a version,** a number that grows with each change of either, for the endpoint instance's life.

The endpoint's advertisement, `EndpointInformation`, gains an optional `LiveSubscriptions` object with the three. An
endpoint that declares no `SubscribeWhileDynamicObserversObserve` advertises none. The peer registry records only
`HandledTessageTypes`, as today, so no publisher remembers a live subscription, durably or in memory.

Creating or ending an observation changes the live subscriptions only when it changes the types or the publishers of
interest: the first observation of a type, the last one's end. Every other opening or closing is local.

### The publisher's watch

Each `BestEffortAttachment`, the state a publisher keeps for an installed connection, of a subscriber that advertises
`LiveSubscriptions`, runs a **watch**: it sends `LiveSubscriptionsChangedAfter(subscriberInstance, version)` through
the discovery exchange, kind 6, which the notices already use.

- **The subscriber answers** with its live subscriptions once their version differs from the one asked, or after 30
  seconds with no change, or at once with "another instance" when it isn't the instance asked about. The last makes
  the publisher's next reconciliation pass fetch the advertisement again, as a mismatched `SubscriberConfirmationRequest`
  does.
- **It holds the request without a thread,** on a Compze.Threading awaitable, and answers every held request in its
  stop's phase that stops the subscription notification handlers, before the stop waits for admitted remote executions.
  The discovery exchange's handlers are synchronous today and get an asynchronous form.
- **The publisher installs the answer and asks again.** A failed exchange is retried with the backoff of
  `SubscriptionNotificationRetry`. The attachment's retirement cancels the watch.
- **On named pipes and TCP,** a held request takes one of the publisher's 64 execution slots at the subscriber, and not
  its best-effort slot, so it never holds up the publisher's best-effort tevents to it.

A fetched advertisement installs the live subscriptions it carries. A newer version wins, and the watch starts from it.

### What the publisher installs

The attachment keeps the live subscriptions beside the remembered ones:

- **Types added** take a new **activation number** from `BestEffortAttachments`, the number a committing publication
  compares with the one it read before choosing its recipients. The attachment records each activation with the version
  installed before it.
- **Publishers of interest** make the attachment interested, and it sends notices from then on, as one interested from
  its start does.
- **When types were added and the subscriber is interested,** the attachment sends a notice that the subscription grew.

### Fan-out

`BestEffortTeventDeliveryLeg.PublishBestEffort` adds, to the remembered subscribers and the required peers not yet met,
the attachments whose live subscriptions match the tevent's wrapper. A reservation for a live subscription alone is
taken only while the peer's draining stream is attached, and declined if it has detached by the time the unit of work
prepares to commit, as for a peer declared not-queued-for. Otherwise the peer's queue keeps its policy: a failed send
pauses an ordinary queue and empties a not-queued-for one. Still, no taker means no serialization.

A tevent that arrives after its subscriber's last observer of it ended is dropped there, as a tevent subscribed for
dynamic observers that none observes is today.

### Notices

`DeliveryStartedOrResumedNotice` gains two versions of the subscriber's live subscriptions:

- **installed:** the latest version the publisher has installed;
- **read again after:** none, or a version.

| The publisher's notice | Read again after |
|---|---|
| Delivery started, or resumed after a gap, or a new instance of the publisher | none: every registration reads again |
| The live subscriptions grew | the installed version: only registrations first covered now get their first call |
| A unit of work that chose its recipients before an activation committed after it | the version installed before that activation |

### The subscriber's registrations

Each registration for a publisher has a version: 0 for the endpoint's, and for an observation's, the version of the live
subscriptions once it was created. A notice from the publisher, let through by `DeliveringPublisherInstances` as today,
covers the registrations whose version is at most the installed one. Of those, it requests each that hasn't had its first
call from that publisher instance, and each whose version is above the one to read again after: all of them, when that
is none.

An observation created when its publisher has already confirmed a version that covers it is requested at once. This is
the case of a second chat opening while another follows turns already: nothing goes over the wire.

### Takers

`ITeventTakers.AnyFor<TTevent>()` takes the wrapper type a publication would have: the class itself when it is a wrapper
tevent, otherwise `PublisherTevent<TTevent>`, as `PublisherTevent.Wrapped` wraps. Then it is true when any of these
matches it:

- the roster's handlers, and the composed and dynamic observers (`TeventObservationDispatcher.AnyTeventObserversFor`);
- a required peer not yet met, for which everything is held;
- a remembered subscriber, unless it is not-queued-for and its stream is detached;
- an installed attachment's live subscriptions.

That is the same choice of recipients `PublishBestEffort` makes, so "no taker" is exactly "nothing would be serialized".

## Walk-through: what best-effort promises, with live subscriptions

**A reader opens, and its type is new to the endpoint.** Its observers observe at once what arrives. The live
subscriptions grow to version v, and the held watch request is answered. The publisher installs v and notifies. The
notice passes `DeliveringPublisherInstances`, and the observation's handler runs: it reads the publisher's state. Every
tevent the publisher commits after installing v reaches the observers, and what it committed before, the read sees.

**A reader opens, and its type is live and confirmed already.** Its handler is requested at once. A unit of work at the
publisher that chose its recipients before the type was activated, and commits after the read, gets the correction below.

**A reader opens while the type's confirmation is still coming.** It waits with the observation that is waiting already,
and both get their first call from the same notice.

**A unit of work straddles an activation.** It read the activation number before choosing its recipients, without the
reader, and commits after the reader read the state. At commit the number differs, an activation after it matches the
tevent, and the publisher sends a notice to read again after the version installed before that activation. Every
observation created since reads again. That is coarser than the types the tevent matches, and rare.

**The last reader of a type closes.** The live subscriptions shrink, and the publisher's next answer to
`AnyFor` no longer counts the subscriber. A tevent already on its way is dropped at the subscriber.

**Readers open and close faster than the round trip.** The watch answers with the version current when it answers, so
the publisher installs only that.

**A delivery fails.** As today: the attachment notifies once its queue has accounted for the loss, and every
registration for the publisher reads again, the observations' included. The live subscriptions stay installed: the
connection is the same.

**The publisher drops the connection, and meets the subscriber again.** The subscriber's address left the registry, or
the connection was replaced. The live subscriptions go with the retired attachment. The new attachment fetches the
advertisement, installs what it carries, watches from there, and its first notice has every registration read again.

**The subscriber restarts.** A new instance, so a new advertisement, with its own live subscriptions from version 0.
Nothing of the old instance's survives at the publisher.

**A registry reuses the subscriber's address.** The watch asks about the old instance, the subscriber answers "another
instance", and the publisher fetches the advertisement anew.

**The publisher restarts, or hands over to a new instance.** Each instance has its own attachment and its own watch, so
both know the subscriber's live subscriptions while both run. `DeliveringPublisherInstances` orders their tevents and
notices as today: an observation's first call for the new instance comes only once the subscriber has finished with the
old one, so what it reads is never overwritten by an older tevent.

**The subscriber hands over to a new instance.** The publisher keeps one connection per endpoint, the newer instance's,
and the older instance's live subscriptions go with its connection.

**A required peer.** What is held for it before first contact is filtered by its remembered subscriptions only: a live
subscription takes only what is published while it is installed.

**A peer the publisher doesn't queue for.** Unchanged: its live subscriptions decline whenever its remembered ones would.

**Exactly-once is untouched.** A live subscription can't be to an exactly-once type. The outbox chooses its receivers by
the remembered peers, which never hold a live subscription. The watch and the notices use none of its machinery.

**Peers of an older version.** A subscriber that advertises no `LiveSubscriptions` is never watched. A publisher that
doesn't watch never delivers what a newer subscriber subscribes to while observing, and never calls an observation's
handler, as a publisher that never meets the subscriber doesn't. The wire version stays: the rule for an optional
capability in [When to change the wire version](multiplexed-named-pipe-transport.md#when-to-change-the-wire-version).

## Costs

- **While nothing changes:** one held request per publisher and subscriber whose subscriber declares a live subscription,
  asked again every 30 seconds.
- **Each change of the live subscriptions:** the watch's answer and the next request, and one notice to each publisher of
  interest.
- **Each reader opening on a type that is live already:** nothing over the wire.
- **Each publication:** the live subscriptions of the attachments matched against the wrapper type, beside the
  remembered subscribers. `AnyFor` does the same matching, and nothing more.

## What it leaves out

- **Which reader reads.** Compze's subscriptions are by type. A publisher learns that an endpoint takes a type, not which
  of its readers do. Cloyt's streams addressed to one reader, a chat's hsession or turn, a pipeline page, still need the
  hub to learn when that reader closes. The type's answer covers the rest: no chat follows any hsession, and the UI's
  process ended.
- **A signal when the first taker appears.** A reader reads the publisher's state once its subscription is installed,
  which tells a publisher that serves that read. Any other publisher asks `AnyFor` when it would publish.
- **Exactly-once subscriptions,** which stay fixed.

## Specifications

Black-box, through the public API, with `[PCT]` on every transport:

- A reader opens: its handler runs once the publisher delivers its type, and it observes every tevent committed after its
  read. `AnyFor` is true at the publisher from the install, and false once the reader has ended.
- A second reader of the same type: its handler runs with no exchange, and the first reader's handler doesn't run again.
- A unit of work that published before the install and commits after the reader's read: the reader reads again.
- One-way discovery, as Cloyt's: the subscriber announces only, and the publisher learns all the same.
- A lost delivery, a publisher restart, a subscriber restart, a registry that reuses an address, and a handover of either:
  each as in the walk-through.
- A peer that advertises no live subscriptions, and one declared not-queued-for.
- `AnyFor` counts the publishing endpoint's own handlers and observers, and a required peer not yet met.
- The declaration refuses an exactly-once type, and a plain container refuses the overload.

## Increments

1. `ITeventTakers`, answering for this endpoint's handlers and observers and today's remembered and required peers.
2. Live subscriptions: the declaration, the advertisement, the watch, the install, the fan-out, and `AnyFor` counting them.
3. Notifications for each observation: the notices' two versions, and the subscriber's registrations.
4. The published documentation, `delivery-guarantees.md` and `observing-tevents.md`, the changelog, and the release.
