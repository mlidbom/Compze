# Best-effort delivery across a publisher's instances

Designed and built 2026-12-06 on the branch tessaging-best-effort-handover, from the topic
`44e99068ea5e4882a2eaf473f626af2d`, where Magnus agreed to supersede plus drain. This walk-through was written before
the code, as the topic asked; compze-owner-rep approved its three departures from the topic: wire version 4, newer by
start time, and the hand-back rule. The sections below are as built.

| Concept | In the code |
|---|---|
| An endpoint instance and which of two is newer | [EndpointInstance](../../Endpoints/_private/EndpointInstance.cs) |
| The publisher instance on a best-effort tevent | `TransportRequest.Publisher`, framed by [ExchangeFraming](../../_private/Transport/FramedConnections/ExchangeFraming.cs) |
| When a client instance's connections are gone | [IClientInstancePresence](../../_private/Transport/IClientInstancePresence.cs), implemented by `ServerPeer` |
| Each publisher's delivering instance, and the handover | [DeliveringPublisherInstances](../../TessageBus/_private/BestEffortDelivery/DeliveringPublisherInstances.cs) |
| The specifications | `test/Compze.Tessaging.Specifications/BestEffort/Handover`, and the multi-process `When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process` |

**After this change, a subscriber handles a publisher's best-effort tevents in the order they were published, also
across the publisher's instances.** When a publisher restarts or hands over to a new instance, the subscriber finishes
with the old instance first: it handles the one tevent the old instance may still have in flight, or sees its
connection close, or gives up waiting after ten seconds. Only then does it run its start-notice handlers for the new
instance and handle the new instance's tevents. What the old instance delivers after that is dropped, as best-effort
allows.

## The flaw

A best-effort tevent's handlers run while its delivery request is handled, and the acknowledgement is written after
they finish. The publisher sends a subscriber its next tevent only after that acknowledgement. That preserves the order of tevents
from one publisher instance. Nothing orders two instances of the same publisher endpoint: each has its own
transport client, its own connection and its own queue, and the subscriber's server serves each connection on its
own. During a handover both can deliver at once, so an old tevent can be handled after the new instance's start
notice, and so after the subscriber re-read its state there, overwriting newer state with older.

[ServerPeer](../../_private/Transport/FramedConnections/ServerPeer.cs) serializes best-effort execution per client
instance, which is per publisher instance, never across instances.

## What the wire identifies for a subscriber today, and what it lacks

| Identity | Where | What the subscriber can determine |
|---|---|---|
| `ClientIntroduction.ClientInstanceId` | Once per connection | Which transport client opened the connection. There is one per endpoint instance, but nothing says which endpoint it belongs to. |
| `DeliveryStartedOrResumedNotice.Publisher` and `PublisherInstance` | The start notice's body | The publisher endpoint and its instance. Sent only to subscribers that registered a start-notice handler for that publisher, and asynchronously: it can arrive after the new instance's first tevents. |
| A best-effort tevent request | Kind 7 | The tessage id, type and body. Nothing of who published it: `IPublisherTevent` names a domain publisher, not an endpoint. |

So a subscriber can't determine which publisher endpoint a best-effort tevent came from, and so can't order two instances'
tevents by construction. Tying the connection's client instance to the notice covers only subscribers with a
start-notice handler, and only once the notice has arrived.

**The fix needs the publisher's identity on each best-effort tevent:** its endpoint id and its instance id, in the
request frame of kind 7, as an exactly-once request carries its sender in its `DeliveryStreamPosition`. That changes
the framing of an existing exchange, so the transport protocol goes to version 4: an endpoint on version 3 and one on
version 4 reject each other, loudly, as for every version change before.

The instance id is the one the notice already carries as `PublisherInstance`, and the advertisement as
`SubscriptionNotificationSupport.InstanceId`. It gets a home of its own, one per endpoint instance, so the transport
message poster can put it on the wire.

## What else the subscriber needs from the transport: when an instance's connection is gone

The usual handover has nothing in flight: the old instance stopped, or crashed, and its connection closed. The
subscriber must see that, or it would wait out the limit every time. The transport server already knows it:
`FramedConnectionServer` removes a client instance once its last connection has closed and nothing it sent is still
executing. Each request the server passes to a handler carries the presence of the client instance it came from, with
a task that completes at that moment. A loopback request has none, and neither best-effort tevents nor notices
ever travel the loopback.

## The design: each publisher's delivering instance

The subscriber tracks, for each publisher endpoint, its **delivering instance**: the one instance of that publisher whose
best-effort tevents and start notices it accepts. A **handover** is the delivering instance changing to a newer one.
During a handover, the instance being replaced is the **previous instance**, and the subscriber **finishes with it**
before the new one's work starts.

A publisher's entire state is protected by one lock, and every decision below is made under it.

**Which instance is newer.** An instance id is a version-7 GUID, whose first 48 bits are the time the instance
started, in milliseconds. A later start is newer; the same millisecond is decided by the rest of the id, so every
subscriber decides alike. The order of arrival at a subscriber decides nothing: an old instance that first contacts
this subscriber after the new one did is still old.

**A tevent or a start notice from instance X of publisher E:**

1. **X is the delivering instance.** A tevent waits until the subscriber has finished with any previous instance and
   no other tevent from E is being handled, then is handled. A notice waits for the same, without holding its
   exchange: it is acknowledged at once, and its handlers are requested when the waiting ends.
2. **X is newer than the delivering instance, or E has none.** X becomes the delivering instance. The one it replaces
   becomes the previous instance, unless a handover is already under way: then the previous instance stays, and the
   instance that never got to deliver is simply replaced. Then as 1.
