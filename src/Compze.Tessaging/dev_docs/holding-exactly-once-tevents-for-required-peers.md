# Holding exactly-once tevents for required peers

How the outbox stores exactly-once tevents for the peers that `EndpointBuilder.RequirePeers` names, before it knows which of
the tevents they subscribe to. It builds on [how the outbox numbers each pair's
tessages](how-the-outbox-numbers-each-pairs-tessages.md) and on [peers](peers.md). Magnus decided what it does on the topic
[Compze: let an endpoint await its first contact with a known subscriber](cloyt:topic?id=14bf02fe353b434b9f06ed02a787f211),
on 2026-12-24.

## In short

- **Publishing** stores each exactly-once tevent for every required peer that the endpoint hasn't discovered since it started,
  whether or not the peer is known to subscribe to it. A tevent stored without knowing that is *held*.
- **A held tevent is an ordinary row of the outbox, numbered at once like any other.** A row in a table of its own marks it as held.
- **When the peer's advertisement arrives,** the outbox resolves what is held for it, before it sends the peer anything: what the
  peer subscribes to loses its mark, and the rest is deleted.
- **A held tevent is deleted only when the peer doesn't subscribe to it by the types it was published with.** What those could be
  matched by is stored with it, since a later build may have changed them.
- **From then on, until the endpoint restarts,** the peer's receivers are decided at publication, like those of any other peer.

Two words, used throughout:

- **Discovered:** the peer's advertisement has been recorded since this endpoint started. At a start no peer is discovered,
  whatever the database says of it.
- **Bound:** a tessage stored for a receiver that was known to subscribe to it or handle it.

## What is stored

`«Name»_OutboxHeldTevents` has one row, a *mark*, for each held tevent and peer:

| Column | Type | |
|---|---|---|
| `EndpointId` | as in `«Name»_OutboxTessageDispatching` | the required peer |
| `TessageId` | as in `«Name»_OutboxTessageDispatching` | the tevent |
| `TypeClosureId` | the engine's GUID type | what the tevent's type could be matched by when it was published |

The primary key is (`EndpointId`, `TessageId`), so that what is held for a peer is found by a seek. There is no other index, and no
foreign key: a foreign key would have every deletion from `«Name»_OutboxTessageDispatching` look for a mark, also in endpoints that
require nobody.

A held tevent also has its ordinary rows, in `«Name»_OutboxTessages` and `«Name»_OutboxTessageDispatching`, written in the same
transaction as its mark.

`«Name»_OutboxHeldTeventTypeClosures` has the type closures, one row for each type in one: `TypeClosureId`, and `TypeId`, a type
id's canonical string. `StoredTessageTypes.TeventTypeClosure` is one.

- **A type closure is every type that a subscription matching the tevent can be built from,** as `Routing.TeventTypeClosures` walks it. It is
  stored as its building blocks: a constructed type's definition and arguments apart.
- **Its id is computed from its content.** So the same closure is stored once, whichever build publishes, and two builds with different
  type hierarchies store two. A build that computed it another way would stop at the closures stored before, so
  the computation is pinned by a specification.
- **It's stored before the first tevent that refers to it,** in a transaction of its own, and never deleted. A few dozen rows for each
  tevent type is all there will be.

**An existing database** gets the two tables the first time a build that has them uses it: every process runs the schema's creation
statements then. SQL Server's script has an `IF NOT EXISTS` of their own for them: the one for the outbox's other tables creates
all of them or none.

**Going back to a version from before the tables, 0.114.0-alpha or earlier,** is safe only when nothing is held. Such a version doesn't
know the marks. It would deliver held tevents that the peer never subscribed to, and stop on a fatal failure when it discovers a peer
that it had never met. The changelog gives the SQL that deletes what is held.

**Rejected: a column in `«Name»_OutboxTessageDispatching`.** It would make a few statements simpler. But every existing database would
have to be altered before the new build started, since the endpoint reads that table before it runs the work declared with
`ExactlyOnceEndpointBuilder.OnClaimed`, where an application can run scripts of its own.

## How it works

### Publishing

`Outbox.PublishTransactionally` asks the peer registry for the tevent's receivers. `KnownPeerMap.GetTeventReceivers` decides both kinds in
one read, under one monitor:

- **bound:** every known peer whose advertisement subscribes to the tevent;
- **held:** every required peer that isn't discovered and isn't among those.

