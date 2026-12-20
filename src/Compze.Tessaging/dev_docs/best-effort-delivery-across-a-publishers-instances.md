# Best-effort delivery across a publisher's instances

**A subscriber handles a publisher's best-effort tevents in the order they were published, also
across the publisher's instances.** When a publisher restarts or hands over to a new instance, the subscriber finishes
with the old instance first: it handles the one tevent the old instance may still have in flight, or sees its
connection close, or gives up waiting after ten seconds. Only then does it run its start-notice handlers for the new
instance and handle the new instance's tevents. What the old instance delivers after that is dropped, as best-effort
allows.

Built 2026-12-06. In the code: `DeliveringPublisherInstances`, each publisher's delivering instance and the handover;
`EndpointInstance.IsNewerThan`, which of two instances is newer; `IClientInstancePresence`, implemented by `ServerPeer`,
when a client instance's connections are gone; and `TransportRequest.Publisher`, the publisher instance a best-effort tevent
carries on the wire. Specified in `test/Compze.Tessaging.Specifications/BestEffort/Handover`, and by the multi-process
`When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process`.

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
[when two instances of an endpoint discover each other](when-two-instances-of-an-endpoint-discover-each-other.md).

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