3. **X is the previous instance.** One tevent of it is handled, the one it may have had in flight. That finishes with
   it. Anything later from it is dropped.
4. **X is older than the delivering instance.** Dropped: a tevent is acknowledged and not handled, a notice is
   acknowledged and ignored. Except when the delivering instance's connection is gone and nothing of it is being
   handled: then X becomes the delivering instance again, as in 2, and the subscriber requests its start-notice
   handlers itself, since X sends no new notice. This covers a new instance that crashed while the old one runs on.

**The subscriber has finished with the previous instance when** a tevent of it that was being handled, or arrived
during the handover, has been handled; or its connection is gone and nothing of it is being handled; or the limit
has passed and nothing of it is being handled. A handler that is running is always waited for: it can't be undone.

**The limit is ten seconds,** matching the time the TCP transport takes to notice a vanished machine
(`VanishedMachineDetection`). It applies only when the old instance stays connected and delivers nothing: it hangs, or
it runs beside the new one during the handover. The subscriber can't distinguish an old instance with nothing in flight from
one whose tevent is still on its way, so such a handover waits the whole limit.

**Each completed handover requests the start-notice handlers** of whoever registered for E, through the notice the new
instance sends, or, in case 4, by the subscriber itself.

**Stopping the subscriber** ends every wait: a waiting tevent is dropped, a waiting notice's handlers are not
requested. This happens in the stop phase that stops the start-notice handlers, before admitted remote executions are
drained, so a stop never waits out the limit.

## Walk-through: best-effort in order, by construction

The claim, for one subscriber and one publisher endpoint E:

- **No two of E's tevents are handled at once.** A tevent is handled only when it is the delivering instance's and
  nothing of E is being handled, or it is the previous instance's one allowed tevent. The previous instance's tevent
  and the delivering instance's never overlap: the delivering instance waits until the subscriber has finished with
  the previous one, which needs nothing of it being handled.
- **Within one instance, in publish order.** Unchanged: the publisher's queue, one tevent in flight, the
  acknowledgement after the handlers. A tevent lost between them is the loss best-effort already documents.
- **Across instances, never back.** Once a tevent of a newer instance, or its start-notice handlers, has been let
  through, the older instance is neither the delivering nor the previous instance, so every later tevent of it is
  dropped, by rule 4. That only changes if the newer instance's connection is gone and nothing of it is being
  handled, and then the switch back is a handover of its own, with start-notice handlers requested.
- **The start-notice handlers come after the old instance's last tevent.** A notice from the new instance is accepted
  only when the subscriber has finished with the previous instance. A re-read in its handler starts after the old
  instance's last handled tevent finished, and no old tevent is handled after it.
- **No timing decides the order.** Waiting is bounded by the limit, but the limit only decides how much of the old
  instance's stream is lost, never what is handled in which order.

What can still differ from the order things happened in, as before: within one instance, a tevent can arrive on
either side of a read that a start-notice handler makes, since the read and the tevents travel separately. The
re-read itself never comes before an older instance's tevent.

**The one assumption:** clocks. Two instances of one endpoint started on two machines whose clocks differ by more
than the time between the two starts are ordered wrong. The subscriber then drops the newer one while the older one
is still connected, and takes the newer one back, with its start-notice handlers, when the older one's connection
closes. Nothing older than what was re-read is handled: the order holds; only more is lost. When the two instances also
discover each other through a registry, the one this order makes older stops: see
[when two instances of an endpoint discover each other](../when-two-instances-of-an-endpoint-discover-each-other.md).

## Walk-through: exactly-once is untouched

- **Its requests don't pass through the delivering instance.** Exactly-once tevents and tommands, kinds 1 and 2, retain
  their framing, their `DeliveryStreamPosition`, and their admission in stream order by the inbox.
- **The transport server changes by one signal.** A client instance's presence completes a task when it ends. Its
  window, its reader slot and its best-effort execution slot are as before. The presence is created and completed
  where the server already counts its connections.
- **A held tevent holds nothing exactly-once uses.** It holds one of the new publisher instance's 64 execution slots
  at the subscriber, at most ten seconds and the length of one handler of the old instance. Exactly-once delivery is
  one in flight per pair, and needs one slot.
- **A notice holds nothing.** It is acknowledged at once; only its handlers' request waits. There is no cross-tier
  ordering contract, as before.

## Costs

- **Steady state:** one lock and one comparison of two ids per best-effort tevent received, and two more ids on the
  wire per best-effort tevent.
- **A handover:** nothing when the old instance's connection is already gone or its last tevent is being handled.
  Up to ten seconds when the old instance stays connected and idle.
- **Memory:** two instance records per publisher endpoint.

## Specifications

All black-box, through the public API, with `[PCT]`:

- **Multi-process, a handover with a slow handler.** The old publisher instance runs in one endpoint host process and
  the new one in another, under the same endpoint id; the subscriber in the specification process. A tevent of the
  old instance is held in its handler while the new instance starts and publishes. The subscriber handles the old
  tevent, then runs its start-notice handler, then handles the new instance's tevent. A tevent the old instance
  publishes after that is never handled.
- **The limit.** The old instance's tevent is held in a relay in front of the subscriber, so its connection neither
  delivers nor closes. The new instance's start notice and tevents are handled once the limit has passed, and the old
  tevent, released afterwards, is never handled.
- **A clean handover costs no wait.** The old instance stops before the new one starts: the new instance's start
  notice is handled well within the limit.
- **An older instance's late first contact is dropped,** and **a crashed new instance hands back to the old one, with a
  start notice.**