So a required peer that is known from before, and whose stored advertisement subscribes to the tevent, gets a bound row. If it comes
back no longer subscribing, the tevent is stranded with a warning, as for any other peer.

Because one map answers both questions, no publication can miss a peer in the moment that it goes from one kind to the other. The
best-effort side has to read two sources in the right order for that.

### Numbering

A round of `Outbox.Numbering` numbers held rows with all the others, in write order. For a held row whose peer is discovered, which is a
publication that raced the discovery, the round resolves it on the spot. If it's bound, the round deletes its mark and numbers it. If it's
stranded or deleted, it never gets a number.

The round reads who is discovered while it holds the numbering row's lock. It passes every row that it numbered to the delivery streams, but
for those that are still held (`Outbox.NumberingRoundResult.DeliverableTessages`).

**An endpoint's rounds skip the marks only when none can exist:** nothing was held when its outbox started, which the outbox
reads before its first round, and this process has written no mark since. That it requires nobody isn't enough. The last build may have required a
peer, and stored a held row that no round had numbered.

### When the peer's advertisement arrives

`DurablePeerRegistry.RecordAdvertisementAsync`, in this order:

1. strands the bound rows that the new advertisement no longer takes;
2. stores the advertisement;
3. makes it visible in `KnownPeerMap`, from which moment the peer is discovered;
4. has the outbox resolve what is held for the peer (`Outbox.TessageStorage.ResolveHeldTeventsAsync`), in batches of 500, each a
   transaction that locks the numbering row first, until nothing is left.

Only then does `Routing.TessagingRouter` install the connection and start its delivery stream.

`Outbox.HeldTeventResolution.Decide` decides, here and in a round:

| The advertisement matches the tevent's type | The held tevent is |
|---|---|
| by today's types | bound, and delivered |
| not by today's types, but it could have by the stored type closure | stranded, with a warning, as a bound tevent is |
| by neither | deleted |

- **By the stored type closure** a subscription could have matched if all of its own building blocks are in it. That needs none of today's
  types, so it also covers a subscription that this build can't resolve. It holds for every subscription that matched, since each is built
  from the closure's types. It may also hold for one that didn't, which then strands a tevent that nobody wanted, and never deletes one
  that somebody did.
- **A type that has gained an interface since,** through which the peer subscribes, matches by today's types: the tevent is delivered.
- **One tevent that a peer subscribes to can be deleted all the same.** It takes an interface that was merged into another, a peer on a build
  from before the merge, which subscribes to the old id, and a publisher that no longer maps the old id. The publisher then takes the
  subscription for one to an unknown type, as it does for every live subscription. The public documentation says how to avoid it:
  a publisher goes on mapping an old id for as long as a subscriber may use it.
- **A deletion** follows the outbox cleanup's order: it locks the tessage rows, deletes the peer's rows, then deletes each tessage that
  no other receiver's row refers to.
- **It runs for every recorded advertisement,** for any peer, required or not. When no mark can exist it reads nothing, and when none is
  there for the peer it is one read. That read needs no lock: a mark commits with its row, so the mark of any row that a round has seen is
  there to be read.

## Why held tevents are numbered at once

The other way is to number them when the peer is discovered. It has no holes in the numbers, but it breaks two things:

- **The order that receivers share.** Two overlapping units of work may be numbered by two rounds, the one that wrote last first. A
  receiver that is there gets them in that order. Numbered in one late round, in write order, the required peer would get them in the
  other. "Every receiver gets the tessages it shares with another in the same relative order" would no longer hold.
- **The order within the pair.** A tommand to the same peer would have to wait for its number too, and with it everything bound to the
  peer. And rows waiting for a number would fill the 500 rows of each round, and hold back every other receiver.

