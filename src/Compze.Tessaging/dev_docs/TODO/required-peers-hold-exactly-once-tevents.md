# `EndpointBuilder.RequirePeers` holds exactly-once tevents too

**Status, 2026-12-24: being built, on Magnus's go of that day.** They decided what it should do on the topic
[Compze: let an endpoint await its first contact with a known subscriber](cloyt:topic?id=14bf02fe353b434b9f06ed02a787f211),
entries 4 and 6. This document says how, and builds on
[how the outbox numbers each pair's tessages](../how-the-outbox-numbers-each-pairs-tessages.md).

## The design in short

- **Publishing** stores each exactly-once tevent for every required peer that the endpoint hasn't discovered since it started,
  whether or not the peer is known to subscribe to it. A tevent stored without knowing that is *held*.
- **A held tevent is an ordinary row of the outbox, numbered at once like any other.** A row in a new table marks it as held.
- **When the peer's advertisement arrives,** the outbox resolves what is held for it, before it sends the peer anything: what the
  peer subscribes to loses its mark, and the rest is deleted.
- **A held tevent is deleted only when the peer doesn't subscribe to it by the types it was published with.** What those could be
  matched by is stored with it, since a later build may have changed them.
- **From then on, until the endpoint restarts,** the peer's receivers are decided at publication, as today.
- **No existing table changes,** and an existing database needs no script. There is no new public API.

Two words, used throughout:

- **Discovered:** the peer's advertisement has been recorded since this endpoint started. At a start no peer is discovered,
  whatever the database says of it.
- **Bound:** a tessage stored for a receiver that was known to subscribe to it or handle it, as every row is today.

## What is stored

Two new tables for each exactly-once endpoint. `«Name»_OutboxHeldTevents` has one row, a *mark*, for each held tevent and peer:

| Column | Type | |
|---|---|---|
| `EndpointId` | as in `«Name»_OutboxTessageDispatching` | the required peer |
| `TessageId` | as in `«Name»_OutboxTessageDispatching` | the tevent |
| `TypeClosureId` | the engine's GUID type | what the tevent's type could be matched by when it was published |

The primary key is (`EndpointId`, `TessageId`), so that what is held for a peer is found by a seek. There is no other index, and no
foreign key: a foreign key would have every deletion from `«Name»_OutboxTessageDispatching` look for a mark, also in endpoints that
require nobody.

`«Name»_OutboxHeldTeventTypeClosures` has the type closures themselves, one row for each type in one: `TypeClosureId`, and `TypeId`, a type
id's canonical string.

- **A type closure is every type that a subscription matching the tevent can be built from,** as `TeventTypeClosures` walks it. It is stored
  as its building blocks: a constructed type's definition and arguments apart.
- **Its id is computed from its content.** So the same closure is stored once, whichever build publishes, and two builds with different
  type hierarchies store two. It's stored before the first tevent that refers to it, in a transaction of its own, and never deleted. A few
  dozen rows for each tevent type is all there will be.

- **A held tevent also has its ordinary rows** in `«Name»_OutboxTessages` and `«Name»_OutboxTessageDispatching`, written in the same
  transaction as its mark.
- **MySQL, PostgreSQL and SQL Server** get the same tables. SQL Server's script needs an `IF NOT EXISTS` of its own: the one it has
  creates all the outbox's tables or none, so a table added inside it would never reach an existing database.
- **An existing database** gets the tables the first time the new build uses it: every process runs the schema's creation statements
  then. Nothing is converted, for Cloyt or anyone else.
- **The longest identifier** they add is 29 characters beyond the endpoint's name (`«Name»_OutboxHeldTeventTypeClosures`), within the 35
  that `EndpointTableSet` allows.
- **Going back to an earlier Compze version** is safe only when nothing is held. The earlier version doesn't know the marks. It would
  deliver held tevents that the peer never subscribed to, and stop on a fatal failure when it discovers a peer that it had never met. The
  changelog gives the SQL that deletes what is held.

**Rejected: a column in `«Name»_OutboxTessageDispatching`.** It would make a few statements simpler. But every existing database would
have to be altered before the new build starts, since the endpoint reads that table before it runs the work declared with
`ExactlyOnceEndpointBuilder.OnClaimed`, where Cloyt runs its one-off scripts.

## How it works

### Publishing

`Outbox.PublishTransactionally` asks the peer registry for the tevent's receivers. The registry decides both kinds in one read, under the
monitor of `KnownPeerMap`:

- **bound:** every known peer whose advertisement subscribes to the tevent, as today;
- **held:** every required peer that isn't discovered and isn't among those.

So a required peer that is known from before, and whose stored advertisement subscribes to the tevent, gets a bound row, exactly as today.
If it comes back no longer subscribing, the tevent is stranded with a warning, as today.

`KnownPeerMap` knows who is discovered: a peer loaded from the database at the start isn't, and one recorded since is. Because one map
answers both questions, no publication can miss a peer in the moment that it goes from one kind to the other. The best-effort side has to
read two sources in the right order for that.

### Numbering

A round of `Outbox.Numbering` numbers held rows with all the others, in write order. For a held row whose peer is discovered, which is a
publication that raced the discovery, the round resolves it on the spot:

- **bound:** the round numbers it and deletes its mark;
- **stranded or deleted:** it never gets a number.

The round reads who is discovered while it holds the numbering row's lock. It passes only bound rows to the delivery streams.

**An endpoint's rounds skip the marks only when none can exist:** it requires nobody, and nothing was held when its outbox started, which the outbox
reads before its first round. Requiring nobody isn't enough. The last build may have required a peer, and stored a held row that no round had
numbered. Were that peer discovered before the first round, a round that skipped the marks would pass the row to its stream as bound. While
the endpoint runs, only its own publications for required peers write marks, so what the outbox read at its start stays true.

### When the peer's advertisement arrives

`DurablePeerRegistry.RecordAdvertisementAsync` does this, in this order. The third and the fourth are what is new:

1. strands the bound rows that the new advertisement no longer takes, as today;
2. stores the advertisement, as today;
3. makes it visible in `KnownPeerMap`, from which moment the peer is discovered;
4. resolves what is held for the peer, in batches of 500, each a transaction that locks the numbering row first, until nothing is left.

Only then does `TessagingRouter` install the connection and start its delivery stream.

- **By type,** with the rule that a round uses too:

  | The advertisement matches the tevent's type | The held tevent is |
  |---|---|
  | by today's types | bound, and delivered |
  | not by today's types, but it could have by the stored type closure | stranded, with a warning, as a bound tevent is today |
  | by neither | deleted |

- **By the stored type closure** a subscription could have matched if all of its own building blocks are in it. That needs none of today's
  types, so it also covers a subscription that this build can't resolve. It holds for every subscription that matched, since each is built
  from the closure's types. It may also hold for one that didn't, which then strands a tevent that nobody wanted, and never deletes one
  that somebody did.
- **A type that has gained an interface since,** through which the peer subscribes, matches by today's types: the tevent is delivered.
- **A type id that this build no longer reads** as the type it once was merged into is not recognized, here as in every subscription today.
- **A deletion** follows the outbox cleanup's order: it locks the tessage rows, deletes the peer's rows, then deletes each tessage that
  no other receiver's row refers to.
- **It runs for every recorded advertisement,** for any peer, required or not. When nothing is held it is one read
  that finds nothing. That read needs no lock: a mark commits with its row, so the mark of any row that a round has seen is there to be read.
- **`IPeerRegistry.RecordAdvertisementAsync` still creates a new `KnownPeer` for each advertisement,** which Cloyt's
  `Opening.SubscriberDiscovery` relies on.

## Why held tevents are numbered at once

The other way is to number them when the peer is discovered. It has no holes in the numbers, but it breaks two things:

- **The order that receivers share.** Two overlapping units of work may be numbered by two rounds, the one that wrote last first. A
  receiver that is there gets them in that order. Numbered in one late round, in write order, the required peer would get them in the
  other. "Every receiver gets the tessages it shares with another in the same relative order" would no longer hold.
- **The order within the pair.** A tommand to the same peer would have to wait for its number too, and with it everything bound to the
  peer. And rows waiting for a number would fill the 500 rows of each round, and hold back every other receiver.

Numbered at once, both hold by the proofs that exist. The price is that a deleted tevent leaves a hole in its pair's numbers. Holes are
already part of the design: each delivery declares its predecessor from the stored rows. They cost speed only: see
[what it costs](#what-it-costs).

## The guarantee, walked through

Exactly-once and in order, for each pair of endpoints. The receiver and what travels between endpoints don't change.

### No delivery stream ever runs past a held row

This is the one new thing that must hold. If a stream delivered a tessage numbered above a held one, the held one could never be
delivered: the receiver would take it for a duplicate.

*What must hold: while a stream to peer P runs, no row to P that has a number is held.*

- **A round numbers a row to P as held only if it saw P as not discovered** while it held the numbering row's lock.
- So P became discovered after that. The resolution starts later still, and each of its transactions takes the same lock. So it runs after
  that round has committed, sees the row, and resolves it.
- The stream to P starts only when the resolution has ended.
- **A round that sees P as discovered** never numbers a row to P as held. ∎

**What a round passes to the live streams** needs the same care, since it does so after it has committed. By then a peer that the round saw as
not discovered may have been resolved, and its stream started. So a round never passes on a row to such a peer: the row may have been held, and
deleted since. Nothing is missed, because the round committed before the resolution did, and so before the stream loads its backlog.

A publication that commits its held row after the resolution read its last batch has no number yet. Its commit causes a round, and that
round sees P as discovered and resolves it.

**If a mistake in the code broke this anyway,** nothing would be lost. The predecessor that a delivery declares counts every row that isn't
stranded, held ones included. So the receiver would reject the delivery and wait for the held tevent, and the log would say so.

### The order

- **Within the pair:** held tevents, bound tevents and tommands to P get their numbers together, in write order, by the existing proof. The
  stream starts once every held one is bound or gone, and delivers the rest by number.
- **A hole is always real:** a held row was never sent, so the receiver can't have it. Its number is never given to another tessage, since
  the counter only counts up.

### The windows

- **A crash after a publication commits, before its round:** the row and its mark are stored. The next start's first round numbers it, or
  resolves it if the peer is discovered by then.
- **A crash during a round, or during a batch of the resolution:** that transaction rolls back whole.
- **A crash between two batches of the resolution:** some tevents are bound or deleted, and the rest are still held. The advertisement was
  stored first, so the peer is known at the next start. The next advertisement resolves the rest. No stream had started.
- **The peer comes back with another advertisement after that crash:** what the first one had bound was bound by a real subscription, so it
  is stranded if the new one doesn't take it. What was still held is resolved by the new one.
- **The peer is discovered, goes away and comes back while this endpoint runs:** nothing is held for it after the first discovery. As
  today, its bound rows wait for it.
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

## The first-contact assertion

`Outbox.PeerLifecycleObserver.PeerDiscoveredAsync` asserts that nothing is stored for a peer that the endpoint has never met. It becomes:
**nothing is bound to such a peer. What is stored for it is held.**

It still catches everything it catches today, a tommand or a tevent bound to an endpoint that was never known. It also catches a
held tevent that was stored without its mark. It never fails wrongly after a crash, because the advertisement is stored before
anything held is bound by it.

## The hard cases

### The declaration changes between builds

- **A peer that was only known before is now required:** from the new build's first start, tevents are held for it too. What was bound to it
  before stays bound.
- **A peer with held tevents is no longer required:** nothing more is held for it. What is held already stays stored, and is resolved when
  its advertisement next arrives. The log says at each start that it is there.

### A required peer that never comes

What is stored for it grows without a bound, as it does today for a known subscriber that is down. Publishing never fails for it.

What someone sees in the log:

- **At the start,** for each required peer, that exactly-once tevents are held for it until it is discovered, and how many are already
  held from before.
- **A warning at 1,000 tevents held for a peer, and at each tenfold of that,** with the peer and the count.
- **At the discovery,** how many of the held tevents the peer subscribes to, and how many were deleted. The best-effort side logs the same.

In the administration: the API lists only failed tessages today, and I suggest no addition to it now. The public documentation's SQL that
lists what an endpoint has yet to send gets a column that says which of it is held. Counts belong to the administration bus's
[work counts](tessaging-administration-bus.md#increments), which should then include held tevents.

### A held tevent whose type has changed in the next build

- **The type is gone:** the endpoint doesn't start, as for any other tessage it has yet to send. `GoneTypesGuard` counts held tevents too, and
  the SQL it gives deletes them and their marks. Magnus decided on 2026-12-24 against an exception for held tevents: it could lose one that
  the peer wants.
- **The type has lost an interface,** or the endpoint no longer maps one: the stored type closure still has it. So if the peer subscribes through
  that interface, the tevent is stranded, not deleted. If it doesn't, nobody notices anything.

A migration of the database's serialized data still needs every stored type mapped, held or not, as today.

## What it costs

| | Each exactly-once publication | Otherwise |
|---|---|---|
| **Requires nobody, and nothing is held from before** | nothing: the check is of an empty list in memory, and the SQL is the same as today | one read of an empty table at the start, and one for each advertisement |
| **A required peer isn't discovered yet** | two more rows for each such peer: its row and its mark. A tevent that no known peer subscribes to is stored and numbered too; today nothing is written for it | |
| **All are discovered** | nothing | each round looks up the marks of the rows it numbers, in a table that is empty or nearly so |

- **At the discovery,** one transaction for every 500 held tevents.
- **The first delivery after it is slower when much was deleted:** a hole ends a batch, so tevents with holes between them travel one at a
  time. I measured it: 300 tevents took 380 to 640 ms with a hole at every second number, and 150 to 230 ms with none. That was in three runs on
  PostgreSQL in a test pool, over named pipes on one machine, so with commits that wait for a disk the difference is larger. If it ever
  matters, an exchange could read the predecessors of its whole batch from the stored rows, and carry tessages across holes. That isn't part of
  this.

## Tessages in flight, in tests

Held tevents don't count as in flight, just as what is bound to a known peer that is down doesn't. So a `TestingEndpointHost` never waits
for a required peer that never comes.

From the moment the peer is being recorded, everything counts without a gap: the connection's installation, then the stream's loading of its
backlog, then each tessage in the stream. A specification that needs the discovery itself awaits
`TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync`, as today.

## What was tried

On PostgreSQL, with experiments that aren't committed:

- **The stream crosses holes** once and in order, also among tevents that wait to be sent. A specification that exists proves it on every
  engine: `GoneTypes.When_the_tevents_of_a_gone_type_that_a_sender_has_yet_to_send_are_deleted_after_a_broken_delivery`.
- **What holes cost:** the numbers above.

The rest of this design was from reading the code.

## What the peer's first advertisement settles

What the peer gets of the tevents held for it is settled by its first advertisement since the publisher started. Say Shop restarts while
Billing's old build still runs, and Billing's new build, which subscribes to more, starts a moment later. Shop has met the old build, and
what only the new one wants of the tevents published until then is deleted. The old build never asked for it. From the discovery on it's
as today: a new subscription counts from when Shop hears of it.

## SQL Server's scans

On SQL Server a read at read committed can miss a row that commits while it scans. For each new read:

- **A round's rows:** a scan could return only some of a tessage's rows, which breaks the order that receivers share. So on SQL Server a round
  reads, in a second statement, all the rows of the tessages it found. A tessage of which one row was read has committed.
- **The marks of a round's rows** are read in a statement after the rows. A mark commits with its row, so it is there.
- **The resolution's batches:** the proof needs every mark whose row a round has numbered. Such a mark committed before that round, so before
  the batch's statement began, and it never moves in the index. A mark that is missed has no numbered row, and the round that numbers the
  row resolves it.

## Building it

Commits that each build and pass:

1. A round never numbers only some of a tessage's rows. Built, on a branch of its own.
2. The peer registry knows who is discovered.
3. The table, the marks written at publication, and the rounds that number and resolve them, on all three engines.
4. The resolution when an advertisement is recorded, and the first-contact assertion.
5. Gone types, and the log.
6. SQL Server's second statement in a round.
7. The documentation and the changelog entries.

### The files

In `src/Compze.Tessaging`:

- `TessageBus/_private/Outbox/`: `Outbox..cs`, `Outbox.UnitOfWorkBatch.cs`, `Outbox.Numbering.cs`, `Outbox.PeerLifecycleObserver.cs`,
  `Outbox.ITessageStorage.cs`, `Outbox.TessageStorage.cs`
- `Peers/`: `_internal/IPeerRegistry.cs`, `_private/DurablePeerRegistry.cs`, `_private/ProcessLifetimePeerRegistry.cs`,
  `_private/KnownPeerMap.cs`, `_private/IPeerLifecycleObserver.cs`
- `_internal/SqlLayer/`: `_ITessagingSqlLayer.cs`, `EndpointTableSet.cs`, `StoredTessageTypes/UndeliveredTessagesOfGoneTypesSql.cs`
- `_private/Routing/TeventTypeClosures.cs`
- `Endpoints/`: `EndpointBuilder.cs`, `EndpointDeclaration.cs`, `ExactlyOnce/ExactlyOnceEndpointBuilder.cs`, and `Endpoint.cs`, whose todo at
  `Endpoint.AwaitReadinessAsync` this resolves
- `_docs/`: `delivery-guarantees.md`, `administration.md`
- `dev_docs/`: `peers.md`, `storage.md`, `how-the-outbox-numbers-each-pairs-tessages.md`, `tevent-delivery-model.md`

In each of `src/Compze.Tessaging.MicrosoftSql`, `src/Compze.Tessaging.MySql` and `src/Compze.Tessaging.PostgreSql`, under `_private`: the
engine's `OutboxSqlLayer.cs`, `OutboxSqlLayer.Numbering.cs` and `OutboxSqlLayer.Schema.cs`.

In `src/Compze.Tessaging.Hosting.Testing`: the documentation of `TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync`.

Changelog entries in the packages that change. Specifications: new files, and `Compze.Tessaging.InternalSpecifications/_DeliveryStreamDoubles.cs`,
which implements `Outbox.ITessageStorage`.

### What to specify

Through the public API, on every engine:

- a required peer that the publisher has never met gets, in order, the tevents it subscribes to that were published before it existed, and
  none of the others;
- the same when the publisher was restarted before the peer came, once and twice;
- a peer whose new build subscribes to more than its stored advertisement gets what was published before it came back;
- a tommand sent to the peer among held tevents arrives in its place;
- a publication whose unit of work began before the discovery and commits after it is delivered, or isn't, by the peer's subscriptions;
- one required peer that is missing doesn't delay another;
- a peer that isn't required gets nothing that was published before it was first discovered, as today;
- a bound tevent is still stranded when the peer comes back without the subscription;
- a build that no longer requires the peer still delivers what was held for it, and none of what the peer doesn't subscribe to, also when the last build stopped
  before it had numbered it;
- a held tevent whose type is gone prevents the start, and the SQL of the error deletes it and its mark;
- a held tevent whose type has lost the interface that the peer subscribes through is stranded, and one that the peer never subscribed to is
  deleted;
- the testing host's disposal doesn't wait for a required peer that never comes;
- after the discovery, the outbox no longer stores what the peer didn't subscribe to.

With the outbox's internals: two receivers get the tessages they share in the same order when a round's limit falls within one, and a round that
races the resolution of the same peer's held tevents leaves none undecided.
