# When two instances of an endpoint discover each other

Built 2026-12-06, from the topic `93c3e8cc52a64e79b694789e748f93df`, where Magnus gave the go for "the newer copy of an
endpoint wins an overlapping handover". compze-owner-rep chose the re-announcement below, which makes it hold when two
starts race.

| Concept | In the code |
|---|---|
| An endpoint instance, and which of two is newer | [EndpointInstance](../Endpoints/_private/EndpointInstance.cs) |
| What an endpoint does on discovering another instance of itself | `TessagingRouter.HandleInstanceConflict` in [TessagingRouter](../_private/Routing/TessagingRouter.cs) |
| Announcing again, never after the retraction | [EndpointAddressAnnouncement](../Endpoints/Discovery/_private/EndpointAddressAnnouncement.cs) |
| What the older instance stops on | [EndpointInstanceSupersededException](../_private/Routing/EndpointInstanceSupersededException.cs) |
| The specifications | `test/Compze.Tests.Integration/Tessaging/EndpointLifecycle/TwoInstancesOfABestEffortEndpoint`, and the multi-process `When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs` |

**A best-effort endpoint has no process lock, so a new instance of it can start while the old one runs, as in a
handover to a new process. When the two discover each other, the older one stops, naming the newer one and its address, and the newer
one runs on.** The registry, and so every peer, ends up listing only the newer one.

## Discovering another instance

An instance discovers another when its router discovers an address the registry lists, and the endpoint there responds with
this endpoint's `EndpointId`. Another instance is never a peer: it is never connected to or recorded in the peer registry. Then:

- **The same instance:** the endpoint connected to itself, because the address it announced isn't the one its
  transport server listens at. That is a bug, asserted.
- **An exactly-once endpoint** asserts, as before this change: see below.
- **The other instance is newer:** this one stops, on `EndpointInstanceSupersededException`. During its start, the
  start fails with it; later, it is a fatal failure, which faults `IEndpoint.Stopped`.
- **The other instance is older:** this one announces its own address again, and goes on.

Which is newer is decided by `EndpointInstance.IsNewerThan`: the creation time at the start of each version-7 instance
id, and the rest of the ids within one millisecond. It is one total order, and both instances apply it to the same
two ids, so of two instances that discover each other, exactly one stops.

## Why the newer instance announces itself again

Both registries Compze ships list one address for an endpoint: an announcement replaces the address the endpoint was
announced at before (`InterprocessEndpointRegistry.AnnounceEndpointAddress`, `NamedRegistry.ReplaceParticipantAnnouncements`).
The router leaves its own address out of what it connects to, so the instance the registry lists can't see the other
one: only the instance the registry dropped discovers the other. Who that is depends on the order of the announcements, not
of the starts:

- **A handover:** the older instance runs, and the newer one starts and announces, replacing the older one's address.
  The older one discovers the newer one and stops. Before this change it stopped too, with a message that called it a
  misconfiguration.
- **Across machines,** a `NetworkEndpointRegistry` lists what the registry server last reported. The newer instance's
  first reconciliation runs right after it announced, before the server has replaced the older instance's address, so
  the newer instance discovers the older one too. Before this change it stopped, and then the older one did as well: both
  stopped. Now it goes on, and the older one stops once it discovers it.
- **Two starts that race, the older instance announcing last:** the registry lists the older one, and only the newer
  one can discover the other. Were it just to go on, both would run: the newer one unlisted, so no peer would send to it,
  and subscribers, which order a publisher's instances by the same comparison, would drop the older one's best-effort
  tevents for as long as both ran. Announcing again makes the registry list the newer one, and the older one then discovers
  it and stops.

A registry that lists every announced address needs no announcing again: both instances discover each other, and decide
alike. Announcing again costs it nothing.

**Announcing again never comes after the retraction.** The router announces again on a reconciliation pass, which can
run while the endpoint stops: the retraction is an early phase of the stop, and the reconciliation ends a few phases later.
`EndpointAddressAnnouncement` makes announcing again and retracting exclude each other, and announces again only while
the address is announced, so a stopping endpoint is never listed again.

## Never both stop, never both run on

When two instances discover each other, exactly one stops, by the one order. Three or more end with the newest: each older one discovers a
newer one. Discovery requires both conditions:

- **The newer one announces itself.** An instance that only discovers, as a publisher can, is never listed, so the older
  instance never discovers it. It discovers the older one, and announces nothing again, as it announces nothing. Both run.
  Subscribers then handle the two instances' best-effort tevents in order, taking the newer one's: the multi-process
  handover specification of 0.29.0-alpha runs two such publisher instances side by side.
- **The older one discovers.** An instance that only announces never discovers anyone, and runs on unlisted once the newer
  one announces.

## The clock assumption

The order is that of the creation times in the instance ids, by the clock of the machine each instance was created on.
It is the actual order of the starts unless:

- the two instances run on machines whose clocks differ by more than the time between the two starts, or
- one machine's clock was set back by more than that between them.

Then the instance that actually started last is the one that stops. It stops loudly: its failure names the other
instance, with both start times, each by its own machine's clock. Nothing is handled out of order: subscribers order a
publisher's instances by the same comparison (see
[best-effort delivery across a publisher's instances](WIP/best-effort-delivery-across-a-publishers-instances.md)), so the
instance that runs on is also the one whose tevents they take. A deployment that hits it starts its new instance again.

## Exactly-once endpoints are unchanged

An exactly-once endpoint runs in exactly one process at a time. Its process lock in the domain database rejects a second
instance in the listening phase, before the instance announces or discovers anything
(`EndpointAlreadyRunningInAnotherProcessException`; specified by
`Given_two_hosts_each_starting_an_endpoint_with_the_same_name_and_id`). Two of its instances discover each other only when they store their
state in different domain databases, a misconfiguration under which neither is the endpoint: whichever discovers the other
stops, as before this change. One that hands over between processes has the new instance wait for the old one to stop
and hand it over, so the two never run at once either:
[an exactly-once endpoint hands over between processes](DONE/an-exactly-once-endpoint-hands-over-between-processes.md).

## Two instances in one process

A retraction names the address it withdraws: `IEndpointAddressAnnouncer.RetractEndpointAddress` takes the stopping
instance's `EndpointAddress` with its `EndpointId`, and both registries remove only that entry. So an older instance
stopping in a process that also runs a newer instance of it leaves the newer one listed. Before, the retraction named
only the `EndpointId`, and the registries removed what the process announced for it, by then the newer instance's
address: the endpoint was then listed nowhere. Topic `064d0dcec8934e41b833697d8a688c76`, Magnus's go.

The specifications are `When_the_older_instance_stops_after_a_newer_instance_started_in_its_process`, for each registry,
and the registries' own: `and_then_retracts_the_first_address` in `Given_two_registry_instances_opened_on_the_same_name_and_directory`,
and `and_then_retracts_the_first_address_and_announces_another_endpoint` in
`Given_two_network_registries_opened_on_the_same_name_on_a_registry_server`.