Numbered at once, both hold by the numbering's own proofs. The price is that a deleted tevent leaves a hole in its pair's numbers. Holes are
part of the numbering's design: each delivery declares its predecessor from the stored rows. They cost speed only: see
[what it costs](#what-it-costs).

## The guarantee, walked through

Exactly-once and in order, for each pair of endpoints. The receiver takes no part in this, and what travels between endpoints is the same.

### No delivery stream ever runs past a held row

If a stream delivered a tessage numbered above a held one, the held one could never be delivered: the receiver would take it for a
duplicate.

*What must hold: while a stream to peer P runs, no row to P that has a number is held.*

- **A round numbers a row to P as held only if it saw P as not discovered** while it held the numbering row's lock.
- So P became discovered after that. The resolution starts later still, and each of its transactions takes the same lock. So it runs after
  that round has committed, sees the row, and resolves it.
- The stream to P starts only when the resolution has ended.
- **A round that sees P as discovered** never numbers a row to P as held. ∎

### What a round passes to the live streams

It does so after it has committed. By then a peer P that the round saw as not discovered may have been, and its stream may have started. The
round's rows to P are of two kinds, and need opposite things:

- **A held row must not be passed on,** since it may have been deleted since. Nothing is missed if it was bound instead. Its mark had
  committed before the round read it, so the resolution finds a mark, takes the numbering row's lock, and waits for the round. The stream loads its
  backlog after that, and finds the row there with its number.
- **A bound row must be passed on.** When nothing is held for P, the resolution takes no lock and waits for nothing. The stream can then start and
  load its backlog while the round still runs. The row has no number there yet, so the stream leaves it to the round. If the round
  didn't pass it on, it would wait for P's next connection, and everything after it would be rejected, since it declares that row as its
  predecessor. This needs no required peer: a restart, and a peer known from before, are enough. A stream that gets a row both from its backlog and
  from a round has it once, since its queue goes by the numbers.

A publication that commits its held row after the resolution read its last batch has no number yet. Its commit causes a round, and that
round sees P as discovered and resolves it.

**If a mistake in the code broke this anyway,** nothing would be lost. The predecessor that a delivery declares counts every row that isn't
stranded, held ones included. So the receiver would reject the delivery and wait for the held tevent, and the log would say so.

### The order

- **Within the pair:** held tevents, bound tevents and tommands to P get their numbers together, in write order. The
  stream starts once every held one is bound or gone, and delivers the rest by number.
- **A hole is always real:** a held row was never sent, so the receiver can't have it. Its number is never given to another tessage, since
  the counter only counts up.

### The windows

- **A crash after a publication commits, before its round:** the row and its mark are stored. The next start's first round numbers it, or
  it is resolved if the peer is discovered by then.
- **A crash during a round, or during a batch of the resolution:** that transaction rolls back whole.
- **A crash between two batches of the resolution:** some tevents are bound or deleted, and the rest are still held. The advertisement was
  stored first, so the peer is known at the next start. The next advertisement resolves the rest. No stream had started.
- **The peer comes back with another advertisement after that crash:** what the first one had bound was bound by a real subscription, so it
  is stranded if the new one doesn't take it. What was still held is resolved by the new one.
- **The peer is discovered, goes away and comes back while this endpoint runs:** nothing is held for it after the first discovery.
  Its bound rows wait for it.
- **A publication that began before the discovery and commits long after it:** a round resolves it, as above.
- **A tommand to the same peer** gets its number among the held tevents written around it, and is delivered in that place.
- **A required peer that was known before, with numbered rows undelivered:** those come first, by number, and what was published since
  follows.
- **Tessages published while the endpoint stops:** publications are still stored after the numbering has stopped, held ones with their marks. The
  next start goes on from there.
- **A hand-over to another process:** the old process ends its units of work and its streams before it releases the endpoint. The new one
  starts with nobody discovered and everything stored.
- **Two processes of the endpoint at once,** which the process lock prevents: the new process may number a row as held while the old one
  still delivers to that peer. The predecessor rule above then stops the old one's stream at that row, and nothing is lost.

### SQL Server's scans

SQL Server at read committed reads without a snapshot, so a scan can miss a row that commits while it runs:

- **The marks of a round's rows** are read in a statement after the rows. A mark commits with its row, so it is there.
- **The resolution's batches:** the proof needs every mark whose row a round has numbered. Such a mark committed before that round, so before
  the batch's statement began, and it never moves in the index. A mark that is missed has no numbered row, and the round that numbers the
  row resolves it.

### The first-contact assertion

`Outbox.PeerLifecycleObserver.PeerDiscoveredAsync` asserts that nothing is *bound* to a peer that the endpoint has never met. What is stored
for it is held. The assertion catches a tommand or a tevent bound to an endpoint that was never known, and a held tevent
stored without its mark. It never fails wrongly after a crash, because the advertisement is stored before anything held is bound by it.

## The hard cases

### A required peer that is also one not to queue for

`EndpointBuilder.DoNotQueueTeventsFor` is about best-effort tevents alone. So an exactly-once endpoint can declare a peer with both, and the
outbox holds exactly-once tevents for it as for any required peer. `BestEffortTeventQueues` then has no queue for the peer that
awaits first contact, only the one that accepts tevents while the peer is connected. A best-effort endpoint can't declare a peer with
both, since requiring the peer would do nothing there.

### The declaration changes between builds

- **A peer that was only known before is now required:** from the new build's first start, tevents are held for it too. What was bound to it
  before stays bound.
- **A peer with held tevents is no longer required:** nothing more is held for it. What is held already stays stored, and is resolved when
  its advertisement next arrives. The log says at each start that it is there.

### A required peer that never comes

What is stored for it grows without a bound, as it does for a known subscriber that is down. Publishing never fails for it.

`Outbox.HeldTeventLog` and `Outbox.HeldTeventResolution.Log` tell the log:

- **At the start,** for each required peer, that exactly-once tevents are held for it until it is discovered, and how many are already
  held from before.
- **A warning at 1,000 tevents held for a peer, and at each tenfold of that,** with the peer and the count.
- **At the discovery,** how many of the held tevents the peer subscribes to, and how many were deleted.

The public documentation gives the SQL that lists what is held, and that deletes what is held for one peer. The administration API doesn't
show it. Counts belong to the administration bus's [work counts](TODO/tessaging-administration-bus.md#increments), which should include
held tevents.

### A held tevent whose type has changed in the next build

- **The type is gone:** the endpoint doesn't start, as for any other tessage it has yet to send. `GoneTypes.GoneTypesGuard` counts held tevents too,
  says how many of them are held, and the SQL it gives deletes them and their marks. Magnus decided on 2026-12-24 against an exception for
  held tevents: it could lose one that the peer wants.
- **The type has lost an interface,** or the endpoint no longer maps one: the stored type closure still has it. So if the peer subscribes through
  that interface, the tevent is stranded, not deleted. If it doesn't, nobody notices anything.

A migration of the database's serialized data needs every stored type mapped, held or not.

### The peer's first advertisement settles it

What the peer gets of the tevents held for it is settled by its first advertisement since the publisher started. Say Shop restarts while
Billing's old build still runs, and Billing's new build, which subscribes to more, starts a moment later. Shop has met the old build, and
what only the new one wants of the tevents published until then is deleted. The old build never asked for it. From the discovery on, a new
subscription counts from when Shop hears of it.

## What it costs

| | Each exactly-once publication | Otherwise |
|---|---|---|
| **Requires nobody, and nothing is held from before** | nothing: the check is of an empty list in memory, and the SQL is the same | one read of an empty table at the start |
| **A required peer isn't discovered yet** | two more rows for each such peer: its row and its mark. A tevent that no known peer subscribes to is stored and numbered too, which it otherwise isn't | |
| **All are discovered** | nothing | each round looks up the marks of the rows it numbers, in a table that is empty or nearly so |

- **At the discovery,** one transaction for every 500 held tevents.
- **The first delivery after it is slower when much was deleted:** a hole ends a batch, so tevents with holes between them travel one at a
  time. Measured: 300 tevents took 380 to 640 ms with a hole at every second number, and 150 to 230 ms with none. That was in three runs on
  PostgreSQL in a test pool, over named pipes on one machine, so with commits that wait for a disk the difference is larger. If it ever
  matters, an exchange could read the predecessors of its whole batch from the stored rows, and carry tessages across holes.

## Tessages in flight, in tests

Held tevents don't count as in flight, just as what is bound to a known peer that is down doesn't. So a `TestingEndpointHost` never waits
for a required peer that never comes.

From the moment the peer is being recorded, everything counts without a gap: the connection's installation, then the stream's loading of its
backlog, then each tessage in the stream. A specification that needs the discovery itself awaits
`TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync`.

## Where it is specified

- **Through the public API, on every engine:** `ExactlyOnce.RequiredPeers` in Compze.Tessaging.Specifications. The crash windows are among them: a
  failed database command stops the publisher, and leaves the database as a crash at that point would.
- **An existing database:** `ProductionSchemaCreation.Given_an_exactly_once_endpoint_restarted_on_a_domain_database_with_the_tables_of_0_111_0_alpha`
  in Compze.Tessaging.IntegrationSpecifications.
- **With the outbox's internals:** `InternalSpecifications.When_a_numbering_round_numbers_a_tessage_for_a_peer` and
  `InternalSpecifications.The_type_closure_stored_with_a_held_tevent`.
- **Not specified, since nothing can bring them about:** two processes of one endpoint at once, which the process lock prevents, and a stream that
  comes to a held row, which the proof above excludes.
